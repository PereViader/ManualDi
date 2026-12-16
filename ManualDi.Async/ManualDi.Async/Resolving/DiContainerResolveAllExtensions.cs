using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class DiContainerResolveAllExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static List<T> ResolveAll<T>(this IDiContainer diContainer)
            where T : class
        {
            var resolutions = new List<T>();
            diContainer.ResolveAllContainer(typeof(T), resolutions);
            return resolutions;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static List<object> ResolveAll(this IDiContainer diContainer, Type type)
        {
            var resolutions = new List<object>();
            diContainer.ResolveAllContainer(type, resolutions);
            return resolutions;
        }
    }
}
