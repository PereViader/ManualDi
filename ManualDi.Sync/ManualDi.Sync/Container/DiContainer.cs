using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace ManualDi.Sync
{
    public sealed class DiContainer : IDiContainer
    {
        private readonly Dictionary<IntPtr, BindingNode> allBindings;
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
            int? disposablesCount = null)
        {
            diContainerInitializer = new(initializationsCount);
            diContainerDisposer = new(disposablesCount);

            this.allBindings = allBindings;
            this.parentDiContainer = parentDiContainer;
            this.cancellationTokenSource = cancellationTokenSource;
        }

        internal void Initialize()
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
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal object ResolveBinding(Binding binding)
        {
            if (binding.ResolutionState == ResolutionState.Resolved)
            {
                return binding.Instance!;
            }

            return ResolveBindingSlow(binding);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private object ResolveBindingSlow(Binding binding)
        {
            if (binding.ResolutionState == ResolutionState.Resolving)
            {
                ThrowHelper.ThrowCircularDependency(binding.ConcreteType, this);
            }
            binding.ResolutionState = ResolutionState.Resolving;

            var previousInjectedBinding = injectedBinding;
            injectedBinding = binding;

            var fromDelegate = binding.FromDelegate;
            object instance;
            if (fromDelegate is not null)
            {
                var created = fromDelegate.Invoke(this);
                if (created is null)
                {
                    ThrowHelper.ThrowCouldNotCreateObject(binding);
                }
                instance = created;
                binding.Instance = instance;
            }
            else
            {
                if (binding.Instance is null)
                {
                    ThrowHelper.ThrowFromDelegateIsNull(binding);
                }
                instance = binding.Instance;
            }
            binding.ResolutionState = ResolutionState.Resolved;

            if (binding.HasInjection)
            {
                binding.InvokeInject(this);
            }
            if (binding.HasInitialization)
            {
                diContainerInitializer.QueueInitialize(binding);
            }

            if (binding.TryToDispose && instance is IDisposable disposable)
            {
                QueueDispose(disposable);
            }

            injectedBinding = previousInjectedBinding;
            if (injectedBinding is null && diContainerInitializer.CurrentDepthInitializations > 0)
            {
                diContainerInitializer.InitializeCurrentLevelQueued();
            }

            return instance;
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
