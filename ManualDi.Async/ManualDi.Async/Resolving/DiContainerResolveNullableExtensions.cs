using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    public static class DiContainerResolveNullableExtensions
    {
        /// <summary>
        /// Caches a single completed task returning <c>default(T)</c> so unbound nullable resolutions do not allocate.
        /// </summary>
        private static class CompletedTaskCache<T>
        {
            public static readonly Task<T> Default = Task.FromResult<T>(default!);
        }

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
                return CompletedTaskCache<T?>.Default;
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
                return CompletedTaskCache<T?>.Default;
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
                return CompletedTaskCache<object?>.Default;
            }

            var task = (Task)resolution;
            if (task.Status == TaskStatus.RanToCompletion)
            {
                var result = GetTaskResult(task, taskType);
                return result is null ? CompletedTaskCache<object?>.Default : Task.FromResult<object?>(result);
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