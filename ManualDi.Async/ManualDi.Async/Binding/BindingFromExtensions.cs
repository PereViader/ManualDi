using System;
using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class BindingFromExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> FromMethod<TConcrete>(
            this Binding<TConcrete> binding,
            FromDelegate fromDelegate
        )
            where TConcrete : class
        {
            binding.FromDelegate = fromDelegate;
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> FromMethodAsync<TConcrete>(
            this Binding<TConcrete> binding,
            FromAsyncDelegate fromAsyncDelegate
        )
            where TConcrete : class
        {
            binding.FromDelegate = fromAsyncDelegate;
            return binding;
        }
        
        public static FromAsyncDelegate? GetFromAsyncDelegateNullable<TConcrete>(
            this Binding<TConcrete> binding
        )
            where TConcrete : class
        {
            return binding.FromDelegate as FromAsyncDelegate;
        }
        
        public static FromDelegate? GetFromDelegateNullable<TConcrete>(
            this Binding<TConcrete> binding
        )
            where TConcrete : class
        {
            return binding.FromDelegate as FromDelegate;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> DependsOn<TConcrete>(
            this Binding<TConcrete> binding,
            Action<IDependencyResolver> action
        )
            where TConcrete : class
        {
            binding.Dependencies += action;
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> FromInstance<TConcrete>(
            this Binding<TConcrete> binding,
            TConcrete instance
        )
            where TConcrete : class
        {
            binding.FromDelegate = instance;
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> FromContainerResolve<TConcrete>(
            this Binding<TConcrete> binding
        )
            where TConcrete : class
        {
            return binding
                .FromMethod(static c => c.Resolve<TConcrete>())
                .DependsOn(static d => d.ConstructorDependency<TConcrete>());
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [Obsolete("Use b.BindSubContainer<TApparent>(...) instead, when using this this method, it will not have access to b.ResolveInstance<TConfig> present on the parent DiContainerBindings")]
        public static Binding<TConcrete> FromSubContainerResolve<TConcrete>(
            this Binding<TConcrete> binding,
            InstallDelegate installDelegate
        )
            where TConcrete : class
        {
            return new DiContainerBindings()
                .Install(installDelegate)
                .BindAsSubContainer(binding, withParent: true);
        }
        
        /// <summary>
        /// Creates a subcontainer and resolves the apparent type from it
        /// The object graph must be self sufficient and not depend on the parent container 
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [Obsolete("Use b.BindSubContainer<TApparent>(...) instead, when using this this method, it will not have access to b.ResolveInstance<TConfig> present on the parent DiContainerBindings")]
        public static Binding<TConcrete> FromIsolatedSubContainerResolve<TConcrete>(
            this Binding<TConcrete> binding,
            InstallDelegate installDelegate
        )
            where TConcrete : class
        {
            return new DiContainerBindings()
                .Install(installDelegate)
                .BindAsSubContainer(binding, withParent: false);
        }
    }
}