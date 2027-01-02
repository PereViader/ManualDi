using System;
using System.Runtime.CompilerServices;

namespace ManualDi.Sync
{
    public delegate TConcrete FromDelegate<out TConcrete>(IDiContainer c) where TConcrete : class;
    public delegate void InjectDelegate<TConcrete>(TConcrete o, IDiContainer c) where TConcrete : class;
    public delegate void InitializeDelegate<TConcrete>(TConcrete o) where TConcrete : class;
    public delegate void DisposeDelegate<in TConcrete>(TConcrete o) where TConcrete : class;

    internal enum ResolutionState : byte
    {
        Unresolved,
        Resolving,
        Resolved
    }

    public abstract class Binding
    {
        public abstract Type ConcreteType { get; }

        internal FromDelegate<object>? FromDelegate;
        internal object? Instance; // Holds FromInstance value before resolution and resolved instance after
        internal bool TryToDispose = true;
        internal ResolutionState ResolutionState;
        internal bool HasInjection;
        internal bool HasInitialization;

        internal abstract void InvokeInject(DiContainer diContainer);
        internal abstract void InvokeInitialize();
    }

    public sealed class Binding<TConcrete> : Binding
        where TConcrete : class
    {
        internal InjectDelegate<TConcrete>? InjectionDelegate;
        internal InitializeDelegate<TConcrete>? InitializationDelegate;

        public override Type ConcreteType => typeof(TConcrete);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Binding<TConcrete> FromMethod(FromDelegate<TConcrete> fromDelegate)
        {
            FromDelegate = fromDelegate;
            Instance = null;
            return this;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Binding<TConcrete> FromInstance(TConcrete instance)
        {
            Instance = instance;
            FromDelegate = null;
            return this;
        }

        public Binding<TConcrete> FromKeyed<TKey>()
            where TKey : struct
        {
            FromDelegate<TConcrete> fromDelegate = static c => c.ResolveKeyed<TConcrete, TKey>();
            FromDelegate = fromDelegate;
            Instance = null;
            TryToDispose = false;
            return this;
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

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Binding<TConcrete> Initialize(InitializeDelegate<TConcrete> initializationDelegate)
        {
            if (initializationDelegate is not null)
            {
                InitializationDelegate += initializationDelegate;
                HasInitialization = true;
            }
            return this;
        }

        public Binding<TConcrete> Dispose(DisposeDelegate<TConcrete> disposeDelegate)
        {
            if (disposeDelegate is not null)
            {
                Inject((o, c) => c.QueueDispose(() => disposeDelegate.Invoke(o)));
            }
            return this;
        }

        internal override void InvokeInject(DiContainer diContainer)
        {
            InjectionDelegate!.Invoke((TConcrete)Instance!, diContainer);
        }

        internal override void InvokeInitialize()
        {
            InitializationDelegate!.Invoke((TConcrete)Instance!);
        }
    }
}
