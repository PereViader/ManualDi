using System;
using UnityEngine;

namespace ManualDi.Sync.Unity3d
{
    public abstract class MonoBehaviourSubordinateEntryPoint<TData> : MonoBehaviour, IInstaller, IDisposable
    {
        public bool IsInitialized => Container is not null;
        public IDiContainer? Container { get; private set; }
        public TData? Data { get; private set; }

        private bool _isDisposing;

        public void Initiate(TData data)
        {
            if (IsInitialized)
            {
                throw new InvalidOperationException("Context is already initialized");
            }

            Data = data;

            try
            {
                var bindings = new DiContainerBindings();
                if (Data is IInstaller dataInstaller)
                {
                    bindings.Install(dataInstaller);
                }
                bindings.Install(this);

                var container = bindings.Build();
                try
                {
                    OnInitiated(container);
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
                    throw;
                }

                Container = container;
            }
            catch
            {
                Data = default;
                throw;
            }
        }

        public virtual void OnDestroy()
        {
            Dispose();
        }

        public void Dispose()
        {
            if (_isDisposing || Container is null)
            {
                return;
            }

            _isDisposing = true;
            try
            {
                Container.Dispose();
            }
            finally
            {
                Container = null;
                Data = default;
                OnDisposed();
                _isDisposing = false;
            }
        }

        private protected virtual void OnInitiated(IDiContainer container)
        {
        }

        private protected virtual void OnDisposed()
        {
        }

        public abstract void Install(DiContainerBindings b);
    }

    public abstract class MonoBehaviourSubordinateEntryPoint<TData, TContext> : MonoBehaviourSubordinateEntryPoint<TData>
        where TContext : class
    {
        public TContext? Context { get; private set; }

        public new TContext Initiate(TData data)
        {
            base.Initiate(data);
            return Context!;
        }

        private protected override void OnInitiated(IDiContainer container)
        {
            Context = container.Resolve<TContext>();
        }

        private protected override void OnDisposed()
        {
            Context = default;
        }
    }
}
