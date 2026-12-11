using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class DiContainerResolveAllExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static List<T> ResolveAll<T>(this IDiContainer diContainer)
        {
            var resolutions = new List<T>();
            if (diContainer.GetType() == typeof(DiContainer))
            {
                var container = (DiContainer)diContainer;
                container.ResolveAllContainer(TypeHandleCache<T>.Value, resolutions);
                if (container.HasParent)
                {
                    ResolveAllContainerSlow<T>(container, resolutions);
                }
            }
            else
            {
                ResolveAllContainerSlow<T>(diContainer, resolutions);
            }
            return resolutions;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ResolveAllContainerSlow<T>(IDiContainer diContainer, List<T> resolutions)
        {
            if (diContainer is DiContainer container)
            {
                container.ResolveAllCustomParentContainer(typeof(T), resolutions);
            }
            else
            {
                diContainer.ResolveAllContainer(typeof(T), resolutions);
            }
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
