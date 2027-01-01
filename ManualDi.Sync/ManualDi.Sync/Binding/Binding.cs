using System;

namespace ManualDi.Sync
{
    public delegate object? FromDelegate(IDiContainer c);
    public delegate void InjectDelegate(object o, IDiContainer c);
    public delegate void InitializeDelegate(object o);
    public delegate void DisposeDelegate(object o);

    public abstract class Binding
    {
        public abstract Type ConcreteType { get; }
        
        internal bool TryToDispose = true;
        internal object? FromDelegate; // Contains either FromDelegate or an instance of type TConcrete
        internal InjectDelegate? InjectionDelegate;
        internal InitializeDelegate? InitializationDelegate;

        internal object? Instance;
        internal bool isResolving;
    }

    public sealed class Binding<TConcrete> : Binding
        where TConcrete : class
    {
        public override Type ConcreteType => typeof(TConcrete);

        public Binding<TConcrete> FromKeyed<TKey>()
            where TKey : struct
        {
            FromDelegate fromDelegate = static c => c.ResolveKeyed<TConcrete, TKey>();
            FromDelegate = fromDelegate;
            TryToDispose = false;
            return this;
        }
    }
}
