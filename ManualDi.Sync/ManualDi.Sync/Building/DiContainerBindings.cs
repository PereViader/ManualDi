using System;
using System.Collections.Generic;
using System.Threading;

namespace ManualDi.Sync
{
    public delegate void ContainerDelegate(IDiContainer diContainer);
    
    public sealed class DiContainerBindings
    {
        internal readonly Dictionary<IntPtr, BindingNode> bindingsByType;
        private readonly List<ContainerDelegate> injectDelegates;
        private readonly List<ContainerDelegate> initializeDelegates;
        private readonly List<ContainerDelegate> startupDelegates;
        private readonly List<object> disposables;
        private readonly int? containerInitializationsCount;
        private readonly int? containerDisposablesCount;

        internal IDiContainer? parentDiContainer;
        internal DiContainerBindings? parentDiContainerBindings;
        private CancellationTokenSource? cancellationTokenSource;
        private bool isBuilt;

        public DiContainerBindings(
            int? bindingsCapacity = null, 
            int? injectCapacity = null,
            int? initializationCapacity = null,
            int? disposeCapacity = null,
            int? startupCapacity = null,
            int? containerInitializationsCount = null, 
            int? containerDisposablesCount = null
            )
        {
            bindingsByType = bindingsCapacity.HasValue ? new(bindingsCapacity.Value) : new();
            injectDelegates = injectCapacity.HasValue ? new(injectCapacity.Value) : new();
            initializeDelegates = initializationCapacity.HasValue ? new(initializationCapacity.Value) : new();
            disposables = disposeCapacity.HasValue ? new(disposeCapacity.Value) : new();
            startupDelegates = startupCapacity.HasValue ? new(startupCapacity.Value) : new();
            this.containerInitializationsCount = containerInitializationsCount;
            this.containerDisposablesCount = containerDisposablesCount;
        }
        
        internal void AddBinding(Binding binding, Type type)
        {
            var typeIntPtr = type.TypeHandle.Value;
            if (bindingsByType.TryAdd(typeIntPtr, new BindingNode(binding)))
            {
                return;
            }

            var node = bindingsByType[typeIntPtr];
            if (node.Next is null)
            {
                bindingsByType[typeIntPtr] = new BindingNode(node.Binding, new BindingChainHead(binding));
            }
            else
            {
                node.Next.Append(binding);
            }
        }

        internal Binding? GetBinding(Type type)
        {
            var typeIntPtr = type.TypeHandle.Value;
            if (!bindingsByType.TryGetValue(typeIntPtr, out var node))
            {
                return null;
            }
            return node.Binding;
        }
        
        internal bool RemoveBinding(Type type)
        {
            var typeIntPtr = type.TypeHandle.Value;
            return bindingsByType.Remove(typeIntPtr);
        }

        internal void RemoveKeyedBindings(Type keyedType, Type apparentType)
        {
            var keyedTypeIntPtr = keyedType.TypeHandle.Value;
            if (!bindingsByType.TryGetValue(keyedTypeIntPtr, out var keyedNode))
            {
                return;
            }

            bindingsByType.Remove(keyedTypeIntPtr);

            RemoveBindingFromApparentAndConcrete(apparentType, keyedNode.Binding);

            BindingChainNode? current = keyedNode.Next;
            while (current is not null)
            {
                RemoveBindingFromApparentAndConcrete(apparentType, current.Binding);
                current = current.Next;
            }
        }

        private void RemoveBindingFromApparentAndConcrete(Type apparentType, Binding binding)
        {
            RemoveBindingInstance(apparentType, binding);
            if (binding.ConcreteType != apparentType)
            {
                RemoveBindingInstance(binding.ConcreteType, binding);
            }
        }

        private void RemoveBindingInstance(Type type, Binding bindingToRemove)
        {
            var typeIntPtr = type.TypeHandle.Value;
            if (!bindingsByType.TryGetValue(typeIntPtr, out var node))
            {
                return;
            }

            if (ReferenceEquals(node.Binding, bindingToRemove))
            {
                if (node.Next is null)
                {
                    bindingsByType.Remove(typeIntPtr);
                    return;
                }

                bindingsByType[typeIntPtr] = PromoteHead(node.Next);
                return;
            }

            if (node.Next is null)
            {
                return;
            }

            var head = node.Next;
            if (ReferenceEquals(head.Binding, bindingToRemove))
            {
                bindingsByType[typeIntPtr] = head.Next is null
                    ? new BindingNode(node.Binding)
                    : new BindingNode(node.Binding, CreateChainHead(head.Next, head.Tail));
                return;
            }

            BindingChainNode previous = head;
            BindingChainNode? current = head.Next;
            while (current is not null)
            {
                if (ReferenceEquals(current.Binding, bindingToRemove))
                {
                    previous.Next = current.Next;
                    if (ReferenceEquals(current, head.Tail))
                    {
                        head.Tail = previous;
                    }
                    return;
                }

                previous = current;
                current = current.Next;
            }
        }

