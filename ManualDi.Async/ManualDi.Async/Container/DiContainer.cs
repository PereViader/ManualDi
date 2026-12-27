using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    public sealed class DiContainer : IDiContainer
    {
        public const string FailureDebugReportKey = "ManualDi.FailureDebugReport";

        private static readonly Action<object?> CancelTokenSourceCallback = static state =>
        {
            try
            {
                ((CancellationTokenSource)state!).Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        };

        private readonly Dictionary<IntPtr, BindingNode> bindingsByType;
        private readonly List<Binding> bindings;
        private readonly IDiContainer? parentDiContainer;
        private Binding? injectedBinding;
        private readonly CancellationTokenSource cancellationTokenSource;
        private CancellationTokenRegistration cancellationTokenRegistration;
        private readonly List<object> disposables;
        private bool disposedValue;
        
        public CancellationToken CancellationToken => cancellationTokenSource.Token;
        public Binding? InjectedBinding => injectedBinding;

        internal DiContainer(
            Dictionary<IntPtr, BindingNode> bindingsByType,
            IDiContainer? parentDiContainer,
            List<object> disposables,
            CancellationTokenSource cancellationTokenSource)
        {
            // bindingsByType.Count counts apparent types rather than unique Binding instances, so it won't be exact
            // for multi-interface or chained bindings, but it is good enough as an initial List<Binding> capacity hint.
            bindings = new (bindingsByType.Count);
            this.disposables = disposables;
            disposedValue = false;
            
            this.cancellationTokenSource = cancellationTokenSource;
            
            this.bindingsByType = bindingsByType;
            this.parentDiContainer = parentDiContainer;
        }

        internal void RegisterCancellationToken(CancellationToken externalCancellationToken)
        {
            if (externalCancellationToken.CanBeCanceled)
            {
                cancellationTokenRegistration = externalCancellationToken.Register(
                    CancelTokenSourceCallback,
                    cancellationTokenSource);
            }
        }
        
        /// <summary>
        /// Returns a debug report of wired bindings. Empty after <c>Build</c> completes successfully because the list is released.
        /// </summary>
        public string GetFailureDebugReport()
        {
            var stringBuilder = new StringBuilder();
            foreach (var binding in bindings)
            {
                stringBuilder.AppendLine($"Concrete: {binding.ConcreteType}");
            }
            
            return stringBuilder.ToString();
        }

        internal void ReleaseBindingsList()
        {
            bindings.Clear();
            bindings.Capacity = 0;
        }
        
        internal async ValueTask InitializeCreate()
        {
            var ct = CancellationToken;

            var count = bindings.Count;
            for (int i = 0; i < count; i++)
            {
                injectedBinding = bindings[i];
                
                if (injectedBinding.FromDelegate is null)
                {
                    ThrowHelper.ThrowFromDelegateIsNull(injectedBinding);
                }

                object? instance;
                if (injectedBinding.FromDelegate is FromAsyncDelegate fromAsyncDelegate)
                {
                    instance = await fromAsyncDelegate.Invoke(this, ct);
                    if (instance is null)
                    {
                        ThrowHelper.ThrowCouldNotCreateObject(injectedBinding);
                    }
                }
                else if (injectedBinding.FromDelegate is FromDelegate fromDelegate)
                {
                    instance = fromDelegate.Invoke(this);
                    if (instance is null)
                    {
                        ThrowHelper.ThrowCouldNotCreateObject(injectedBinding);
                    }
                }
                else
                {
                    instance = injectedBinding.FromDelegate;
                }

                injectedBinding.Instance = instance;
                injectedBinding.FromDelegate = null;
                
                if (injectedBinding.TryToDispose)
                {
                    switch (injectedBinding.Instance)
                    {
                        case IAsyncDisposable asyncDisposable:
                            QueueAsyncDispose(asyncDisposable);
                            break;
                        case IDisposable disposable:
                            QueueDispose(disposable);
                            break;
                    }
                }
            }
        }

        internal void InitializeInject()
        {
            var count = bindings.Count;
            for (int i = 0; i < count; i++)
            {
                injectedBinding = bindings[i];
                var injectionDelegate = injectedBinding.InjectionDelegate;
                if (injectionDelegate is not null)
                {
                    injectedBinding.InjectionDelegate = null;
                    injectionDelegate.Invoke(injectedBinding.Instance!, this);
                }
            }
        }

        internal async ValueTask InitializeInitialize()
        {
            var ct = CancellationToken;
            var count = bindings.Count;
            for (int i = 0; i < count; i++)
            {
                injectedBinding = bindings[i];
                
                var initializationDelegate = injectedBinding.InitializationDelegate;
                if (initializationDelegate is not null)
                {
                    injectedBinding.InitializationDelegate = null;
                    switch (initializationDelegate)
                    {
                        case InitializeAsyncDelegate initializeAsyncDelegate:
                        {
                            await initializeAsyncDelegate.Invoke(injectedBinding.Instance!, ct);
                            break;
                        }

                        case InitializeDelegate initializeDelegate:
                        {
                            initializeDelegate.Invoke(injectedBinding.Instance!);
                            break;
                        }
                    }
                }
            }
            
            injectedBinding = null;
        }

        internal void SetupBindings()
        {
            foreach (var node in bindingsByType.Values)
            {
                var binding = node.Binding;
                if (binding.WireState == WireState.Unwired)
                {
                    binding.WireState = WireState.Wiring;
                    injectedBinding = binding;
                    var dependencies = binding.Dependencies;
                    if (dependencies is not null)
                    {
                        binding.Dependencies = null;
                        dependencies.Invoke(this);
                    }
                    binding.WireState = WireState.Wired;
                    bindings.Add(binding);
                }

                BindingChainNode? current = node.Next;
                while (current is not null)
                {
                    binding = current.Binding;
                    if (binding.WireState == WireState.Unwired)
                    {
                        binding.WireState = WireState.Wiring;
                        injectedBinding = binding;
                        var dependencies = binding.Dependencies;
                        if (dependencies is not null)
                        {
                            binding.Dependencies = null;
                            dependencies.Invoke(this);
                        }
                        binding.WireState = WireState.Wired;
                        bindings.Add(binding);
                    }
                    current = current.Next;
                }
            }
        }
        
        /// <inheritdoc />
        public void ConstructorDependency<T>()
            where T : class
        {
            var binding = GetBinding(typeof(T));
            if (binding is null)
            {
                if (parentDiContainer is null)
                {
                    ThrowHelper.ThrowTypeNotRegistered(typeof(T), injectedBinding);
                }
                parentDiContainer.ConstructorDependency<T>();
                return;
            }
            
            WireDependencyBinding(binding, typeof(T));
        }
        
        /// <inheritdoc />
        public void NullableConstructorDependency<T>()
            where T : class
        {
            var binding = GetBinding(typeof(T));
            if (binding is null)
            {
                parentDiContainer?.NullableConstructorDependency<T>();
                return;
            }
            
            WireDependencyBinding(binding, typeof(T));
        }

        /// <inheritdoc />
        public void AllConstructorDependency<T>()
            where T : class
        {
            var apparentType = typeof(T);
            if (bindingsByType.TryGetValue(apparentType.TypeHandle.Value, out var node))
            {
                WireDependencyBinding(node.Binding, apparentType);

                BindingChainNode? current = node.Next;
                while (current is not null)
                {
                    WireDependencyBinding(current.Binding, apparentType);
                    current = current.Next;
                }
            }

            parentDiContainer?.AllConstructorDependency<T>();
        }

        private void WireDependencyBinding(Binding binding, Type apparentType)
        {
            if (binding.WireState == WireState.Wiring)
            {
                ThrowHelper.ThrowCircularDependency(apparentType, injectedBinding);
            }
            else if (binding.WireState == WireState.Unwired)
            {
                binding.WireState = WireState.Wiring;
                var previousInjectedBinding = injectedBinding;
                injectedBinding = binding;
                var dependencies = binding.Dependencies;
                if (dependencies is not null)
                {
                    binding.Dependencies = null;
                    dependencies.Invoke(this);
                }
                injectedBinding = previousInjectedBinding;
                binding.WireState = WireState.Wired;
                bindings.Add(binding);
            }
        }

        /// <inheritdoc />
        public void InjectionDependency<T>()
            where T : class
        {
            var binding = GetBinding(typeof(T));
            if (binding is null)
            {
                if (parentDiContainer is null)
                {
                    ThrowHelper.ThrowTypeNotRegistered(typeof(T), injectedBinding);
                }
                parentDiContainer.InjectionDependency<T>();
                return;
            }
        }
        
        /// <inheritdoc />
        public void NullableInjectionDependency<T>()
            where T : class
        {
            var binding = GetBinding(typeof(T));
            if (binding is null)
            {
                parentDiContainer?.NullableInjectionDependency<T>();
                return;
            }
        }

        public object? ResolveContainer(Type type)
        {
            var binding = GetBinding(type);
            if (binding is not null)
            {
                return binding.Instance;
            }

            return parentDiContainer?.ResolveContainer(type);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Binding? GetBinding(Type type)
        {
            if (!bindingsByType.TryGetValue(type.TypeHandle.Value, out var node))
            {
                return null;
            }

            return node.Binding;
        }

        public void ResolveAllContainer(Type type, IList resolutions)
        {
            if (bindingsByType.TryGetValue(type.TypeHandle.Value, out var node))
            {
                resolutions.Add(node.Binding.Instance);

                BindingChainNode? current = node.Next;
                while (current is not null)
                {
                    resolutions.Add(current.Binding.Instance);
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
            disposables.Add(disposable);
        }
        
        public void QueueDispose(Action disposableAction)
        {
            disposables.Add(disposableAction);
        }
        
        public void QueueAsyncDispose(Func<ValueTask> disposableFuncAsync)
        {
            disposables.Add(disposableFuncAsync);
        }
        
        public void QueueAsyncDispose(IAsyncDisposable asyncDisposable)
        {
            disposables.Add(asyncDisposable);
        }
        
        public async ValueTask DisposeAsync()
        {
            // Mark disposed before cancelling so re-entrant DisposeAsync() calls return immediately.
            if (disposedValue)
            {
                return;
            }

            disposedValue = true;

            Exception? firstException = null;
            List<Exception>? exceptions = null;

            // Unregister from the external CancellationToken before disposing cancellationTokenSource
            // so concurrent cancellation cannot call Cancel() on a disposed CancellationTokenSource.
            try
            {
                cancellationTokenRegistration.Dispose();
            }
            catch (Exception ex)
            {
                RecordException(ex, ref firstException, ref exceptions);
            }

            try
            {
                cancellationTokenSource.Cancel();
            }
            catch (Exception ex)
            {
                RecordException(ex, ref firstException, ref exceptions);
            }

            try
            {
                cancellationTokenSource.Dispose();
            }
            catch (Exception ex)
            {
                RecordException(ex, ref firstException, ref exceptions);
            }

            try
            {
                for (int i = disposables.Count - 1; i >= 0; i--)
                {
                    var disposable = disposables[i];
                    try
                    {
                        switch (disposable)
                        {
                            case IAsyncDisposable asyncDisposableDisposable:
                                await asyncDisposableDisposable.DisposeAsync();
                                break;
                            case IDisposable disposableDisposable:
                                disposableDisposable.Dispose();
                                break;
                            case Action disposableAction:
                                disposableAction();
                                break;
                            case Func<ValueTask> disposableFuncAsync:
                                await disposableFuncAsync.Invoke();
                                break;
                            default:
                                throw new SwitchExpressionException(disposable);
                        }
                    }
                    catch (Exception ex)
                    {
                        RecordException(ex, ref firstException, ref exceptions);
                    }
                }
            }
            finally
            {
                disposables.Clear();
            }

            ThrowIfExceptions(firstException, exceptions);
        }

        private static void RecordException(Exception ex, ref Exception? firstException, ref List<Exception>? exceptions)
        {
            if (firstException is null)
            {
                firstException = ex;
            }
            else
            {
                exceptions ??= new List<Exception>(2) { firstException };
                exceptions.Add(ex);
            }
        }

        private static void ThrowIfExceptions(Exception? firstException, List<Exception>? exceptions)
        {
            if (exceptions is not null)
            {
                throw new AggregateException(exceptions);
            }

            if (firstException is not null)
            {
                ExceptionDispatchInfo.Capture(firstException).Throw();
            }
        }
    }
}
