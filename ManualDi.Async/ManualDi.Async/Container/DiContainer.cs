using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    public sealed class DiContainer : IDiContainer
    {
        public const string FailureDebugReportKey = "ManualDi.FailureDebugReport";

        private readonly Dictionary<IntPtr, BindingNode> bindingsByType;
        private readonly List<Binding> bindings;
        private readonly IDiContainer? parentDiContainer;
        private Binding? injectedBinding;

        internal bool HasParent
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => parentDiContainer is not null;
        }
        private readonly CancellationTokenSource cancellationTokenSource;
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
            SetupBindings();
        }
        
        public string GetFailureDebugReport()
        {
            var stringBuilder = new StringBuilder();
            foreach (var binding in bindings)
            {
                stringBuilder.AppendLine($"Concrete: {binding.ConcreteType}");
            }
            
            return stringBuilder.ToString();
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

        internal async ValueTask InitializeInject()
        {
            var ct = CancellationToken;
            var count = bindings.Count;
            for (int i = 0; i < count; i++)
            {
                injectedBinding = bindings[i];

                switch (injectedBinding.InjectionDelegate)
                {
                    case InjectAsyncDelegate injectAsyncDelegate:
                    {
                        await injectAsyncDelegate.Invoke(injectedBinding.Instance!, this, ct);
                        break;
                    }

                    case InjectDelegate injectDelegate:
                    {
                        injectDelegate.Invoke(injectedBinding.Instance!, this);
                        break;
                    }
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
                
                switch (injectedBinding.InitializationDelegate)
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
            
            injectedBinding = null;
        }

        private void SetupBindings()
        {
            foreach (var node in bindingsByType.Values)
            {
                var binding = node.Binding;
                if (binding.WireState == WireState.Unwired)
                {
                    binding.WireState = WireState.Wiring;
                    injectedBinding = binding;
                    binding.Dependencies?.Invoke(this);
                    binding.WireState = WireState.Wired;
                    bindings.Add(binding);
                }

                var current = node.Next;
                while (current is not null)
                {
                    binding = current.Binding;
                    if (binding.WireState == WireState.Unwired)
                    {
                        binding.WireState = WireState.Wiring;
                        injectedBinding = binding;
                        binding.Dependencies?.Invoke(this);
                        binding.WireState = WireState.Wired;
                        bindings.Add(binding);
                    }
                    current = current.Next;
                }
            }
        }
        
        /// <inheritdoc />
        public void ConstructorDependency<T>()
        {
#if UNITY_5_3_OR_NEWER
            var binding = GetBinding(TypeHandleCache<T>.Value);
#else
            var binding = GetBinding(typeof(T).TypeHandle.Value);
#endif
            if (binding is null)
            {
                if (parentDiContainer is null)
                {
                    ThrowHelper.ThrowTypeNotRegistered(typeof(T), injectedBinding);
                }
                parentDiContainer.ConstructorDependency<T>();
                return;
            }
            
            if (!TryWireDependencyBinding(binding))
            {
                ThrowHelper.ThrowCircularDependency(typeof(T), injectedBinding);
            }
        }
        
        /// <inheritdoc />
        public void NullableConstructorDependency<T>()
        {
#if UNITY_5_3_OR_NEWER
            var binding = GetBinding(TypeHandleCache<T>.Value);
#else
            var binding = GetBinding(typeof(T).TypeHandle.Value);
#endif
            if (binding is null)
            {
                parentDiContainer?.NullableConstructorDependency<T>();
                return;
            }
            
            if (!TryWireDependencyBinding(binding))
            {
                ThrowHelper.ThrowCircularDependency(typeof(T), injectedBinding);
            }
        }

        /// <inheritdoc />
        public void AllConstructorDependency<T>()
        {
#if UNITY_5_3_OR_NEWER
            var typeHandle = TypeHandleCache<T>.Value;
#else
            var typeHandle = typeof(T).TypeHandle.Value;
#endif
            if (bindingsByType.TryGetValue(typeHandle, out var node))
            {
                if (!TryWireDependencyBinding(node.Binding))
                {
                    ThrowHelper.ThrowCircularDependency(typeof(T), injectedBinding);
                }

                var current = node.Next;
                while (current is not null)
                {
                    if (!TryWireDependencyBinding(current.Binding))
                    {
                        ThrowHelper.ThrowCircularDependency(typeof(T), injectedBinding);
                    }
                    current = current.Next;
                }
            }

            parentDiContainer?.AllConstructorDependency<T>();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryWireDependencyBinding(Binding binding)
        {
            if (binding.WireState == WireState.Wiring)
            {
                return false;
            }
            else if (binding.WireState == WireState.Unwired)
            {
                binding.WireState = WireState.Wiring;
                var previousInjectedBinding = injectedBinding;
                injectedBinding = binding;
                binding.Dependencies?.Invoke(this);
                injectedBinding = previousInjectedBinding;
                binding.WireState = WireState.Wired;
                bindings.Add(binding);
            }
            return true;
        }

        /// <inheritdoc />
        public void InjectionDependency<T>()
        {
#if UNITY_5_3_OR_NEWER
            var typeHandle = TypeHandleCache<T>.Value;
#else
            var typeHandle = typeof(T).TypeHandle.Value;
#endif
            if (!bindingsByType.ContainsKey(typeHandle))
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
        {
#if UNITY_5_3_OR_NEWER
            var typeHandle = TypeHandleCache<T>.Value;
#else
            var typeHandle = typeof(T).TypeHandle.Value;
#endif
            if (!bindingsByType.ContainsKey(typeHandle))
            {
                parentDiContainer?.NullableInjectionDependency<T>();
                return;
            }
        }

        public object? ResolveContainer(Type type)
        {
            var resolution = ResolveContainer(type.TypeHandle.Value);
            if (resolution is null && parentDiContainer is not null)
            {
                return ResolveCustomParentContainer(type);
            }

            return resolution;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal object? ResolveCustomParentContainer(Type type)
        {
            return GetCustomParentContainer()?.ResolveContainer(type);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private IDiContainer? GetCustomParentContainer()
        {
            var current = parentDiContainer;
            while (current is DiContainer parent)
            {
                current = parent.parentDiContainer;
            }

            return current;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal object? ResolveContainer(IntPtr typeHandle)
        {
            if (bindingsByType.TryGetValue(typeHandle, out var node))
            {
                return node.Binding.Instance;
            }

            if (parentDiContainer is null)
            {
                return null;
            }

            return ResolveParentContainer(typeHandle);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private object? ResolveParentContainer(IntPtr typeHandle)
        {
            var current = parentDiContainer;
            while (current is DiContainer parent)
            {
                if (parent.bindingsByType.TryGetValue(typeHandle, out var node))
                {
                    return node.Binding.Instance;
                }

                current = parent.parentDiContainer;
            }

            return null;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Binding? GetBinding(IntPtr typeHandle)
        {
            if (!bindingsByType.TryGetValue(typeHandle, out var node))
            {
                return null;
            }

            return node.Binding;
        }

        public void ResolveAllContainer(Type type, IList resolutions)
        {
            ResolveAllContainer(type.TypeHandle.Value, resolutions);
            if (parentDiContainer is not null)
            {
                ResolveAllCustomParentContainer(type, resolutions);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void ResolveAllCustomParentContainer(Type type, IList resolutions)
        {
            GetCustomParentContainer()?.ResolveAllContainer(type, resolutions);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ResolveAllContainer(IntPtr typeHandle, IList resolutions)
        {
            ResolveAllLocal(typeHandle, resolutions);

            if (parentDiContainer is DiContainer parent)
            {
                parent.ResolveAllParentContainer(typeHandle, resolutions);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ResolveAllParentContainer(IntPtr typeHandle, IList resolutions)
        {
            IDiContainer? current = this;
            while (current is DiContainer parent)
            {
                parent.ResolveAllLocal(typeHandle, resolutions);
                current = parent.parentDiContainer;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ResolveAllLocal(IntPtr typeHandle, IList resolutions)
        {
            if (bindingsByType.TryGetValue(typeHandle, out var node))
            {
                resolutions.Add(node.Binding.Instance);

                var current = node.Next;
                while (current is not null)
                {
                    resolutions.Add(current.Binding.Instance);
                    current = current.Next;
                }
            }
        }

        public bool WouldResolveContainer(Type type)
        {
            if (WouldResolveContainer(type.TypeHandle.Value))
            {
                return true;
            }

            return parentDiContainer is not null && WouldResolveCustomParentContainer(type);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal bool WouldResolveCustomParentContainer(Type type)
        {
            return GetCustomParentContainer()?.WouldResolveContainer(type) ?? false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool WouldResolveContainer(IntPtr typeHandle)
        {
            if (bindingsByType.ContainsKey(typeHandle))
            {
                return true;
            }

            if (parentDiContainer is null)
            {
                return false;
            }

            return WouldResolveParentContainer(typeHandle);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool WouldResolveParentContainer(IntPtr typeHandle)
        {
            var current = parentDiContainer;
            while (current is DiContainer parent)
            {
                if (parent.bindingsByType.ContainsKey(typeHandle))
                {
                    return true;
                }

                current = parent.parentDiContainer;
            }

            return false;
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
            if (disposedValue)
            {
                return;
            }
            
            disposedValue = true;

            cancellationTokenSource.Cancel();
            cancellationTokenSource.Dispose();
            
            for (int i = disposables.Count - 1; i >= 0; i--)
            {
                var disposable = disposables[i];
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

            disposables.Clear();
        }
    }
}
