using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async
{
    public delegate void ContainerDelegate(IDiContainer diContainer);
    public delegate Task AsyncContainerDelegate(IDiContainer diContainer, CancellationToken token);

    public sealed class DiContainerBindings
    {
        internal readonly Dictionary<IntPtr, BindingNode> bindingsByType;
        private readonly List<ContainerDelegate> injectDelegates;
        private readonly List<object> initializeDelegates;
        private readonly List<object> startupDelegates;
        private readonly List<object> disposables;
        
        private bool failureDebugReportEnabled;

        internal IDiContainer? parentDiContainer;
        internal DiContainerBindings? parentDiContainerBindings;
        private CancellationTokenSource? cancellationTokenSource;
        private CancellationToken externalCancellationToken;
        private bool isBuilt;
        

        public DiContainerBindings(
            int? bindingsCapacity = null, 
            int? injectCapacity = null,
            int? initializationCapacity = null,
            int? disposeCapacity = null,
            int? startupCapacity = null
            )
        {
            bindingsByType = bindingsCapacity.HasValue ? new(bindingsCapacity.Value) : new();
            injectDelegates = injectCapacity.HasValue ? new(injectCapacity.Value) : new();
            initializeDelegates = initializationCapacity.HasValue ? new(initializationCapacity.Value) : new();
            disposables = disposeCapacity.HasValue ? new(disposeCapacity.Value) : new();
            startupDelegates = startupCapacity.HasValue ? new(startupCapacity.Value) : new();
        }
        
        internal void AddBinding(Binding binding, Type type)
        {
            var apparentType = type.TypeHandle.Value;
            if (bindingsByType.TryAdd(apparentType, new BindingNode(binding)))
            {
                return;
            }

            var node = bindingsByType[apparentType];
            if (node.Next is null)
            {
                bindingsByType[apparentType] = new BindingNode(node.Binding, new BindingChainHead(binding));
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
        
        public void QueueInject(ContainerDelegate containerDelegate)
        {
            injectDelegates.Add(containerDelegate);
        }

        public void QueueInitialize(ContainerDelegate containerDelegate)
        {
            initializeDelegates.Add(containerDelegate);
        }
        
        public void QueueInitializeAsync(AsyncContainerDelegate asyncContainerDelegate)
        {
            initializeDelegates.Add(asyncContainerDelegate);
        }
        
        public void QueueStartup(ContainerDelegate containerDelegate)
        {
            startupDelegates.Add(containerDelegate);
        }
        
        public void QueueStartupAsync(AsyncContainerDelegate asyncContainerDelegate)
        {
            startupDelegates.Add(asyncContainerDelegate);
        }
        
        public void QueueDispose(Action action)
        {
            disposables.Add(action);
        }
        
        public void QueueDispose(IDisposable disposable)
        {
            disposables.Add(disposable);
        }
        
        public void QueueAsyncDispose(Func<ValueTask> action)
        {
            disposables.Add(action);
        }
        
        public void QueueAsyncDispose(IAsyncDisposable asyncDisposable)
        {
            disposables.Add(asyncDisposable);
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
        
        public DiContainerBindings WithFailureDebugReport()
        {
            failureDebugReportEnabled = true;
            return this;
        }

        public DiContainerBindings WithCancellationTokenSource(CancellationTokenSource cancellationTokenSource)
        {
            this.cancellationTokenSource = cancellationTokenSource;
            return this;
        }

        public DiContainerBindings WithCancellationToken(CancellationToken cancellationToken)
        {
            if (externalCancellationToken.CanBeCanceled && externalCancellationToken != cancellationToken)
            {
                throw new InvalidOperationException("A CancellationToken has already been configured on these bindings");
            }

            externalCancellationToken = cancellationToken;
            return this;
        }

        public Action<IDependencyResolver> GatherDependencies()
        {
            var dependencyExtractor = new DependencyExtractor(bindingsByType);
            return dependencyExtractor.ResolveDependencies;
        }
        
        private void AttachFailureDebugReportIfEnabled(Exception exception, DiContainer diContainer)
        {
            if (failureDebugReportEnabled &&
                !exception.Data.IsReadOnly &&
                !exception.Data.Contains(DiContainer.FailureDebugReportKey))
            {
                exception.Data[DiContainer.FailureDebugReportKey] = diContainer.GetFailureDebugReport();
            }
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
            if (withParent)
            {
                binding.DependsOn(GatherDependencies());
            }

            binding.TryToDispose = false;
            DiContainer? subContainer = null!;

            return binding
                .FromMethodAsync(async (c, ct) =>
                {
                    var cts = cancellationTokenSource ?? new CancellationTokenSource();
                    subContainer = new DiContainer(
                        bindingsByType,
                        withParent ? c : null,
                        disposables,
                        cts);

                    c.QueueAsyncDispose(subContainer);
                    try
                    {
                        var subCt = CombineCancellationTokens(ct, externalCancellationToken, out var linkedCts);
                        if (linkedCts is not null)
                        {
                            subContainer.QueueDispose(linkedCts);
                        }
                        subContainer.RegisterCancellationToken(subCt);
                        subContainer.SetupBindings();
                        await subContainer.InitializeCreate();

                        return subContainer.Resolve<TConcrete>();
                    }
                    catch (Exception ex)
                    {
                        if (subContainer is not null)
                        {
                            AttachFailureDebugReportIfEnabled(ex, subContainer);
                        }
                        throw;
                    }
                })
                .Inject((_, _) =>
                {
                    try
                    {
                        subContainer.InitializeInject();
                    }
                    catch (Exception ex)
                    {
                        if (subContainer is not null)
                        {
                            AttachFailureDebugReportIfEnabled(ex, subContainer);
                        }
                        throw;
                    }
                })
                .InitializeAsync(async (_, ct) =>
                {
                    try
                    {
                        await subContainer.InitializeInitialize();

                        await RunQueuedDelegatesAsync(subContainer);
                    }
                    catch (Exception ex)
                    {
                        if (subContainer is not null)
                        {
                            AttachFailureDebugReportIfEnabled(ex, subContainer);
                        }
                        throw;
                    }

                    subContainer.ReleaseBindingsList();
                });
        }
        
        public async ValueTask<IDiContainer> Build(CancellationToken ct)
        {
            MarkAsBuilt();
            var cts = cancellationTokenSource ?? new CancellationTokenSource();
            var diContainer = new DiContainer(
                bindingsByType,
                parentDiContainer,
                disposables,
                cts);

            try
            {
                var buildCt = CombineCancellationTokens(ct, externalCancellationToken, out var linkedCts);
                if (linkedCts is not null)
                {
                    disposables.Add(linkedCts);
                }
                diContainer.RegisterCancellationToken(buildCt);
                diContainer.SetupBindings();
                await diContainer.InitializeCreate();
                diContainer.InitializeInject();
                await diContainer.InitializeInitialize();
            
                await RunQueuedDelegatesAsync(diContainer);

                diContainer.ReleaseBindingsList();
                return diContainer;
            }
            catch (Exception buildException)
            {
                AttachFailureDebugReportIfEnabled(buildException, diContainer);
                
                try
                {
                    await diContainer.DisposeAsync();
                }
                catch (Exception disposeException)
                {
                    throw new AggregateException(buildException, disposeException);
                }
                throw;
            }
        }
        private static CancellationToken CombineCancellationTokens(
            CancellationToken primary,
            CancellationToken secondary,
            out CancellationTokenSource? linkedCts)
        {
            if (!secondary.CanBeCanceled || secondary == primary)
            {
                linkedCts = null;
                return primary;
            }

            if (!primary.CanBeCanceled)
            {
                linkedCts = null;
                return secondary;
            }

            linkedCts = CancellationTokenSource.CreateLinkedTokenSource(primary, secondary);
            return linkedCts.Token;
        }

        private async ValueTask RunQueuedDelegatesAsync(DiContainer container)
        {
            foreach (var injectDelegate in injectDelegates)
            {
                injectDelegate.Invoke(container);
            }

            foreach (var initializationDelegate in initializeDelegates)
            {
                switch (initializationDelegate)
                {
                    case AsyncContainerDelegate asyncInitializationDelegate:
                        await asyncInitializationDelegate.Invoke(container, container.CancellationToken);
                        break;
                    case ContainerDelegate syncInitializationDelegate:
                        syncInitializationDelegate.Invoke(container);
                        break;
                    default:
                        ThrowHelper.ThrowUnexpectedInitializationDelegateType(initializationDelegate);
                        break;
                }
            }

            foreach (var startupDelegate in startupDelegates)
            {
                switch (startupDelegate)
                {
                    case AsyncContainerDelegate asyncStartupDelegate:
                        await asyncStartupDelegate.Invoke(container, container.CancellationToken);
                        break;
                    case ContainerDelegate syncStartupDelegate:
                        syncStartupDelegate.Invoke(container);
                        break;
                    default:
                        ThrowHelper.ThrowUnexpectedStartupDelegateType(startupDelegate);
                        break;
                }
            }
        }
    }
}
