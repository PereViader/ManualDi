using System.ComponentModel;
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
            return FromMethod(binding, static c => c.Resolve<TConcrete>());
        }

        [EditorBrowsable(EditorBrowsableState.Never)]
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> FromMethod<TConcrete>(
            Binding<TConcrete> binding,
            FromDelegate<TConcrete> fromDelegate
            )
            where TConcrete : class
        {
            binding.FromDelegate = fromDelegate;
            binding.Instance = null;
            return binding;
        }
    }
}
