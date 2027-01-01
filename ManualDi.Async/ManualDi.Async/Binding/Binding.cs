using System;
using System.Runtime.CompilerServices;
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

    internal sealed class FromWithDispose
    {
        public object? From;
        public InjectDelegate? DisposeDelegate;
    }

    public abstract class Binding
    {
        public abstract Type ConcreteType { get; }
        
        internal Action<IDependencyResolver>? Dependencies;
        internal object? FromDelegate; // Contains FromDelegate, FromAsyncDelegate, an instance of type TConcrete, or FromWithDispose
        internal InjectDelegate? InjectionDelegate;
        internal object? InitializationDelegate;
        internal object? Instance;
        
        internal bool TryToDispose = true;
        internal WireState WireState;
        internal bool DependenciesVisited;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void SetFrom(object? from)
        {
            if (FromDelegate is FromWithDispose fromWithDispose)
            {
                fromWithDispose.From = from;
            }
            else
            {
                FromDelegate = from;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal object? GetFrom()
        {
            return FromDelegate is FromWithDispose fromWithDispose
                ? fromWithDispose.From
                : FromDelegate;
        }
    }

    public sealed class Binding<TConcrete> : Binding
        where TConcrete : class
    {
        public override Type ConcreteType => typeof(TConcrete);

        public Binding<TConcrete> FromKeyed<TKey>()
            where TKey : struct
        {
            return this
                .FromMethod(static c => c.ResolveKeyed<TConcrete, TKey>())
                .DependsOn(static d => d.ConstructorDependency<Keyed<TConcrete, TKey>>())
                .SkipDisposable();
        }
    }
}
