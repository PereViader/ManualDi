using System;
using System.Runtime.CompilerServices;

namespace ManualDi.Sync
{
    public static class BindingFromExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> FromContainerResolve<TConcrete>(
            this Binding<TConcrete> binding
            )
            where TConcrete : class
        {
            FromDelegate fromDelegate = static c => c.Resolve<TConcrete>();
            binding.FromDelegate = fromDelegate;
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [Obsolete("Use b.BindSubContainer<TApparent>(...) instead, when using this this method, it will not have access to b.ResolveInstance<TConfig> present on the parent DiContainerBindings")]
        public static Binding<TConcrete> FromSubContainerResolve<TConcrete>(
            this Binding<TConcrete> binding,
            InstallDelegate installDelegate
        )
            where TConcrete : class
        {
            FromDelegate fromDelegate = c =>
            {
                var bindings = new DiContainerBindings()
                    .Install(installDelegate);
                
                IDiContainer subContainer = bindings.Build();
                binding.Dispose((_, _) => subContainer.Dispose());
                return subContainer.Resolve<TConcrete>();
            };
            
            IDiContainer? subContainer = null;
            binding.FromDelegate = fromDelegate;
            binding.Dispose((_, _) => subContainer?.Dispose());
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [Obsolete("Use b.BindSubContainer<TApparent>(...) instead, when using this this method, it will not have access to b.ResolveInstance<TConfig> present on the parent DiContainerBindings")]
        public static Binding<TConcrete> FromIsolatedSubContainerResolve<TConcrete>(
            this Binding<TConcrete> binding,
            InstallDelegate installDelegate
        )
            where TConcrete : class
        {
            IDiContainer? subContainer = null;
            FromDelegate fromDelegate = c =>
            {
                var bindings = new DiContainerBindings()
                    .Install(installDelegate);
                
                subContainer = bindings.Build();
                return subContainer.Resolve<TConcrete>();
            };
            binding.FromDelegate = fromDelegate;
            binding.Dispose((_, _) => subContainer?.Dispose());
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
        public static Binding<TConcrete> FromMethod<TConcrete>(
            this Binding<TConcrete> binding,
            FromDelegate fromDelegate
            )
            where TConcrete : class
        {
            binding.FromDelegate = fromDelegate;
            return binding;
        }
    }
}
