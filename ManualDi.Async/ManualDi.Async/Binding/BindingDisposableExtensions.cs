using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class BindingDisposableExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TBinding SkipDisposable<TBinding>(this TBinding binding)
            where TBinding : Binding
        {
            binding.TryToDispose = false;
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void AddDisposeDelegate(Binding binding, InjectDelegate disposeDelegate)
        {
            if (binding.FromDelegate is FromWithDispose fromWithDispose)
            {
                fromWithDispose.DisposeDelegate += disposeDelegate;
            }
            else
            {
                binding.FromDelegate = new FromWithDispose
                {
                    From = binding.FromDelegate,
                    DisposeDelegate = disposeDelegate
                };
            }
        }
        
        public static TBinding Dispose<TBinding>(this TBinding binding, DisposeDelegate disposeDelegate) 
            where TBinding : Binding
        {
            AddDisposeDelegate(binding, (o, c) =>
            {
                c.QueueDispose(() => disposeDelegate.Invoke(o));
            });
            return binding;
        }
        
        public static TBinding DisposeAsync<TBinding>(this TBinding binding, DisposeAsyncDelegate disposeAsyncDelegate)
            where TBinding : Binding
        {
            AddDisposeDelegate(binding, (o, c) =>
            {
                c.QueueAsyncDispose(() => disposeAsyncDelegate.Invoke(o));
            });
            return binding;
        }
    }
}
