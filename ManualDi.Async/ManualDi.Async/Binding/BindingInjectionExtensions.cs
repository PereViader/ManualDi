using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class BindingInjectionExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TBinding Inject<TBinding>(this TBinding binding, InjectDelegate injectionDelegate)
            where TBinding : Binding
        {
            binding.InjectionDelegate += injectionDelegate;
            return binding;
        }
    }
}
