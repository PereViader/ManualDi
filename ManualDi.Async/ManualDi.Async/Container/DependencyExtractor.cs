using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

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
            where T : class
        {
            if (GetBinding(typeof(T)) is not null)
            {
                return;
            }
            parentResolver!.ConstructorDependency<T>();
        }

        public void NullableConstructorDependency<T>()
            where T : class
        {
            if (GetBinding(typeof(T)) is not null)
            {
                return;
            }
            parentResolver!.NullableConstructorDependency<T>();
        }

        public void AllConstructorDependency<T>()
            where T : class
        {
            parentResolver!.AllConstructorDependency<T>();
        }

        public void InjectionDependency<T>()
            where T : class
        {
            if (GetBinding(typeof(T)) is not null)
            {
                return; 
            }
            parentResolver!.InjectionDependency<T>();
        }

        public void NullableInjectionDependency<T>()
            where T : class
        {
            if (GetBinding(typeof(T)) is not null)
            {
                return;
            }
            parentResolver!.NullableInjectionDependency<T>();
        }

        public void ResolveDependencies(IDependencyResolver resolver)
        {
            parentResolver = resolver;
            HashSet<Binding>? visited = null;
            try
            {
                foreach (var node in bindingsByType.Values)
                {
                    InvokeDependencies(node.Binding, ref visited);

                    BindingChainNode? current = node.Next;
                    while (current is not null)
                    {
                        InvokeDependencies(current.Binding, ref visited);
                        current = current.Next;
                    }
                }
            }
            finally
            {
                parentResolver = null;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void InvokeDependencies(Binding binding, ref HashSet<Binding>? visited)
        {
            var dependencies = binding.Dependencies;
            if (dependencies is null)
            {
                return;
            }

            visited ??= new HashSet<Binding>();
            if (!visited.Add(binding))
            {
                return;
            }

            injectedBinding = binding;
            dependencies.Invoke(this);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Binding? GetBinding(Type type)
        {
            if (!bindingsByType.TryGetValue(type.TypeHandle.Value, out var node))
            {
                return null;
            }

            return node.Binding;
        }
    }
}