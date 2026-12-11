using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    public static class DiContainerInvokeExtensions
    {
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
            try
            {
                return @delegate.DynamicInvoke(arguments);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw;
            }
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
            var isCompletedSuccessfullyProperty = valueTaskType.GetProperty(
                nameof(ValueTask<object>.IsCompletedSuccessfully),
                BindingFlags.Public | BindingFlags.Instance);

            if (isCompletedSuccessfullyProperty is not null &&
                GetPropertyValue(isCompletedSuccessfullyProperty, result) is true)
            {
                if (valueTaskType.GetGenericArguments()[0] == VoidTaskResultType)
                {
                    return null;
                }

                var resultProperty = valueTaskType.GetProperty(
                    nameof(ValueTask<object>.Result),
                    BindingFlags.Public | BindingFlags.Instance);
                return resultProperty is not null ? GetPropertyValue(resultProperty, result) : null;
            }

            var asTaskMethod = valueTaskType.GetMethod(
                nameof(ValueTask<object>.AsTask),
                BindingFlags.Public | BindingFlags.Instance);

            if (asTaskMethod is null)
            {
                return null;
            }

            var task = (Task)InvokeMethod(asTaskMethod, result)!;
            await task;
            return GetTaskResult(task);
        }

        private static object? GetTaskResult(Task task)
        {
            var taskType = task.GetType();
            while (taskType is not null && taskType != typeof(Task))
            {
                if (taskType.IsGenericType && taskType.GetGenericTypeDefinition() == typeof(Task<>))
                {
                    if (taskType.GetGenericArguments()[0] == VoidTaskResultType)
                    {
                        return null;
                    }

                    var resultProperty = taskType.GetProperty(
                        nameof(Task<object>.Result),
                        BindingFlags.Public | BindingFlags.Instance);
                    return resultProperty is not null ? GetPropertyValue(resultProperty, task) : null;
                }

                taskType = taskType.BaseType;
            }

            return null;
        }

        private static object? GetPropertyValue(PropertyInfo property, object instance)
        {
            try
            {
                return property.GetValue(instance);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw;
            }
        }

        private static object? InvokeMethod(MethodInfo method, object instance)
        {
            try
            {
                return method.Invoke(instance, null);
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
            if (parameters.Length == 0)
            {
                return Array.Empty<object?>();
            }

            int startIndex = (@delegate.Method.IsStatic && @delegate.Target is not null) ? 1 : 0;
            int argCount = parameters.Length - startIndex;
            if (argCount == 0)
            {
                return Array.Empty<object?>();
            }

            var resolvedParameters = new object?[argCount];

            for (int i = startIndex; i < parameters.Length; i++)
            {
                var parameter = parameters[i];
                var type = parameter.ParameterType;
                var underlyingType = Nullable.GetUnderlyingType(type);
                var resolutionType = underlyingType ?? type;
                var argIndex = i - startIndex;

                if (resolutionType == typeof(IDiContainer))
                {
                    resolvedParameters[argIndex] = diContainer;
                    continue;
                }

                if (resolutionType == typeof(CancellationToken))
                {
                    resolvedParameters[argIndex] = diContainer.CancellationToken;
                    continue;
                }

                var lookupType = GetLookupType(parameter, resolutionType);
                var resolution = diContainer.ResolveContainer(lookupType);

                if (resolution is not null)
                {
                    resolvedParameters[argIndex] = resolution;
                    continue;
                }

                if (parameter.HasDefaultValue)
                {
                    resolvedParameters[argIndex] = GetDefaultValue(parameter, underlyingType);
                    continue;
                }

                if (IsNullable(parameter))
                {
                    resolvedParameters[argIndex] = null;
                    continue;
                }

                ThrowHelper.ThrowCouldNotResolveParameter(parameter, diContainer);
            }

            return resolvedParameters;
        }

        private static Type GetLookupType(ParameterInfo parameter, Type resolutionType)
        {
            if (!parameter.IsDefined(typeof(KeyedAttribute), false))
            {
                return resolutionType;
            }

            var keyedAttribute = parameter.GetCustomAttribute<KeyedAttribute>(false);
            if (keyedAttribute is not null)
            {
                return typeof(Keyed<,>).MakeGenericType(resolutionType, keyedAttribute.KeyType);
            }

            return resolutionType;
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

        private static bool IsNullable(ParameterInfo parameter)
        {
            if (Nullable.GetUnderlyingType(parameter.ParameterType) is not null)
            {
                return true;
            }

            if (parameter.ParameterType.IsValueType)
            {
                return false;
            }

            // Reference type
            return IsNullableReferenceType(parameter);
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
