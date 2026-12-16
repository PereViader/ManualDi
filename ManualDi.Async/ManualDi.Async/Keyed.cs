namespace ManualDi.Async
{
    /// <summary>
    /// Type handle marker used strictly for Keyed binding dictionary lookups in IDiContainer.
    /// Never instantiated at runtime.
    /// </summary>
    public sealed class Keyed<TService, TKey>
        where TService : class
        where TKey : struct
    {
        private Keyed() { }
    }
}
