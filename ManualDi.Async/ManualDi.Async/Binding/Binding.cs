using System;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    // Note: By having short parameter names on delegates, IDE autocomplete will create lambdas with these short names
    // We usually don't want abbreviated parameter names, but in this case because we are very likely to need to write
    // lots of lambdas, and the lambda parameters are always the same, short parameter names will be more readable
    public delegate object? FromDelegate(IDiContainer c);
    public delegate Task<object?> FromAsyncDelegate(IDiContainer c, CancellationToken ct);
    public delegate void InjectDelegate(object o, IDiContainer c);
    public delegate void InitializeDelegate(object o);
    public delegate Task InitializeAsyncDelegate(object o, CancellationToken ct);
    public delegate void DisposeObjectDelegate(object o);
    public delegate Action DisposeObjectContextDelegate(object o, IDiContainer c);
    public delegate ValueTask AsyncDisposeObjectDelegate(object o);
    public delegate Func<ValueTask> AsyncDisposeObjectContextDelegate(object o, IDiContainer c);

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

    public abstract class Binding
    {
        public abstract Type ConcreteType { get; }
        
        internal bool TryToDispose = true;
        internal Action<IDependencyResolver>? Dependencies;
        internal object? FromDelegate; //Contains either FromDelegate or FromAsyncDelegate or an instance of type TConcrete
        internal InjectDelegate? InjectionDelegate;
        internal object? InitializationDelegate;
        
        internal WireState WireState;
        internal object? Instance;

        internal void ClearBuildReferences()
        {
            Dependencies = null;
            FromDelegate = null;
            InjectionDelegate = null;
            InitializationDelegate = null;
        }
    }

    public sealed class Binding<TConcrete> : Binding
        where TConcrete : class
    {
        public override Type ConcreteType => typeof(TConcrete);
    }
}
