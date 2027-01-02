using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    public static class DiContainerBindingExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> Bind<TConcrete>(this DiContainerBindings diContainerBindings)
            where TConcrete : class
        {
            Binding<TConcrete> binding = new();
            diContainerBindings.AddBinding(binding, typeof(TConcrete));
            return binding;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> Bind<TApparent, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent : class
            where TConcrete : class, TApparent
        {
            Binding<TConcrete> binding = new();
            diContainerBindings.AddBinding(binding, typeof(TApparent));
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> Bind<TApparent1, TApparent2, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TConcrete : class, TApparent1, TApparent2
        {
            var binding = Bind<TApparent1, TConcrete>(diContainerBindings);
            diContainerBindings.AddBinding(binding, typeof(TApparent2));
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> Bind<TApparent1, TApparent2, TApparent3, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3
        {
            var binding = Bind<TApparent1, TConcrete>(diContainerBindings);
            diContainerBindings.AddBinding(binding, typeof(TApparent2));
            diContainerBindings.AddBinding(binding, typeof(TApparent3));
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> Bind<TApparent1, TApparent2, TApparent3, TApparent4, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TApparent4 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3, TApparent4
        {
            var binding = Bind<TApparent1, TConcrete>(diContainerBindings);
            diContainerBindings.AddBinding(binding, typeof(TApparent2));
            diContainerBindings.AddBinding(binding, typeof(TApparent3));
            diContainerBindings.AddBinding(binding, typeof(TApparent4));
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> BindAll<TApparent, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent : class
            where TConcrete : class, TApparent
        {
            var binding = Bind<TConcrete>(diContainerBindings);
            diContainerBindings.AddBinding(binding, typeof(TApparent));
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> BindAll<TApparent1, TApparent2, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TConcrete : class, TApparent1, TApparent2
        {
            var binding = Bind<TConcrete>(diContainerBindings);
            diContainerBindings.AddBinding(binding, typeof(TApparent1));
            diContainerBindings.AddBinding(binding, typeof(TApparent2));
            return binding;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> BindAll<TApparent1, TApparent2, TApparent3, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3
        {
            var binding = Bind<TConcrete>(diContainerBindings);
            diContainerBindings.AddBinding(binding, typeof(TApparent1));
            diContainerBindings.AddBinding(binding, typeof(TApparent2));
            diContainerBindings.AddBinding(binding, typeof(TApparent3));
            return binding;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> BindAll<TApparent1, TApparent2, TApparent3, TApparent4, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TApparent4 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3, TApparent4
        {
            var binding = Bind<TConcrete>(diContainerBindings);
            diContainerBindings.AddBinding(binding, typeof(TApparent1));
            diContainerBindings.AddBinding(binding, typeof(TApparent2));
            diContainerBindings.AddBinding(binding, typeof(TApparent3));
            diContainerBindings.AddBinding(binding, typeof(TApparent4));
            return binding;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> BindKeyed<TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TConcrete : class
            where TKey : struct
        {
            Binding<TConcrete> binding = new();
            diContainerBindings.AddBinding(binding, typeof(Keyed<TConcrete, TKey>));
            return binding;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> BindKeyed<TApparent, TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TApparent : class
            where TConcrete : class, TApparent
            where TKey : struct
        {
            Binding<TConcrete> binding = new();
            diContainerBindings.AddBinding(binding, typeof(Keyed<TApparent, TKey>));
            return binding;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> BindKeyed<TApparent1, TApparent2, TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TConcrete : class, TApparent1, TApparent2
            where TKey : struct
        {
            var binding = diContainerBindings.BindKeyed<TApparent1, TConcrete, TKey>();
            diContainerBindings.AddBinding(binding, typeof(Keyed<TApparent2, TKey>));
            return binding;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> BindKeyed<TApparent1, TApparent2, TApparent3, TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3
            where TKey : struct
        {
            var binding = diContainerBindings.BindKeyed<TApparent1, TConcrete, TKey>();
            diContainerBindings.AddBinding(binding, typeof(Keyed<TApparent2, TKey>));
            diContainerBindings.AddBinding(binding, typeof(Keyed<TApparent3, TKey>));
            return binding;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Binding<TConcrete> BindKeyed<TApparent1, TApparent2, TApparent3, TApparent4, TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TApparent4 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3, TApparent4
            where TKey : struct
        {
            var binding = diContainerBindings.BindKeyed<TApparent1, TConcrete, TKey>();
            diContainerBindings.AddBinding(binding, typeof(Keyed<TApparent2, TKey>));
            diContainerBindings.AddBinding(binding, typeof(Keyed<TApparent3, TKey>));
            diContainerBindings.AddBinding(binding, typeof(Keyed<TApparent4, TKey>));
            return binding;
        }

        public static DiContainerBindings QueueStartup<T>(this DiContainerBindings diContainerBindings, Action<T> startup)
            where T : class
        {
            diContainerBindings.QueueStartup(c =>
            {
                var resolved = c.Resolve<T>();
                startup.Invoke(resolved);
            });
            return diContainerBindings;
        }
        
        public static DiContainerBindings QueueStartupAsync<T>(this DiContainerBindings diContainerBindings, Func<T, CancellationToken, Task> startup)
            where T : class
        {
            diContainerBindings.QueueStartupAsync((c, ct) =>
            {
                var resolved = c.Resolve<T>();
                return startup.Invoke(resolved, ct);
            });
            return diContainerBindings;
        }

        /// <summary>
        /// Resolve instance can be used during the binding process to resolve instances during installation.
        /// It enables data-driven creation of the object graph.
        /// It can resolve instances from a parent container after WithParentContainer has been called.
        /// It can resolve instances when FromInstance is used for a binding on the current container.
        /// </summary>
        /// <code>
        /// <![CDATA[
        /// var config = bindings.ResolveInstance<SomeFeatureConfig>();
        /// if(config.IsEnabled)
        /// {
        ///    bindings.Bind<ISomeFeature, EnabledSomeFeature>().Default().FromConstructor();
        /// }
        /// else
        /// {
        ///    bindings.Bind<ISomeFeature, DisabledSomeFeature>().Default().FromConstructor();
        /// }
        /// ]]>
        /// </code>
        public static TConfig ResolveInstance<TConfig>(this DiContainerBindings bindings)
            where TConfig : class
        {
            if (!bindings.TryResolveInstance<TConfig>(out var config))
            {
                ThrowHelper.ThrowCouldNotResolveInstance(typeof(TConfig), null);
            }
            
            return config;
        }
        
        /// <inheritdoc cref="ResolveInstance{TConfig}(DiContainerBindings)"/>
        public static bool TryResolveInstance<TConfig>(this DiContainerBindings bindings, [NotNullWhen(true)] out TConfig? config)
            where TConfig : class
        {
            return bindings.TryResolveInstanceByType(typeof(TConfig), out config);
        }
        
        /// <inheritdoc cref="ResolveInstance{TConfig}(DiContainerBindings)"/>
        public static TConfig? ResolveInstanceNullable<TConfig>(this DiContainerBindings bindings)
            where TConfig : class
        {
            return bindings.TryResolveInstanceByType<TConfig>(typeof(TConfig), out var config) ? config : null;
        }

        /// <inheritdoc cref="ResolveInstance{TConfig}(DiContainerBindings)"/>
        public static TConfig ResolveInstanceKeyed<TConfig, TKey>(this DiContainerBindings bindings)
            where TConfig : class
            where TKey : struct
        {
            if (!bindings.TryResolveInstanceKeyed<TConfig, TKey>(out var config))
            {
                ThrowHelper.ThrowCouldNotResolveInstance(typeof(Keyed<TConfig, TKey>), null);
            }

            return config;
        }

        /// <inheritdoc cref="ResolveInstance{TConfig}(DiContainerBindings)"/>
        public static bool TryResolveInstanceKeyed<TConfig, TKey>(this DiContainerBindings bindings, [NotNullWhen(true)] out TConfig? config)
            where TConfig : class
            where TKey : struct
        {
            return bindings.TryResolveInstanceByType(typeof(Keyed<TConfig, TKey>), out config);
        }

        /// <inheritdoc cref="ResolveInstance{TConfig}(DiContainerBindings)"/>
        public static TConfig? ResolveInstanceKeyedNullable<TConfig, TKey>(this DiContainerBindings bindings)
            where TConfig : class
            where TKey : struct
        {
            return bindings.TryResolveInstanceByType<TConfig>(typeof(Keyed<TConfig, TKey>), out var config) ? config : null;
        }

        private static bool TryResolveInstanceByType<TConfig>(
            this DiContainerBindings bindings,
            Type lookupType,
            [NotNullWhen(true)] out TConfig? config)
            where TConfig : class
        {
            var binding = bindings.GetBinding(lookupType);
            if (binding is { FromKind: FromKind.Instance } && binding.GetNonSyncFrom() is TConfig instance)
            {
                config = instance;
                return true;
            }

            if (bindings.parentDiContainerBindings is not null && bindings.parentDiContainerBindings.TryResolveInstanceByType(lookupType, out config))
            {
                return true;
            }

            if (bindings.parentDiContainer is not null && bindings.parentDiContainer.ResolveContainer(lookupType) is TConfig parentInstance)
            {
                config = parentInstance;
                return true;
            }

            config = default;
            return false;
        }
        
        public static Binding<TApparent> BindSubContainer<TApparent>(this DiContainerBindings bindings, InstallDelegate installDelegate)
            where TApparent : class
        {
            var binding = bindings.Bind<TApparent>();
            return new DiContainerBindings()
                .WithParentBindings(bindings)
                .Install(installDelegate)
                .BindAsSubContainer(binding, withParent: true);
        }
        
        public static Binding<TApparent> BindIsolatedSubContainer<TApparent>(this DiContainerBindings bindings, InstallDelegate installDelegate)
            where TApparent : class
        {
            var binding = bindings.Bind<TApparent>();
            return new DiContainerBindings()
                .Install(installDelegate)
                .BindAsSubContainer(binding, withParent: false);
        }

        public static Binding<TApparent> BindSubContainerKeyed<TApparent, TKey>(this DiContainerBindings bindings, InstallDelegate installDelegate)
            where TApparent : class
            where TKey : struct
        {
            var binding = bindings.BindKeyed<TApparent, TKey>();
            return new DiContainerBindings()
                .WithParentBindings(bindings)
                .Install(installDelegate)
                .BindAsSubContainer(binding, withParent: true);
        }

        public static Binding<TApparent> BindIsolatedSubContainerKeyed<TApparent, TKey>(this DiContainerBindings bindings, InstallDelegate installDelegate)
            where TApparent : class
            where TKey : struct
        {
            var binding = bindings.BindKeyed<TApparent, TKey>();
            return new DiContainerBindings()
                .Install(installDelegate)
                .BindAsSubContainer(binding, withParent: false);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DiContainerBindings Unbind<TApparent>(this DiContainerBindings diContainerBindings)
            where TApparent : class
        {
            diContainerBindings.RemoveBinding(typeof(TApparent));
            return diContainerBindings;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DiContainerBindings UnbindKeyed<TApparent, TKey>(this DiContainerBindings diContainerBindings)
            where TApparent : class
            where TKey : struct
        {
            diContainerBindings.RemoveBinding(typeof(Keyed<TApparent, TKey>));
            return diContainerBindings;
        }

        public static Binding<TConcrete> RebindKeyed<TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TConcrete : class
            where TKey : struct
        {
            return diContainerBindings
                .UnbindKeyed<TConcrete, TKey>()
                .BindKeyed<TConcrete, TKey>();
        }

        public static Binding<TConcrete> RebindKeyed<TApparent, TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TApparent : class
            where TConcrete : class, TApparent
            where TKey : struct
        {
            return diContainerBindings
                .UnbindKeyed<TApparent, TKey>()
                .BindKeyed<TApparent, TConcrete, TKey>();
        }

        public static Binding<TConcrete> RebindKeyed<TApparent1, TApparent2, TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TConcrete : class, TApparent1, TApparent2
            where TKey : struct
        {
            return diContainerBindings
                .UnbindKeyed<TApparent1, TKey>()
                .UnbindKeyed<TApparent2, TKey>()
                .BindKeyed<TApparent1, TApparent2, TConcrete, TKey>();
        }

        public static Binding<TConcrete> RebindKeyed<TApparent1, TApparent2, TApparent3, TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3
            where TKey : struct
        {
            return diContainerBindings
                .UnbindKeyed<TApparent1, TKey>()
                .UnbindKeyed<TApparent2, TKey>()
                .UnbindKeyed<TApparent3, TKey>()
                .BindKeyed<TApparent1, TApparent2, TApparent3, TConcrete, TKey>();
        }

        public static Binding<TConcrete> RebindKeyed<TApparent1, TApparent2, TApparent3, TApparent4, TConcrete, TKey>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TApparent4 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3, TApparent4
            where TKey : struct
        {
            return diContainerBindings
                .UnbindKeyed<TApparent1, TKey>()
                .UnbindKeyed<TApparent2, TKey>()
                .UnbindKeyed<TApparent3, TKey>()
                .UnbindKeyed<TApparent4, TKey>()
                .BindKeyed<TApparent1, TApparent2, TApparent3, TApparent4, TConcrete, TKey>();
        }
        
        
        public static Binding<TConcrete> Rebind<TConcrete>(this DiContainerBindings diContainerBindings)
            where TConcrete : class
        {
            return diContainerBindings
                .Unbind<TConcrete>()
                .Bind<TConcrete>();
        }
        
        public static Binding<TConcrete> Rebind<TApparent, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent : class
            where TConcrete : class, TApparent
        {
            return diContainerBindings
                .Unbind<TApparent>()
                .Bind<TApparent, TConcrete>();
        }
        
        public static Binding<TConcrete> Rebind<TApparent1, TApparent2, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TConcrete : class, TApparent1, TApparent2
        {
            return diContainerBindings
                .Unbind<TApparent1>()
                .Unbind<TApparent2>()
                .Bind<TApparent1, TApparent2, TConcrete>();
        }
        
        public static Binding<TConcrete> Rebind<TApparent1, TApparent2, TApparent3, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3
        {
            return diContainerBindings
                .Unbind<TApparent1>()
                .Unbind<TApparent2>()
                .Unbind<TApparent3>()
                .Bind<TApparent1, TApparent2, TApparent3, TConcrete>();
        }
        
        public static Binding<TConcrete> Rebind<TApparent1, TApparent2, TApparent3, TApparent4, TConcrete>(this DiContainerBindings diContainerBindings)
            where TApparent1 : class
            where TApparent2 : class
            where TApparent3 : class
            where TApparent4 : class
            where TConcrete : class, TApparent1, TApparent2, TApparent3, TApparent4
        {
            return diContainerBindings
                .Unbind<TApparent1>()
                .Unbind<TApparent2>()
                .Unbind<TApparent3>()
                .Unbind<TApparent4>()
                .Bind<TApparent1, TApparent2, TApparent3, TApparent4, TConcrete>();
        }
    }
}
