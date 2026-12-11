using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    public static class DiContainerResolveNullableExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T? ResolveNullable<T>(this IDiContainer diContainer)
            where T : class
        {
            return (T?)diContainer.ResolveContainer<T>();
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static async Task<T?> ResolveNullableAsync<T>(this IDiContainer diContainer)
            where T : class
        {
            var result = await diContainer.ResolveAsyncElementContainer<T>();
            if (result is null)
            {
                return default;
            }
            return (T)result;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T? ResolveNullableValue<T>(this IDiContainer diContainer)
            where T : struct
        {
            var result = diContainer.ResolveContainer<T>();
            if (result is null)
            {
                return null;
            }

            return (T)result;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static async Task<T?> ResolveNullableValueAsync<T>(this IDiContainer diContainer)
            where T : struct
        {
            var result = await diContainer.ResolveAsyncElementContainer<T>();
            if (result is null)
            {
                return default;
            }
            return (T)result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Task<object?> ResolveAsyncElementContainer<T>(this IDiContainer diContainer)
        {
            var resolution = diContainer.ResolveContainer<Task<T>>();
            if (resolution is null)
            {
                ThrowHelper.ThrowCouldNotResolveAsyncElement(typeof(T), diContainer);
            }
            return (Task<object?>)resolution;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static object? ResolveNullable(this IDiContainer diContainer, Type type)
        {
            return diContainer.ResolveContainer(type);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Task<object?> ResolveNullableAsync(this IDiContainer diContainer, Type type)
        {
            var resolution = diContainer.ResolveContainer(typeof(Task<>).MakeGenericType(type));
            if (resolution is null)
            {
                ThrowHelper.ThrowCouldNotResolveAsyncElement(type, diContainer);
            }
            return (Task<object?>)resolution;
        }
    }
}