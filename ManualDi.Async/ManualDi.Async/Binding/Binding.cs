using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    // Note: By having short parameter names on delegates, IDE autocomplete will create lambdas with these short names
    // We usually don't want abbreviated parameter names, but in this case because we are very likely to need to write
    // lots of lambdas, and the lambda parameters are always the same, short parameter names will be more readable
    public delegate TConcrete FromDelegate<out TConcrete>(IDiContainer c) where TConcrete : class;
    public delegate Task<TConcrete> FromAsyncDelegate<TConcrete>(IDiContainer c, CancellationToken ct) where TConcrete : class;
    public delegate void InjectDelegate<TConcrete>(TConcrete o, IDiContainer c) where TConcrete : class;
    public delegate void InitializeDelegate<TConcrete>(TConcrete o) where TConcrete : class;
    public delegate Task InitializeAsyncDelegate<in TConcrete>(TConcrete o, CancellationToken ct) where TConcrete : class;
    public delegate void DisposeDelegate<in TConcrete>(TConcrete o) where TConcrete : class;
    public delegate ValueTask DisposeAsyncDelegate<in TConcrete>(TConcrete o) where TConcrete : class;

    /// <summary>
    /// Declares dependencies for a binding so <see cref="DiContainer"/> can determine creation, injection, and initialization order.
    /// </summary>
    public interface IDependencyResolver
    {
        /// <summary>
        /// Declares a required single dependency on <typeparamref name="T"/>.
        /// Enforces creation, injection, and initialization order and throws if <typeparamref name="T"/> is not registered.
        /// </summary>
        void ConstructorDependency<T>() where T : class;

        /// <summary>
        /// Declares an optional single dependency on <typeparamref name="T"/>.
        /// Enforces ordering on the resolved binding if <typeparamref name="T"/> is registered, without throwing if missing.
        /// </summary>
        void NullableConstructorDependency<T>() where T : class;

        /// <summary>
        /// Declares a multi-binding dependency on all registrations of <typeparamref name="T"/> (used with <c>ResolveAll&lt;T&gt;()</c>).
        /// Wires every binding in the <typeparamref name="T"/> chain and propagates to parent containers.
        /// </summary>
        void AllConstructorDependency<T>() where T : class;

        /// <summary>
        /// Declares a required cyclic dependency on <typeparamref name="T"/>.
        /// Validates that <typeparamref name="T"/> is registered without enforcing creation, injection, or initialization order.
        /// </summary>
        void InjectionDependency<T>() where T : class;

        /// <summary>
        /// Declares an optional or collection cyclic dependency on <typeparamref name="T"/>.
        /// Neither enforces ordering nor throws if <typeparamref name="T"/> is not registered.
        /// </summary>
        void NullableInjectionDependency<T>() where T : class;
    }

    internal enum WireState : byte
    {
        Unwired,
        Wiring,
        Wired
    }

    internal enum FromKind : byte
    {
        None,
        Instance,
        Async
    }

    internal sealed class ExtraBindingData
    {
        public Action<IDependencyResolver>? Dependencies;
        public object? From;
        public Action<object, IDiContainer>? DisposeDelegate;
    }

    public abstract class Binding
    {
        public abstract Type ConcreteType { get; }
        
        internal object? Dependencies; // Holds Action<IDependencyResolver>, FromInstance, FromAsyncDelegate, or ExtraBindingData
        internal FromDelegate<object>? FromDelegate;
        internal object? Instance; // Always null before InitializeCreate; holds created instance once created
        
        internal bool TryToDispose = true;
        internal WireState WireState;
        internal bool DependenciesVisited;
        internal FromKind FromKind;
        internal bool HasInjection;
        internal bool HasInitialization;
        internal bool IsAsyncInitialization;
        internal bool HasExtraData;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void AddDependencies(Action<IDependencyResolver> action)
        {
            if (Dependencies is null)
            {
                Dependencies = action;
            }
            else
            {
                AddDependenciesSlow(action);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void AddDependenciesSlow(Action<IDependencyResolver> action)
        {
            if (action is null)
            {
                return;
            }

            if (HasExtraData)
            {
                ((ExtraBindingData)Dependencies!).Dependencies += action;
            }
            else if (FromKind == FromKind.None)
            {
                Dependencies = (Action<IDependencyResolver>)Dependencies! + action;
            }
            else
            {
                Dependencies = new ExtraBindingData
                {
                    From = Dependencies,
                    Dependencies = action
                };
                HasExtraData = true;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Action<IDependencyResolver>? GetDependencies()
        {
            if (!HasExtraData && FromKind == FromKind.None)
            {
                return (Action<IDependencyResolver>?)Dependencies;
            }

            return GetDependenciesSlow();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private Action<IDependencyResolver>? GetDependenciesSlow()
        {
            return HasExtraData ? ((ExtraBindingData)Dependencies!).Dependencies : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void ClearNonSyncFrom()
        {
            if (HasExtraData)
            {
                ((ExtraBindingData)Dependencies!).From = null;
            }
            else
            {
                Dependencies = null;
            }
            FromKind = FromKind.None;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void SetNonSyncFrom(object? value, FromKind kind)
        {
            FromDelegate = null;
            if (HasExtraData)
            {
                ((ExtraBindingData)Dependencies!).From = value;
                FromKind = kind;
            }
            else if (FromKind == FromKind.None && Dependencies is not null)
            {
                PromoteToExtraWithFrom(value, kind);
            }
            else
            {
                Dependencies = value;
                FromKind = kind;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void PromoteToExtraWithFrom(object? value, FromKind kind)
        {
            Dependencies = new ExtraBindingData
            {
                Dependencies = (Action<IDependencyResolver>)Dependencies!,
                From = value
            };
            HasExtraData = true;
            FromKind = kind;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal object? GetNonSyncFrom()
        {
            return HasExtraData
                ? ((ExtraBindingData)Dependencies!).From
                : Dependencies;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void AddDisposeDelegate(Action<object, IDiContainer> disposeDelegate)
        {
            if (HasExtraData)
            {
                ((ExtraBindingData)Dependencies!).DisposeDelegate += disposeDelegate;
            }
            else if (FromKind == FromKind.None)
            {
                Dependencies = new ExtraBindingData
                {
                    Dependencies = (Action<IDependencyResolver>?)Dependencies,
                    DisposeDelegate = disposeDelegate
                };
                HasExtraData = true;
            }
            else
            {
                Dependencies = new ExtraBindingData
                {
                    From = Dependencies,
                    DisposeDelegate = disposeDelegate
                };
                HasExtraData = true;
            }
        }

        internal abstract Task StartFromAsync(DiContainer diContainer, object from, CancellationToken ct);
        internal abstract object ExtractFromAsyncResult(Task task);
        internal abstract void InvokeInject(DiContainer diContainer);
        internal abstract Task? InvokeInitialize(CancellationToken ct);
    }

    public sealed class Binding<TConcrete> : Binding
        where TConcrete : class
    {
        internal InjectDelegate<TConcrete>? InjectionDelegate;
        internal object? InitializationDelegate;

        public override Type ConcreteType => typeof(TConcrete);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Binding<TConcrete> FromMethod(FromDelegate<TConcrete> fromDelegate)
        {
            FromDelegate = fromDelegate;
            if (FromKind != FromKind.None)
            {
                ClearNonSyncFrom();
            }
            return this;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Binding<TConcrete> FromMethodAsync(FromAsyncDelegate<TConcrete> fromAsyncDelegate)
        {
            SetNonSyncFrom(fromAsyncDelegate, fromAsyncDelegate is null ? FromKind.None : FromKind.Async);
            return this;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Binding<TConcrete> FromInstance(TConcrete instance)
        {
            SetNonSyncFrom(instance, instance is null ? FromKind.None : FromKind.Instance);
            return this;
        }

        public Binding<TConcrete> FromKeyed<TKey>()
            where TKey : struct
        {
            return this
                .FromMethod(static c => c.ResolveKeyed<TConcrete, TKey>())
                .DependsOn(static d => d.ConstructorDependency<Keyed<TConcrete, TKey>>())
                .SkipDisposable();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Binding<TConcrete> Inject(InjectDelegate<TConcrete> injectionDelegate)
        {
            if (injectionDelegate is not null)
            {
                InjectionDelegate += injectionDelegate;
                HasInjection = true;
            }
            return this;
        }

        public Binding<TConcrete> Initialize(InitializeDelegate<TConcrete> initializationDelegate)
        {
            if (initializationDelegate is null)
            {
                return this;
            }

            if (InitializationDelegate is null)
            {
                InitializationDelegate = initializationDelegate;
                HasInitialization = true;
            }
            else if (!IsAsyncInitialization)
            {
                InitializationDelegate = (InitializeDelegate<TConcrete>)InitializationDelegate + initializationDelegate;
            }
            else
            {
                InitializationDelegate = CombineAsyncAndSyncInitialize(
                    (InitializeAsyncDelegate<TConcrete>)InitializationDelegate,
                    initializationDelegate);
            }
            return this;
        }

        public Binding<TConcrete> InitializeAsync(InitializeAsyncDelegate<TConcrete> initializationAsyncDelegate)
        {
            if (initializationAsyncDelegate is null)
            {
                return this;
            }

            if (InitializationDelegate is null)
            {
                InitializationDelegate = initializationAsyncDelegate;
                HasInitialization = true;
                IsAsyncInitialization = true;
            }
            else if (!IsAsyncInitialization)
            {
                InitializationDelegate = CombineSyncAndAsyncInitialize(
                    (InitializeDelegate<TConcrete>)InitializationDelegate,
                    initializationAsyncDelegate);
                IsAsyncInitialization = true;
            }
            else
            {
                InitializationDelegate = CombineAsyncAndAsyncInitialize(
                    (InitializeAsyncDelegate<TConcrete>)InitializationDelegate,
                    initializationAsyncDelegate);
            }
            return this;
        }

        private static InitializeAsyncDelegate<TConcrete> CombineAsyncAndSyncInitialize(
            InitializeAsyncDelegate<TConcrete> existingAsync,
            InitializeDelegate<TConcrete> nextSync)
        {
            return async (o, ct) =>
            {
                await existingAsync(o, ct);
                nextSync(o);
            };
        }

        private static InitializeAsyncDelegate<TConcrete> CombineSyncAndAsyncInitialize(
            InitializeDelegate<TConcrete> existingSync,
            InitializeAsyncDelegate<TConcrete> nextAsync)
        {
            return (o, ct) =>
            {
                existingSync(o);
                return nextAsync(o, ct);
            };
        }

        private static InitializeAsyncDelegate<TConcrete> CombineAsyncAndAsyncInitialize(
            InitializeAsyncDelegate<TConcrete> existingAsync,
            InitializeAsyncDelegate<TConcrete> nextAsync)
        {
            return async (o, ct) =>
            {
                await existingAsync(o, ct);
                await nextAsync(o, ct);
            };
        }

        public Binding<TConcrete> Dispose(DisposeDelegate<TConcrete> disposeDelegate)
        {
            if (disposeDelegate is not null)
            {
                AddDisposeDelegate((o, c) =>
                {
                    var instance = (TConcrete)o;
                    c.QueueDispose(() => disposeDelegate.Invoke(instance));
                });
            }
            return this;
        }

        public Binding<TConcrete> DisposeAsync(DisposeAsyncDelegate<TConcrete> disposeAsyncDelegate)
        {
            if (disposeAsyncDelegate is not null)
            {
                AddDisposeDelegate((o, c) =>
                {
                    var instance = (TConcrete)o;
                    c.QueueAsyncDispose(() => disposeAsyncDelegate.Invoke(instance));
                });
            }
            return this;
        }

        internal override Task StartFromAsync(DiContainer diContainer, object from, CancellationToken ct)
        {
            return ((FromAsyncDelegate<TConcrete>)from).Invoke(diContainer, ct);
        }

        internal override object ExtractFromAsyncResult(Task task)
        {
            var instance = ((Task<TConcrete>)task).Result;
            if (instance is null)
            {
                ThrowHelper.ThrowCouldNotCreateObject(this);
            }
            return instance;
        }

        internal override void InvokeInject(DiContainer diContainer)
        {
            InjectionDelegate!.Invoke((TConcrete)Instance!, diContainer);
        }

        internal override Task? InvokeInitialize(CancellationToken ct)
        {
            if (IsAsyncInitialization)
            {
                var task = ((InitializeAsyncDelegate<TConcrete>)InitializationDelegate!).Invoke((TConcrete)Instance!, ct);
                if (task is null)
                {
                    throw new NullReferenceException();
                }
                return task;
            }

            ((InitializeDelegate<TConcrete>)InitializationDelegate!).Invoke((TConcrete)Instance!);
            return null;
        }
    }
}
