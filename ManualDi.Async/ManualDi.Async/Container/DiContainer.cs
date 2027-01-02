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
    public sealed class DiContainer : IDiContainer, IDependencyResolver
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
        private readonly IDependencyResolver? parentDependencyResolver;
        private Binding? injectedBinding;
        private readonly CancellationTokenSource cancellationTokenSource;
        private CancellationTokenRegistration cancellationTokenRegistration;
        private readonly List<object> disposables;
        private bool disposedValue;
        private bool hasAnyInjection;
        private bool hasAnyInitialization;
        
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
            this.parentDependencyResolver = parentDiContainer as IDependencyResolver;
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
        
        internal ValueTask InitializeCreate()
        {
            var bindingsList = bindings;
            var count = bindingsList.Count;
            bool anyInjection = false;
            bool anyInitialization = false;
            for (int i = 0; i < count; i++)
            {
                var binding = bindingsList[i];
                injectedBinding = binding;

                var fromDelegate = binding.FromDelegate;
                if (fromDelegate is not null)
                {
                    var created = fromDelegate.Invoke(this);
                    if (created is null)
                    {
                        ThrowHelper.ThrowCouldNotCreateObject(binding);
                    }

                    binding.Instance = created;
                    if (binding.TryToDispose)
                    {
                        QueueDisposable(created);
                    }
                    if (binding.HasExtraData)
                    {
                        InvokeCustomDispose(binding, created);
                    }
                }
                else if (TryCreateNonSyncBinding(binding, i, out var pendingTask))
                {
                    hasAnyInjection = true;
                    hasAnyInitialization = true;
                    return pendingTask;
                }

                anyInjection |= binding.HasInjection;
                anyInitialization |= binding.HasInitialization;
            }

            hasAnyInjection = anyInjection;
            hasAnyInitialization = anyInitialization;
            return default;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryCreateNonSyncBinding(Binding binding, int index, out ValueTask pendingTask)
        {
            if (binding.FromKind == FromKind.Instance)
            {
                FinishCreate(binding, binding.GetNonSyncFrom()!);
                pendingTask = default;
                return false;
            }

            if (binding.FromKind == FromKind.Async)
            {
                var ct = CancellationToken;
                var createTask = binding.StartFromAsync(this, binding.GetNonSyncFrom()!, ct);
                if (!createTask.IsCompletedSuccessfully)
                {
                    pendingTask = InitializeCreateAsync(index, createTask, ct);
                    return true;
                }

                FinishCreate(binding, binding.ExtractFromAsyncResult(createTask));
                pendingTask = default;
                return false;
            }

            ThrowHelper.ThrowFromDelegateIsNull(binding);
            pendingTask = default;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void FinishCreate(Binding binding, object instance)
        {
            binding.Instance = instance;

            if (binding.TryToDispose)
            {
                QueueDisposable(instance);
            }

            if (binding.HasExtraData)
            {
                InvokeCustomDispose(binding, instance);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void InvokeCustomDispose(Binding binding, object instance)
        {
            ((ExtraBindingData)binding.Dependencies!).DisposeDelegate?.Invoke(instance, this);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void QueueDisposable(object instance)
        {
            switch (instance)
            {
                case IAsyncDisposable asyncDisposable:
                    QueueAsyncDispose(asyncDisposable);
                    break;
                case IDisposable disposable:
                    QueueDispose(disposable);
                    break;
            }
        }

        private async ValueTask InitializeCreateAsync(int index, Task pendingCreateTask, CancellationToken ct)
        {
            await pendingCreateTask;
            var binding = bindings[index];
            FinishCreate(binding, binding.ExtractFromAsyncResult(pendingCreateTask));

            var count = bindings.Count;
            for (int i = index + 1; i < count; i++)
            {
                binding = bindings[i];
                injectedBinding = binding;

                object instance;
                var fromDelegate = binding.FromDelegate;
                if (fromDelegate is not null)
                {
                    var created = fromDelegate.Invoke(this);
                    if (created is null)
                    {
                        ThrowHelper.ThrowCouldNotCreateObject(binding);
                    }
                    instance = created;
                }
                else if (binding.FromKind == FromKind.Instance)
                {
                    instance = binding.GetNonSyncFrom()!;
                }
                else if (binding.FromKind == FromKind.Async)
                {
                    var createTask = binding.StartFromAsync(this, binding.GetNonSyncFrom()!, ct);
                    if (!createTask.IsCompletedSuccessfully)
                    {
                        await createTask;
                    }
                    instance = binding.ExtractFromAsyncResult(createTask);
                }
                else
                {
                    ThrowHelper.ThrowFromDelegateIsNull(binding);
                    return;
                }

                FinishCreate(binding, instance);
            }
        }

        internal void InitializeInject()
        {
            if (!hasAnyInjection)
            {
                return;
            }

            var bindingsList = bindings;
            var count = bindingsList.Count;
            for (int i = 0; i < count; i++)
            {
                var binding = bindingsList[i];
                if (binding.HasInjection)
                {
                    injectedBinding = binding;
                    binding.InvokeInject(this);
                }
            }
        }

        internal ValueTask InitializeInitialize()
        {
            if (!hasAnyInitialization)
            {
                injectedBinding = null;
                return default;
            }

            var ct = CancellationToken;
            var bindingsList = bindings;
            var count = bindingsList.Count;
            for (int i = 0; i < count; i++)
            {
                var binding = bindingsList[i];
                if (binding.HasInitialization)
                {
                    injectedBinding = binding;
                    var initTask = binding.InvokeInitialize(ct);
                    if (initTask is not null && !initTask.IsCompletedSuccessfully)
                    {
                        return InitializeInitializeAsync(i, initTask, ct);
                    }
                }
            }

            injectedBinding = null;
            return default;
        }

        private async ValueTask InitializeInitializeAsync(int index, Task pendingInitTask, CancellationToken ct)
        {
            await pendingInitTask;

            var count = bindings.Count;
            for (int i = index + 1; i < count; i++)
            {
                var binding = bindings[i];
                if (binding.HasInitialization)
                {
                    injectedBinding = binding;
                    var initTask = binding.InvokeInitialize(ct);
                    if (initTask is not null && !initTask.IsCompletedSuccessfully)
                    {
                        await initTask;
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
                    binding.GetDependencies()?.Invoke(this);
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
                        binding.GetDependencies()?.Invoke(this);
                        binding.WireState = WireState.Wired;
                        bindings.Add(binding);
                    }
                    current = current.Next;
                }
            }
        }
        
        void IDependencyResolver.ConstructorDependency<T>()
        {
            var binding = GetBinding(typeof(T));
            if (binding is null)
            {
                if (parentDependencyResolver is not null)
                {
                    parentDependencyResolver.ConstructorDependency<T>();
                    return;
                }

                if (parentDiContainer is null || !parentDiContainer.WouldResolveContainer(typeof(T)))
                {
                    ThrowHelper.ThrowTypeNotRegistered(typeof(T), injectedBinding);
                }
                return;
            }
            
            WireDependencyBinding(binding, typeof(T));
        }
        
        void IDependencyResolver.NullableConstructorDependency<T>()
        {
            var binding = GetBinding(typeof(T));
            if (binding is null)
            {
                parentDependencyResolver?.NullableConstructorDependency<T>();
                return;
            }
            
            WireDependencyBinding(binding, typeof(T));
        }

        void IDependencyResolver.AllConstructorDependency<T>()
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

            parentDependencyResolver?.AllConstructorDependency<T>();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void WireDependencyBinding(Binding binding, Type apparentType)
        {
            if (binding.WireState == WireState.Wired)
            {
                return;
            }

            WireDependencyBindingSlow(binding, apparentType);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void WireDependencyBindingSlow(Binding binding, Type apparentType)
        {
            if (binding.WireState == WireState.Wiring)
            {
                ThrowHelper.ThrowCircularDependency(apparentType, injectedBinding);
            }

            binding.WireState = WireState.Wiring;
            var previousInjectedBinding = injectedBinding;
            injectedBinding = binding;
            binding.GetDependencies()?.Invoke(this);
            injectedBinding = previousInjectedBinding;
            binding.WireState = WireState.Wired;
            bindings.Add(binding);
        }

        void IDependencyResolver.InjectionDependency<T>()
        {
            var binding = GetBinding(typeof(T));
            if (binding is null)
            {
                if (parentDependencyResolver is not null)
                {
                    parentDependencyResolver.InjectionDependency<T>();
                    return;
                }

                if (parentDiContainer is null || !parentDiContainer.WouldResolveContainer(typeof(T)))
                {
                    ThrowHelper.ThrowTypeNotRegistered(typeof(T), injectedBinding);
                }
                return;
            }
        }
        
        void IDependencyResolver.NullableInjectionDependency<T>()
        {
            var binding = GetBinding(typeof(T));
            if (binding is null)
            {
                parentDependencyResolver?.NullableInjectionDependency<T>();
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
