using System.Runtime.CompilerServices;

namespace ManualDi.Sync
{
    public static class BindingFromExtensions
    {
        public static Binding<TConcrete> FromContainerResolve<TConcrete>(
            this Binding<TConcrete> binding
            )
            where TConcrete : class
        {
            FromDelegate fromDelegate = static c => c.Resolve<TConcrete>();
            binding.FromDelegate = fromDelegate;
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> FromInstance<TConcrete>(
            this Binding<TConcrete> binding,
            TConcrete instance
            )
            where TConcrete : class
        {
            binding.FromDelegate = instance;
            return binding;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> FromMethod<TConcrete>(
            this Binding<TConcrete> binding,
            FromDelegate fromDelegate
            )
            where TConcrete : class
        {
            binding.FromDelegate = fromDelegate;
            return binding;
        }
    }
}
