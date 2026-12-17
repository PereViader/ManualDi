using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    public static class DiContainerInvokeExtensions
    {
        private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;
        private static readonly Type? VoidTaskResultType = GetVoidTaskResultType();

        private static Type? GetVoidTaskResultType()
        {
            var completedTaskType = Task.CompletedTask.GetType();
            if (completedTaskType.IsGenericType && completedTaskType.GetGenericTypeDefinition() == typeof(Task<>))
            {
                return completedTaskType.GetGenericArguments()[0];
            }

            return typeof(Task).Assembly.GetType("System.Threading.Tasks.VoidTaskResult");
        }

        public static object? InvokeDelegateUsingReflection(this IDiContainer diContainer, Delegate @delegate)
        {
            var arguments = ResolveParameters(diContainer, @delegate);
            return InvokeUnwrapped(() => @delegate.DynamicInvoke(arguments));
        }

        public static async Task<object?> InvokeDelegateUsingReflectionAsync(this IDiContainer diContainer, Delegate @delegate)
        {
            var result = InvokeDelegateUsingReflection(diContainer, @delegate);
            if (result is null)
            {
                return null;
            }

            if (result is Task task)
            {
                await task;

                if (@delegate.Method.ReturnType == typeof(Task))
                {
                    return null;
                }

                return GetTaskResult(task);
            }

            if (result is ValueTask valueTask)
            {
                await valueTask;
                return null;
            }

            var resultType = result.GetType();
            if (resultType.IsGenericType && resultType.GetGenericTypeDefinition() == typeof(ValueTask<>))
            {
                return await AwaitGenericValueTaskAsync(result, resultType);
            }

            return result;
        }

        private static async Task<object?> AwaitGenericValueTaskAsync(object result, Type valueTaskType)
        {
            if (GetPropertyValue(result, valueTaskType, nameof(ValueTask<object>.IsCompletedSuccessfully)) is true)
            {
                return GetPropertyValue(result, valueTaskType, nameof(ValueTask<object>.Result));
            }

            var asTaskMethod = valueTaskType.GetMethod(
                nameof(ValueTask<object>.AsTask),
                PublicInstance,
                null,
                Type.EmptyTypes,
                null);
            if (asTaskMethod is null)
            {
                return null;
            }

            var task = (Task)InvokeUnwrapped(() => asTaskMethod.Invoke(result, null))!;
            await task;
            return GetTaskResult(task);
        }

        private static object? GetTaskResult(Task task)
        {
            for (var taskType = task.GetType(); taskType is not null && taskType != typeof(Task); taskType = taskType.BaseType)
            {
                if (taskType.IsGenericType && taskType.GetGenericTypeDefinition() == typeof(Task<>))
                {
                    return taskType.GetGenericArguments()[0] == VoidTaskResultType
                        ? null
                        : GetPropertyValue(task, taskType, nameof(Task<object>.Result));
                }
            }

            return null;
        }

        private static object? GetPropertyValue(object instance, Type type, string propertyName)
        {
            var property = type.GetProperty(propertyName, PublicInstance);
            return property is not null ? InvokeUnwrapped(() => property.GetValue(instance)) : null;
        }

        private static object? InvokeUnwrapped(Func<object?> action)
        {
            try
            {
                return action();
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw;
            }
        }

        private static object?[] ResolveParameters(IDiContainer diContainer, Delegate @delegate)
        {
            var parameters = @delegate.Method.GetParameters();
            int startIndex = @delegate.Method.IsStatic && @delegate.Target is not null ? 1 : 0;
            int argCount = parameters.Length - startIndex;
            if (argCount <= 0)
            {
                return Array.Empty<object?>();
            }

            var resolvedParameters = new object?[argCount];

            for (int i = startIndex; i < parameters.Length; i++)
            {
                var parameter = parameters[i];
                var type = parameter.ParameterType;
                var argIndex = i - startIndex;

                if (type == typeof(IDiContainer))
                {
                    resolvedParameters[argIndex] = diContainer;
                    continue;
                }

                if (type == typeof(CancellationToken))
                {
                    resolvedParameters[argIndex] = diContainer.CancellationToken;
                    continue;
                }

                if (type.IsValueType)
                {
                    if (parameter.HasDefaultValue)
                    {
                        resolvedParameters[argIndex] = GetDefaultValue(parameter, Nullable.GetUnderlyingType(type));
                        continue;
                    }

                    ThrowHelper.ThrowCouldNotResolveParameter(parameter, type, diContainer);
                }

                var lookupType = GetLookupType(parameter, type);
                var resolution = diContainer.ResolveContainer(lookupType);

                if (resolution is not null)
                {
                    resolvedParameters[argIndex] = resolution;
                    continue;
                }

                if (parameter.HasDefaultValue)
                {
                    resolvedParameters[argIndex] = GetDefaultValue(parameter, null);
                    continue;
                }

                if (IsNullableReferenceType(parameter))
                {
                    resolvedParameters[argIndex] = null;
                    continue;
                }

                ThrowHelper.ThrowCouldNotResolveParameter(parameter, lookupType, diContainer);
            }

            return resolvedParameters;
        }

        private static Type GetLookupType(ParameterInfo parameter, Type resolutionType)
        {
            var keyedAttribute = parameter.GetCustomAttribute<KeyedAttribute>(false);
            return keyedAttribute is not null
                ? typeof(Keyed<,>).MakeGenericType(resolutionType, keyedAttribute.KeyType)
                : resolutionType;
        }

        private static object? GetDefaultValue(ParameterInfo parameter, Type? underlyingType)
        {
            var defaultValue = parameter.DefaultValue;
            if (defaultValue is null || defaultValue == DBNull.Value || defaultValue == Missing.Value)
            {
                return parameter.ParameterType.IsValueType && underlyingType is null
                    ? Activator.CreateInstance(parameter.ParameterType)
                    : null;
            }

            var targetType = underlyingType ?? parameter.ParameterType;
            if (targetType.IsEnum && !defaultValue.GetType().IsEnum)
            {
                return Enum.ToObject(targetType, defaultValue);
            }

            return defaultValue;
        }
        private static bool IsNullableReferenceType(ParameterInfo parameter)
        {
            if (TryGetNullableFlags(parameter.GetCustomAttributes(false), out var flags) && flags is not null)
            {
                return flags[0] is 2;
            }

            // 2. Check method context
            if (TryGetNullableContext(parameter.Member.GetCustomAttributes(false), out var methodContext))
            {
                return methodContext is 2;
            }

            // 3. Check declaring type and enclosing declaring types context
            var declaringType = parameter.Member.DeclaringType;
            for (var currentType = declaringType; currentType is not null; currentType = currentType.DeclaringType)
            {
                if (TryGetNullableContext(currentType.GetCustomAttributes(false), out var typeContext))
                {
                    return typeContext is 2;
                }
            }

            // 4. Check module context (only for non-dynamic methods with a declaring type)
            if (declaringType is not null &&
                parameter.Member.Module is { } module &&
                TryGetNullableContext(module.GetCustomAttributes(false), out var moduleContext))
            {
                return moduleContext is 2;
            }

            // Default to non-nullable (1) if no context found, or oblivious
            return false;
        }

        private static bool TryGetNullableFlags(object[] attributes, out byte[]? flags)
        {
            foreach (var attribute in attributes)
            {
                var type = attribute.GetType();
                if (type.FullName is "System.Runtime.CompilerServices.NullableAttribute")
                {
                    var field = type.GetField("NullableFlags");
                    if (field is not null)
                    {
                        flags = field.GetValue(attribute) as byte[];
                        return flags is not null && flags.Length > 0;
                    }
                }
            }
            flags = null;
            return false;
        }

        private static bool TryGetNullableContext(object[] attributes, out byte context)
        {
            foreach (var attribute in attributes)
            {
                var type = attribute.GetType();
                if (type.FullName is "System.Runtime.CompilerServices.NullableContextAttribute")
                {
                    var field = type.GetField("Flag");
                    if (field is not null && field.GetValue(attribute) is byte flag)
                    {
                        context = flag;
                        return true;
                    }
                }
            }
            context = 0;
            return false;
        }
    }
}