        private static BindingNode PromoteHead(BindingChainHead head)
        {
            return head.Next is null
                ? new BindingNode(head.Binding)
                : new BindingNode(head.Binding, CreateChainHead(head.Next, head.Tail));
        }

        private static BindingChainHead CreateChainHead(BindingChainNode first, BindingChainNode existingTail)
        {
            var newHead = new BindingChainHead(first.Binding);
            if (first.Next is not null)
            {
                newHead.Next = first.Next;
                newHead.Tail = existingTail;
            }
            return newHead;
        }
        
        public void QueueInject(ContainerDelegate containerDelegate)
        {
            injectDelegates.Add(containerDelegate);
        }

        public void QueueInitialize(ContainerDelegate containerDelegate)
        {
            initializeDelegates.Add(containerDelegate);
        }
        
        public void QueueStartup(ContainerDelegate containerDelegate)
        {
            startupDelegates.Add(containerDelegate);
        }
        
        public void QueueDispose(Action action)
        {
            disposables.Add(action);
        }

        public void QueueDispose(IDisposable disposable)
        {
            disposables.Add(disposable);
        }
        
        public DiContainerBindings WithParentContainer(IDiContainer? diContainer)
        {
            if (parentDiContainerBindings is not null)
            {
                throw new InvalidOperationException($"Can't have both parent DiContainer and DiContainerBindings");
            }
            parentDiContainer = diContainer;
            return this;
        }
        
        public DiContainerBindings WithParentBindings(DiContainerBindings? diContainerBindings)
        {
            if (parentDiContainer is not null)
            {
                throw new InvalidOperationException($"Can't have both parent DiContainer and DiContainerBindings");
            }
            parentDiContainerBindings = diContainerBindings;
            return this;
        }

        public DiContainerBindings WithCancellationTokenSource(CancellationTokenSource cancellationTokenSource)
        {
            this.cancellationTokenSource = cancellationTokenSource;
            return this;
        }
        
        private void MarkAsBuilt()
        {
            if (isBuilt)
            {
                throw new InvalidOperationException("DiContainerBindings can only be built once.");
            }
            isBuilt = true;
        }

        internal Binding<TConcrete> BindAsSubContainer<TConcrete>(Binding<TConcrete> binding, bool withParent)
            where TConcrete : class
        {
            MarkAsBuilt();
            parentDiContainerBindings = null;
            binding.TryToDispose = false;
            binding.FromDelegate = (FromDelegate)(c =>
            {
                var subContainer = BuildInternal(withParent ? c : null);
                try
                {
                    var resolved = subContainer.Resolve<TConcrete>();
                    c.QueueDispose(subContainer);
                    return resolved;
                }
                catch (Exception resolveException)
                {
                    try
                    {
                        subContainer.Dispose();
                    }
                    catch (Exception disposeException)
                    {
                        throw new AggregateException(resolveException, disposeException);
                    }
                    throw;
                }
            });
            return binding;
        }

        public IDiContainer Build()
        {
            MarkAsBuilt();
            return BuildInternal(parentDiContainer);
        }

        private DiContainer BuildInternal(IDiContainer? runtimeParentDiContainer)
        {
            var diContainer = new DiContainer(
                bindingsByType,
                runtimeParentDiContainer,
                cancellationTokenSource ?? new CancellationTokenSource(),
                containerInitializationsCount,
                containerDisposablesCount);

            try
            {
                for (int i = 0; i < disposables.Count; i++)
                {
                    diContainer.QueueDisposeObject(disposables[i]);
                }

                diContainer.Initialize();

                foreach (var injectDelegate in injectDelegates)
                {
                    injectDelegate.Invoke(diContainer);
                }

                foreach (var initializationDelegate in initializeDelegates)
                {
                    initializationDelegate.Invoke(diContainer);
                }

                foreach (var startupDelegate in startupDelegates)
                {
                    startupDelegate.Invoke(diContainer);
                }

                return diContainer;
            }
            catch (Exception buildException)
            {
                try
                {
                    diContainer.Dispose();
                }
                catch (Exception disposeException)
                {
                    throw new AggregateException(buildException, disposeException);
                }
                throw;
            }
        }
    }
}
