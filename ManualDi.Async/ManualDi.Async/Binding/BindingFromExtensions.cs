using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class BindingFromExtensions
    {
        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> FromMethod<TConcrete>(
            Binding<TConcrete> binding,
            FromDelegate<TConcrete> fromDelegate
        )
            where TConcrete : class
        {
            binding.FromDelegate = fromDelegate;
            if (binding.FromKind != FromKind.None)
            {
                binding.ClearNonSyncFrom();
            }
            return binding;
        }

        public static FromAsyncDelegate<TConcrete>? GetFromAsyncDelegateNullable<TConcrete>(
            this Binding<TConcrete> binding
        )
            where TConcrete : class
        {
            return binding.FromKind == FromKind.Async
                ? (FromAsyncDelegate<TConcrete>?)binding.GetNonSyncFrom()
                : null;
        }
        
        public static FromDelegate<TConcrete>? GetFromDelegateNullable<TConcrete>(
            this Binding<TConcrete> binding
        )
            where TConcrete : class
        {
            return (FromDelegate<TConcrete>?)binding.FromDelegate;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TBinding DependsOn<TBinding>(
            this TBinding binding,
            Action<IDependencyResolver> action
        )
            where TBinding : Binding
        {
            binding.AddDependencies(action);
            return binding;
        }
        
        public static Binding<TConcrete> FromContainerResolve<TConcrete>(
            this Binding<TConcrete> binding
        )
            where TConcrete : class
        {
            return FromMethod(binding, static c => c.Resolve<TConcrete>())
                .DependsOn(static d => d.ConstructorDependency<TConcrete>());
        }
    }
}