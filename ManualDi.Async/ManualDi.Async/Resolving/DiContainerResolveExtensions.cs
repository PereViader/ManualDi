using System;
using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class DiContainerResolveExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T Resolve<T>(this IDiContainer diContainer)
        {
            var resolution = diContainer.ResolveContainer<T>();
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

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static object? ResolveContainer<T>(this IDiContainer diContainer)
        {
            if (diContainer.GetType() == typeof(DiContainer))
            {
                var container = (DiContainer)diContainer;
                var resolution = container.ResolveContainer(TypeHandleCache<T>.Value);
                if (resolution is null && container.HasParent)
                {
                    return ResolveContainerSlow<T>(container);
                }

                return resolution;
            }

            return ResolveContainerSlow<T>(diContainer);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static object? ResolveContainerSlow<T>(IDiContainer diContainer)
        {
            return diContainer is DiContainer container
                ? container.ResolveCustomParentContainer(typeof(T))
                : diContainer.ResolveContainer(typeof(T));
        }
    }
}
