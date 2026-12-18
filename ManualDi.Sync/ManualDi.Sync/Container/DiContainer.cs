using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;

namespace ManualDi.Sync
{
    public sealed class DiContainer : IDiContainer
    {
        public const string FailureDebugReportKey = "ManualDi.FailureDebugReport";

        private readonly Dictionary<IntPtr, BindingNode> allBindings;
        private readonly List<Binding>? resolvedBindings;
        private readonly IDiContainer? parentDiContainer;
        private readonly CancellationTokenSource cancellationTokenSource;
        
        private DiContainerInitializer diContainerInitializer;
        private DiContainerDisposer diContainerDisposer;
        private Binding? injectedBinding;
        
        public CancellationToken CancellationToken => cancellationTokenSource.Token;
        public Binding? InjectedBinding => injectedBinding;
        
        internal DiContainer(
            Dictionary<IntPtr, BindingNode> allBindings, 
            IDiContainer? parentDiContainer,
            CancellationTokenSource cancellationTokenSource,
            int? initializationsCount = null, 
            int? disposablesCount = null,
            bool failureDebugReportEnabled = false)
        {
            diContainerInitializer = new(initializationsCount);
            diContainerDisposer = new(disposablesCount);

            this.allBindings = allBindings;
            resolvedBindings = failureDebugReportEnabled ? new(allBindings.Count) : null;
            this.parentDiContainer = parentDiContainer;
            this.cancellationTokenSource = cancellationTokenSource;
        }

        /// <summary>
        /// Returns a diagnostic report listing bindings resolved during container construction in resolution order.
        /// Returns an empty string when <see cref="DiContainerBindings.WithFailureDebugReport"/> was not enabled.
        /// </summary>
        public string GetFailureDebugReport()
        {
            if (resolvedBindings is null)
            {
                return string.Empty;
            }

            var stringBuilder = new StringBuilder();
            foreach (var binding in resolvedBindings)
            {
                stringBuilder.AppendLine($"Concrete: {binding.ConcreteType}");
            }

            return stringBuilder.ToString();
        }

        public void Initialize()
        {
            foreach (var node in allBindings.Values)
            {
                ResolveBinding(node.Binding);

                BindingChainNode? current = node.Next;
                while (current is not null)
                {
                    ResolveBinding(current.Binding);
                    current = current.Next;
                }
            }
        }

        public object? ResolveContainer(Type type)
        {
            var binding = GetBinding(type);
            if (binding is not null)
            {
                return ResolveBinding(binding);
            }

            return parentDiContainer?.ResolveContainer(type);
        }
        
        internal object ResolveBinding(Binding binding)
        {
            if (binding.Instance is not null)
            {
                return binding.Instance;
            }

            if (binding.isResolving)
            {
                ThrowHelper.ThrowCircularDependency(binding.ConcreteType, this);
            }
            binding.isResolving = true;
            
            var previousInjectedBinding = injectedBinding;
            injectedBinding = binding;

            var instance = resolvedBindings is null
                ? CreateInstance(binding)
                : CreateInstanceWithDebugReport(binding, resolvedBindings);

            binding.Instance = instance;
            
            binding.InjectionDelegate?.Invoke(instance, this);
            if (binding.InitializationDelegate is not null)
            {
                diContainerInitializer.QueueInitialize(binding.InitializationDelegate, instance);
            }
            
            if (binding.TryToDispose && instance is IDisposable disposable)
            {
                QueueDispose(disposable);
            }

            injectedBinding = previousInjectedBinding;
            if (injectedBinding is null)
            {
                diContainerInitializer.InitializeCurrentLevelQueued(this);
            }

            return instance;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private object CreateInstance(Binding binding)
        {
            if (binding.FromDelegate is null)
            {
                ThrowHelper.ThrowFromDelegateIsNull(binding);
            }

            if (binding.FromDelegate is FromDelegate fromDelegate)
            {
                var instance = fromDelegate.Invoke(this);
                if (instance is null)
                {
                    ThrowHelper.ThrowCouldNotCreateObject(binding);
                }

                return instance;
            }

            return binding.FromDelegate;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private object CreateInstanceWithDebugReport(Binding binding, List<Binding> reportBindings)
        {
            try
            {
                var instance = CreateInstance(binding);
                reportBindings.Add(binding);
                return instance;
            }
            catch
            {
                reportBindings.Add(binding);
                throw;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Binding? GetBinding(Type type)
        {
            if (!allBindings.TryGetValue(type.TypeHandle.Value, out var node))
            {
                return null;
            }

            return node.Binding;
        }

        public void ResolveAllContainer(Type type, IList resolutions)
        {
            if (allBindings.TryGetValue(type.TypeHandle.Value, out var node))
            {
                resolutions.Add(ResolveBinding(node.Binding));

                BindingChainNode? current = node.Next;
                while (current is not null)
                {
                    resolutions.Add(ResolveBinding(current.Binding));
                    current = current.Next;
                }
            }

            parentDiContainer?.ResolveAllContainer(type, resolutions);
        }

        public bool WouldResolveContainer(Type type)
        {
            var binding = GetBinding(type);
            if (binding is not null)
            {
                return true;
            }

            if (parentDiContainer is null)
            {
                return false;
            }

            return parentDiContainer.WouldResolveContainer(type);
        }
        
        public void QueueDispose(IDisposable disposable)
        {
            diContainerDisposer.QueueDispose(disposable);
        }
        
        public void QueueDispose(Action disposableAction)
        {
            diContainerDisposer.QueueDispose(disposableAction);
        }

        internal void QueueDisposeObject(object disposable)
        {
            diContainerDisposer.QueueDisposeObject(disposable);
        }

        public void Dispose()
        {
            diContainerDisposer.Dispose(cancellationTokenSource);
        }
    }
}
