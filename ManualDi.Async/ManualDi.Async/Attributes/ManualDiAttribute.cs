using System;

namespace ManualDi.Async
{
    /// <summary>
    /// Explicitly mark this class to be processed by the source generator.
    /// This attribute is required for the source generator to generate the Default/Inject/Initialize/Dispose binding methods.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class ManualDiAttribute : Attribute
    {
    }
}