using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace ManualDi.Sync
{
    public sealed class DiContainer : IDiContainer
    {
        private readonly Dictionary<IntPtr, BindingNode> allBindings;
        private readonly IDiContainer? parentDiContainer;
        private readonly CancellationTokenSource cancellationTokenSource;

        internal bool HasParent
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => parentDiContainer is not null;
        }
        
        private DiContainerInitializer diContainerInitializer;
        private DiContainerDisposer diContainerDisposer;
        private Binding? injectedBinding;
        
        public CancellationToken CancellationToken => cancellationTokenSource.Token;
        public Binding? InjectedBinding => injectedBinding;
        
        internal DiContainer(
            Dictionary<IntPtr, BindingNode> allBindings, 
            IDiContainer? parentDiContainer,
            CancellationTokenSource cancellationTokenSource,
            int? initializationsCount = null, 
            int? disposablesCount = null)
        {
            diContainerInitializer = new(initializationsCount);
            diContainerDisposer = new(disposablesCount);

            this.allBindings = allBindings;
            this.parentDiContainer = parentDiContainer;
            this.cancellationTokenSource = cancellationTokenSource;
        }

        public void Initialize()
        {
            foreach (var node in allBindings.Values)
            {
                ResolveBinding(node.Binding);

                var current = node.Next;
                while (current is not null)
                {
                    ResolveBinding(current.Binding);
                    current = current.Next;
                }
            }
        }

        public object? ResolveContainer(Type type)
        {
            var resolution = ResolveContainer(type.TypeHandle.Value);
            if (resolution is null && parentDiContainer is not null)
            {
                return ResolveCustomParentContainer(type);
            }

            return resolution;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal object? ResolveCustomParentContainer(Type type)
        {
            return GetCustomParentContainer()?.ResolveContainer(type);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private IDiContainer? GetCustomParentContainer()
        {
            var current = parentDiContainer;
            while (current is DiContainer parent)
            {
                current = parent.parentDiContainer;
            }

            return current;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal object? ResolveContainer(IntPtr typeHandle)
        {
            if (allBindings.TryGetValue(typeHandle, out var node))
            {
                return ResolveBinding(node.Binding);
            }

            if (parentDiContainer is null)
            {
                return null;
            }

            return ResolveParentContainer(typeHandle);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private object? ResolveParentContainer(IntPtr typeHandle)
        {
            var current = parentDiContainer;
            while (current is DiContainer parent)
            {
                if (parent.allBindings.TryGetValue(typeHandle, out var node))
                {
                    return parent.ResolveBinding(node.Binding);
                }

                current = parent.parentDiContainer;
            }

            return null;
        }
        
        internal object ResolveBinding(Binding binding)
        {
            if (binding.Instance is not null)
            {
                return binding.Instance;
            }

            if (binding.isResolving)
            {
                ThrowHelper.ThrowCircularDependency(binding.ConcreteType, this);
            }
            binding.isResolving = true;
            
            var previousInjectedBinding = injectedBinding;
            injectedBinding = binding;

            if (injectedBinding.FromDelegate is null)
            {
                ThrowHelper.ThrowFromDelegateIsNull(injectedBinding);
            }

            object? instance;
            if (injectedBinding.FromDelegate is FromDelegate fromDelegate)
            {
                instance = fromDelegate.Invoke(this);
                if (instance is null)
                {
                    ThrowHelper.ThrowCouldNotCreateObject(injectedBinding);
                }
            }
            else
            {
                instance = injectedBinding.FromDelegate;
            }

            binding.Instance = instance;
            
            binding.InjectionDelegate?.Invoke(instance, this);
            if (binding.InitializationDelegate is not null)
            {
                diContainerInitializer.QueueInitialize(binding.InitializationDelegate, instance);
            }
            
            if (binding.TryToDispose && instance is IDisposable disposable)
            {
                QueueDispose(disposable);
            }

            injectedBinding = previousInjectedBinding;
            if (injectedBinding is null)
            {
                diContainerInitializer.InitializeCurrentLevelQueued(this);
            }

            return instance;
        }

        public void ResolveAllContainer(Type type, IList resolutions)
        {
            ResolveAllContainer(type.TypeHandle.Value, resolutions);
            if (parentDiContainer is not null)
            {
                ResolveAllCustomParentContainer(type, resolutions);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void ResolveAllCustomParentContainer(Type type, IList resolutions)
        {
            GetCustomParentContainer()?.ResolveAllContainer(type, resolutions);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ResolveAllContainer(IntPtr typeHandle, IList resolutions)
        {
            ResolveAllLocal(typeHandle, resolutions);

            if (parentDiContainer is DiContainer parent)
            {
                parent.ResolveAllParentContainer(typeHandle, resolutions);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ResolveAllParentContainer(IntPtr typeHandle, IList resolutions)
        {
            IDiContainer? current = this;
            while (current is DiContainer parent)
            {
                parent.ResolveAllLocal(typeHandle, resolutions);
                current = parent.parentDiContainer;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ResolveAllLocal(IntPtr typeHandle, IList resolutions)
        {
            if (allBindings.TryGetValue(typeHandle, out var node))
            {
                resolutions.Add(ResolveBinding(node.Binding));

                var current = node.Next;
                while (current is not null)
                {
                    resolutions.Add(ResolveBinding(current.Binding));
                    current = current.Next;
                }
            }
        }

        public bool WouldResolveContainer(Type type)
        {
            if (WouldResolveContainer(type.TypeHandle.Value))
            {
                return true;
            }

            return parentDiContainer is not null && WouldResolveCustomParentContainer(type);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal bool WouldResolveCustomParentContainer(Type type)
        {
            return GetCustomParentContainer()?.WouldResolveContainer(type) ?? false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool WouldResolveContainer(IntPtr typeHandle)
        {
            if (allBindings.ContainsKey(typeHandle))
            {
                return true;
            }

            if (parentDiContainer is null)
            {
                return false;
            }

            return WouldResolveParentContainer(typeHandle);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool WouldResolveParentContainer(IntPtr typeHandle)
        {
            var current = parentDiContainer;
            while (current is DiContainer parent)
            {
                if (parent.allBindings.ContainsKey(typeHandle))
                {
                    return true;
                }

                current = parent.parentDiContainer;
            }

            return false;
        }
        
        public void QueueDispose(IDisposable disposable)
        {
            diContainerDisposer.QueueDispose(disposable);
        }
        
        public void QueueDispose(Action disposableAction)
        {
            diContainerDisposer.QueueDispose(disposableAction);
        }

        public void Dispose()
        {
            if (diContainerDisposer.DisposedValue)
            {
                return;
            }
            
            cancellationTokenSource.Cancel();
            cancellationTokenSource.Dispose();
            
            diContainerDisposer.Dispose();
        }
    }
}
