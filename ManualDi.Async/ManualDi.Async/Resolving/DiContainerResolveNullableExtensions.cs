using System;
using System.Reflection;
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
            var result = diContainer.ResolveContainer(typeof(T));
            if (result is null)
            {
                return null;
            }

            return (T)result;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Task<T?> ResolveNullableAsync<T>(this IDiContainer diContainer)
            where T : class
        {
            var resolution = diContainer.ResolveContainer(typeof(Task<T>));
            if (resolution is null)
            {
                return Task.FromResult<T?>(null);
            }

            return (Task<T?>)resolution;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static T? ResolveNullableValue<T>(this IDiContainer diContainer)
            where T : struct
        {
            var result = diContainer.ResolveContainer(typeof(T));
            if (result is null)
            {
                return null;
            }

            return (T)result;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Task<T?> ResolveNullableValueAsync<T>(this IDiContainer diContainer)
            where T : struct
        {
            var resolution = diContainer.ResolveContainer(typeof(Task<T>));
            if (resolution is null)
            {
                return Task.FromResult<T?>(null);
            }

            var task = (Task<T>)resolution;
            if (task.Status == TaskStatus.RanToCompletion)
            {
                return Task.FromResult<T?>(task.Result);
            }

            return AwaitValueTask(task);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static object? ResolveNullable(this IDiContainer diContainer, Type type)
        {
            return diContainer.ResolveContainer(type);
        }
        
        public static Task<object?> ResolveNullableAsync(this IDiContainer diContainer, Type type)
        {
            if (type == typeof(object))
            {
                return diContainer.ResolveNullableAsync<object>();
            }

            var taskType = typeof(Task<>).MakeGenericType(type);
            var resolution = diContainer.ResolveContainer(taskType);
            if (resolution is null)
            {
                return Task.FromResult<object?>(null);
            }

            var task = (Task)resolution;
            if (task.Status == TaskStatus.RanToCompletion)
            {
                return Task.FromResult<object?>(GetTaskResult(task, taskType));
            }

            return AwaitUntypedTask(task, taskType);
        }

        private static async Task<T?> AwaitValueTask<T>(Task<T> task)
            where T : struct
        {
            return await task;
        }

        private static async Task<object?> AwaitUntypedTask(Task task, Type taskType)
        {
            await task;
            return GetTaskResult(task, taskType);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static object? GetTaskResult(Task task, Type taskType)
        {
            return taskType.GetProperty("Result", BindingFlags.Public | BindingFlags.Instance)!.GetValue(task);
        }
    }
}