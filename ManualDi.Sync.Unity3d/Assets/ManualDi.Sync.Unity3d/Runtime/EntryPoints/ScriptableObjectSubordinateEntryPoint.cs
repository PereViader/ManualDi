using System;
using UnityEngine;

namespace ManualDi.Sync.Unity3d
{
    public abstract class ScriptableObjectSubordinateEntryPoint<TData> : ScriptableObject, IInstaller, IDisposable
    {
        public bool IsInitialized => Container is not null;
        public IDiContainer? Container { get; private set; }
        public TData? Data { get; private set; }
        
        public void Initiate(TData data)
        {
            if (IsInitialized)
            {
                throw new InvalidOperationException("Context is already initialized");
            }
            
            Data = data;

            var bindings = new DiContainerBindings();
            if (Data is IInstaller dataInstaller)
            {
                bindings.Install(dataInstaller);
            }
            bindings.Install(this);
            Container = bindings.Build();
        }

        public void Dispose()
        {
            if (Container is null)
            {
                return;
            }

            Container.Dispose();
            Container = null;

            Data = default;
        }

        public abstract void Install(DiContainerBindings b);
    }
    
    public abstract class ScriptableObjectSubordinateEntryPoint<TData, TContext> : ScriptableObject, IInstaller, IDisposable
        where TContext : class
    {
        public bool IsInitialized => Container is not null;
        public IDiContainer? Container { get; private set; }
        public TContext? Context { get; private set; }
        public TData? Data { get; private set; }
        
        public TContext Initiate(TData data)
        {
            if (IsInitialized)
            {
                throw new InvalidOperationException("Context is already initialized");
            }
            
            Data = data;

            var bindings = new DiContainerBindings();
            if (Data is IInstaller dataInstaller)
            {
                bindings.Install(dataInstaller);
            }
            bindings.Install(this);
            var container = bindings.Build();
            TContext context;
            try
            {
                context = container.Resolve<TContext>();
            }
            catch (Exception resolveException)
            {
                try
                {
                    container.Dispose();
                }
                catch (Exception disposeException)
                {
                    throw new AggregateException(resolveException, disposeException);
                }
                finally
                {
                    Data = default;
                }
                throw;
            }

            Container = container;
            Context = context;

            return context;
        }

        public void Dispose()
        {
            if (Container is null)
            {
                return;
            }

            Container.Dispose();
            Container = null;

            Data = default;
            Context = default;
        }

        public abstract void Install(DiContainerBindings b);
    }
}