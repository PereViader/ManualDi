
namespace ManualDi.Async.Unity3d.Samples.Ticking
{
    public static class DiContainerTickableExtensions
    {
        public static Binding<TConcrete> LinkTickable<TConcrete>(
            this Binding<TConcrete> binding
        )
            where TConcrete : class, ITickable
        {
            return binding.Inject((o, c) =>
            {
                var tickableService = c.Resolve<ITickableService>();
                tickableService.Add(o, TickType.Update);

                c.QueueDispose(() =>
                {
                    tickableService.Remove(o, TickType.Update);
                });
            });
        }
        
        public static Binding<TConcrete> LinkTickable<TConcrete>(
            this Binding<TConcrete> binding,
            TickType tickType
        )
            where TConcrete : class, ITickable
        {
            return binding.Inject((o, c) =>
            {
                var tickableService = c.Resolve<ITickableService>();
                tickableService.Add(o, tickType);

                c.QueueDispose(() =>
                {
                    tickableService.Remove(o, tickType);
                });
            });
        }
    }
}