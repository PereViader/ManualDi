using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ManualDi.Async.Unity3d
{
    public abstract class MonoBehaviourSubordinateEntryPoint<TData> : MonoBehaviour, IInstaller, IAsyncDisposable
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

            var destroyCt = destroyCancellationToken;
            Data = data;

            var bindings = new DiContainerBindings();
            if (Data is IInstaller dataInstaller)
            {
                bindings.Install(dataInstaller);
            }
            bindings.Install(this);

            var container = await InitiateWrapper(bindings
                .WithCancellationToken(destroyCt)
                .Build(ct));
            // If destroyed while Build was awaiting, OnDestroy already ran while Container was null and won't run again
            if (destroyCt.IsCancellationRequested)
            {
                await container.DisposeAsync();
                throw new OperationCanceledException(destroyCt);
            }

            Container = container;
        }

        /// <summary>
        /// Override this method to add behaviour that should happen before and after the container is setup
        /// </summary>
        protected virtual ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
        {
            return task;
        }

        public virtual async void OnDestroy()
        {
            await DisposeAsync();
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

    public abstract class MonoBehaviourSubordinateEntryPoint<TData, TContext> : MonoBehaviour, IInstaller, IAsyncDisposable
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

            var destroyCt = destroyCancellationToken;
            Data = data;

            var bindings = new DiContainerBindings();
            if (Data is IInstaller dataInstaller)
            {
                bindings.Install(dataInstaller);
            }
            bindings.Install(this);

            var container = await InitiateWrapper(bindings
                .WithCancellationToken(destroyCt)
                .Build(ct));
            // If destroyed while Build was awaiting, OnDestroy already ran while Container was null and won't run again
            if (destroyCt.IsCancellationRequested)
            {
                await container.DisposeAsync();
                throw new OperationCanceledException(destroyCt);
            }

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

        /// <summary>
        /// Override this method to add behaviour that should happen before and after the container is setup
        /// </summary>
        protected virtual ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
        {
            return task;
        }

        public virtual async void OnDestroy()
        {
            await DisposeAsync();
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
