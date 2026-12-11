using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    public static class DiContainerWouldResolveExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool WouldResolve<T>(this IDiContainer diContainer)
        {
            return diContainer.WouldResolveContainer<T>();
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool WouldResolveAsync<T>(this IDiContainer diContainer)
        {
            return diContainer.WouldResolveContainer<Task<T>>();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool WouldResolve(this IDiContainer diContainer, Type type)
        {
            return diContainer.WouldResolveContainer(type);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool WouldResolveAsync(this IDiContainer diContainer, Type type)
        {
            return diContainer.WouldResolveContainer(typeof(Task<>).MakeGenericType(type));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool WouldResolveContainer<T>(this IDiContainer diContainer)
        {
            if (diContainer.GetType() == typeof(DiContainer))
            {
                var container = (DiContainer)diContainer;
                if (container.WouldResolveContainer(TypeHandleCache<T>.Value))
                {
                    return true;
                }

                return container.HasParent && WouldResolveContainerSlow<T>(container);
            }

            return WouldResolveContainerSlow<T>(diContainer);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool WouldResolveContainerSlow<T>(IDiContainer diContainer)
        {
            return diContainer is DiContainer container
                ? container.WouldResolveCustomParentContainer(typeof(T))
                : diContainer.WouldResolveContainer(typeof(T));
        }
    }
}