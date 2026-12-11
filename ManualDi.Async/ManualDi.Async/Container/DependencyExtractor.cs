using System;
using System.Collections.Generic;

namespace ManualDi.Async
{
    internal class DependencyExtractor : IDependencyResolver
    {
        private readonly Dictionary<IntPtr, BindingNode> bindingsByType;
        
        private Binding? injectedBinding;
        private IDependencyResolver? parentResolver;

        public DependencyExtractor(Dictionary<IntPtr, BindingNode> bindingsByType)
        {
            this.bindingsByType = bindingsByType;
        }

        public void ConstructorDependency<T>()
        {
#if UNITY_5_3_OR_NEWER
            var typeHandle = TypeHandleCache<T>.Value;
#else
            var typeHandle = typeof(T).TypeHandle.Value;
#endif
            if (bindingsByType.ContainsKey(typeHandle))
            {
                return;
            }
            parentResolver!.ConstructorDependency<T>();
        }

        public void NullableConstructorDependency<T>()
        {
#if UNITY_5_3_OR_NEWER
            var typeHandle = TypeHandleCache<T>.Value;
#else
            var typeHandle = typeof(T).TypeHandle.Value;
#endif
            if (bindingsByType.ContainsKey(typeHandle))
            {
                return;
            }
            parentResolver!.NullableConstructorDependency<T>();
        }

        public void AllConstructorDependency<T>()
        {
            parentResolver!.AllConstructorDependency<T>();
        }

        public void InjectionDependency<T>()
        {
#if UNITY_5_3_OR_NEWER
            var typeHandle = TypeHandleCache<T>.Value;
#else
            var typeHandle = typeof(T).TypeHandle.Value;
#endif
            if (bindingsByType.ContainsKey(typeHandle))
            {
                return; 
            }
            parentResolver!.InjectionDependency<T>();
        }

        public void NullableInjectionDependency<T>()
        {
#if UNITY_5_3_OR_NEWER
            var typeHandle = TypeHandleCache<T>.Value;
#else
            var typeHandle = typeof(T).TypeHandle.Value;
#endif
            if (bindingsByType.ContainsKey(typeHandle))
            {
                return;
            }
            parentResolver!.NullableInjectionDependency<T>();
        }

        public void ResolveDependencies(IDependencyResolver resolver)
        {
            parentResolver = resolver;
            
            foreach (var node in bindingsByType.Values)
            {
                injectedBinding = node.Binding;
                injectedBinding.Dependencies?.Invoke(this);

                var current = node.Next;
                while (current is not null)
                {
                    injectedBinding = current.Binding;
                    injectedBinding.Dependencies?.Invoke(this);
                    current = current.Next;
                }
            }
        }
    }
}