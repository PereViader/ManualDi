using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace ManualDi.Async.Unity3d
{
    public abstract class MonoBehaviourRootEntryPoint : MonoBehaviour, IInstaller, IAsyncDisposable
    {
        public bool InitializeOnStart = true;

        public bool IsInitialized => Container is not null;
        public IDiContainer? Container { get; private set; }

        private bool _isDisposing;

        public async void Start()
        {
            if (!InitializeOnStart)
            {
                return;
            }

            var destroyCt = destroyCancellationToken;
            try
            {
                await Initiate(destroyCt);
            }
            catch (OperationCanceledException) when (destroyCt.IsCancellationRequested)
            {
            }
        }

        public async ValueTask Initiate(CancellationToken ct)
        {
            if (IsInitialized)
            {
                throw new InvalidOperationException("Context is already initialized");
            }

            var destroyCt = destroyCancellationToken;
            var bindings = new DiContainerBindings()
                .Install(this);

            CancellationToken buildCt;
            if (ct == destroyCt || !destroyCt.CanBeCanceled)
            {
                buildCt = ct;
            }
            else if (!ct.CanBeCanceled)
            {
                buildCt = destroyCt;
            }
            else
            {
                var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, destroyCt);
                bindings.QueueDispose(linkedCts);
                buildCt = linkedCts.Token;
            }

            var container = await InitiateWrapper(bindings.Build(buildCt));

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
                _isDisposing = false;
            }
        }

        public abstract void Install(DiContainerBindings b);
    }
}
