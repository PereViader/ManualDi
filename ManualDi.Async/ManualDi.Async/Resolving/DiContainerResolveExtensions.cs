using System;
using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class DiContainerResolveExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T Resolve<T>(this IDiContainer diContainer)
            where T : class
        {
            var resolution = diContainer.ResolveContainer(typeof(T));
            if (resolution is null)
            {
                ThrowHelper.ThrowCouldNotResolveElement(typeof(T), diContainer);
            }
            return (T)resolution;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static object Resolve(this IDiContainer diContainer, Type type)
        {
            var resolution = diContainer.ResolveContainer(type);
            if (resolution is null)
            {
                ThrowHelper.ThrowCouldNotResolveElement(type, diContainer);
            }
            return resolution;
        }
    }
}
