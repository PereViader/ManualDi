using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    internal class DependencyExtractor : IDependencyResolver
    {
        private readonly Dictionary<IntPtr, BindingNode> bindingsByType;
        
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
            var anyVisited = false;
            try
            {
                foreach (var node in bindingsByType.Values)
                {
                    InvokeDependencies(node.Binding, ref anyVisited);

                    BindingChainNode? current = node.Next;
                    while (current is not null)
                    {
                        InvokeDependencies(current.Binding, ref anyVisited);
                        current = current.Next;
                    }
                }
            }
            finally
            {
                if (anyVisited)
                {
                    foreach (var node in bindingsByType.Values)
                    {
                        node.Binding.DependenciesVisited = false;

                        BindingChainNode? current = node.Next;
                        while (current is not null)
                        {
                            current.Binding.DependenciesVisited = false;
                            current = current.Next;
                        }
                    }
                }

                parentResolver = null;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void InvokeDependencies(Binding binding, ref bool anyVisited)
        {
            var dependencies = binding.GetDependencies();
            if (dependencies is null || binding.DependenciesVisited)
            {
                return;
            }

            binding.DependenciesVisited = true;
            anyVisited = true;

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