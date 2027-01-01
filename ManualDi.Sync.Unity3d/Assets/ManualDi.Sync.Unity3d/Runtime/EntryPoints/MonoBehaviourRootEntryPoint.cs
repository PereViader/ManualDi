using System;
using UnityEngine;

namespace ManualDi.Sync.Unity3d
{
    public abstract class MonoBehaviourRootEntryPoint : MonoBehaviour, IInstaller, IDisposable
    {
        public bool InitializeOnStart = true;
        
        public bool IsInitialized => Container is not null;
        public IDiContainer? Container { get; private set; }

        private bool _isDisposing;
        
        public void Start()
        {
            if (!InitializeOnStart)
            {
                return;
            }
            
            Initiate();
        }

        public void Initiate()
        {
            if (IsInitialized)
            {
                throw new InvalidOperationException("Context is already initialized");
            }
            
            Container = new DiContainerBindings()
                .Install(this)
                .Build();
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
                _isDisposing = false;
            }
        }

        public abstract void Install(DiContainerBindings b);
    }
}