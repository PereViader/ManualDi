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

            try
            {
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

                try
                {
                    OnInitiated(container);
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

        public new async ValueTask<TContext> Initiate(TData data, CancellationToken ct)
        {
            await base.Initiate(data, ct);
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
