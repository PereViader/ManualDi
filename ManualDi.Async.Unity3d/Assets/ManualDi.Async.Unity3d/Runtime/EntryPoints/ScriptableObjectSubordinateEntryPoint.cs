using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ManualDi.Async.Unity3d
{
    public abstract class ScriptableObjectSubordinateEntryPoint<TData> : ScriptableObject, IInstaller, IAsyncDisposable
    {
        public bool IsInitialized => Container is not null;
        public IDiContainer? Container { get; private set; }
        public TData? Data { get; private set; }

        private bool _isDisposing;

        public async ValueTask Initiate(TData data, CancellationToken ct)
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
            Container = await InitiateWrapper(bindings.Build(ct));
        }

        /// <summary>
        /// Override this method to add behaviour that should happen before and after the container is setup
        /// </summary>
        protected virtual ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
        {
            return task;
        }

        public async ValueTask DisposeAsync()
        {
            if (_isDisposing || Container is null)
            {
                return;
            }
            _isDisposing = true;
            try
            {
                await Container.DisposeAsync();
            }
            finally
            {
                Container = null;
                Data = default;
                _isDisposing = false;
            }
        }

        public abstract void Install(DiContainerBindings b);
    }

    public abstract class ScriptableObjectSubordinateEntryPoint<TData, TContext> : ScriptableObject, IInstaller, IAsyncDisposable
        where TContext : class
    {
        public bool IsInitialized => Container is not null;
        public IDiContainer? Container { get; private set; }
        public TContext? Context { get; private set; }
        public TData? Data { get; private set; }

        private bool _isDisposing;

        public async ValueTask<TContext> Initiate(TData data, CancellationToken ct)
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
            var container = await InitiateWrapper(bindings.Build(ct));
            TContext context;
            try
            {
                context = container.Resolve<TContext>();
            }
            catch (Exception resolveException)
            {
                try
                {
                    await container.DisposeAsync();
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

        protected virtual ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
        {
            return task;
        }

        public async ValueTask DisposeAsync()
        {
            if (_isDisposing || Container is null)
            {
                return;
            }
            _isDisposing = true;
            try
            {
                await Container.DisposeAsync();
            }
            finally
            {
                Container = null;
                Data = default;
                Context = default;
                _isDisposing = false;
            }
        }

        public abstract void Install(DiContainerBindings b);
    }
}
