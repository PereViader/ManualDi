using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestSubContainer
{
    public interface IParentService;
    private sealed class ParentService : IParentService;

    private interface IFoo;
    private sealed class ParentFoo : IFoo;
    private sealed class ChildFoo : IFoo;

    private sealed class SubConfig
    {
        public bool Enabled { get; init; }
    }

    private sealed class ChildDependingOnParent(IParentService parentService)
    {
        public IParentService ParentService { get; } = parentService;
    }

    private sealed class ParentConsumer(ChildDependingOnParent child)
    {
        public ChildDependingOnParent Child { get; } = child;
    }

    private sealed class DisposableResource : IDisposable
    {
        public int DisposeCount { get; private set; }
        public void Dispose() => DisposeCount++;
    }

    private sealed class AsyncDisposableResource : IAsyncDisposable
    {
        public int DisposeAsyncCount { get; private set; }
        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return default;
        }
    }

    [ManualDi]
    public sealed class GeneratedParentDep;

    [ManualDi]
    public sealed class GeneratedChildService(GeneratedParentDep parentDep)
    {
        public GeneratedParentDep ParentDep { get; } = parentDep;
    }

    [ManualDi]
    public sealed class GeneratedCyclicChildService
    {
        public void Inject([CyclicDependency] GeneratedParentDep parentDep) { }
    }

    [Test]
    public async Task BindSubContainer_ResolvesFromRuntimeParentContainer()
    {
        var parentService = new ParentService();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.Bind<ChildDependingOnParent>()
                    .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()))
                    .DependsOn(d => d.ConstructorDependency<IParentService>());
            });
            b.Bind<ParentConsumer>()
                .FromMethod(c => new ParentConsumer(c.Resolve<ChildDependingOnParent>()))
                .DependsOn(d => d.ConstructorDependency<ChildDependingOnParent>());
            b.Bind<IParentService>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return parentService;
            });
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<ParentConsumer>();
        Assert.That(consumer.Child.ParentService, Is.SameAs(parentService));
    }

    [Test]
    public async Task BindSubContainer_OverridesParentBindingAndInheritsOthers()
    {
        var parentFoo = new ParentFoo();
        var childFoo = new ChildFoo();

        IFoo? resolvedSubFoo = null;
        IReadOnlyList<IFoo>? allFoos = null;
        bool wouldResolveParent = false;
        bool tryResolvedParent = false;
        ParentService? resolvedParentNullable = null;

        var parentService = new ParentService();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<ParentService>().FromInstance(parentService);
            b.Bind<IFoo>().FromInstance(parentFoo);
            b.BindSubContainer<object>(sub =>
            {
                sub.Bind<IFoo>().FromInstance(childFoo);
                sub.Bind<object>().FromInstance(new object());
                sub.QueueInitialize(c =>
                {
                    resolvedSubFoo = c.Resolve<IFoo>();
                    allFoos = c.ResolveAll<IFoo>();
                    wouldResolveParent = c.WouldResolve<ParentService>();
                    tryResolvedParent = c.TryResolve<ParentService>(out _);
                    resolvedParentNullable = c.ResolveNullable<ParentService>();
                });
            });
        }).Build(CancellationToken.None);

        Assert.That(container.Resolve<IFoo>(), Is.SameAs(parentFoo));
        Assert.That(resolvedSubFoo, Is.SameAs(childFoo));
        Assert.That(allFoos, Is.EqualTo(new IFoo[] { childFoo, parentFoo }));
        Assert.That(wouldResolveParent, Is.True);
        Assert.That(tryResolvedParent, Is.True);
        Assert.That(resolvedParentNullable, Is.SameAs(parentService));
    }

    [Test]
    public async Task BindSubContainer_NestedSubContainers_ResolveParentServicesAndConfigsAcrossLevels()
    {
        var config = new SubConfig { Enabled = true };
        var parentService = new ParentService();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<SubConfig>().FromInstance(config);
            b.Bind<IParentService>().FromInstance(parentService);

            b.BindSubContainer<ParentConsumer>(middle =>
            {
                middle.Bind<ChildFoo>().FromInstance(new ChildFoo());
                middle.BindSubContainer<ChildDependingOnParent>(leaf =>
                {
                    Assert.That(leaf.ResolveInstance<SubConfig>().Enabled, Is.True);
                    leaf.Bind<ChildDependingOnParent>()
                        .FromMethod(c =>
                        {
                            Assert.That(c.Resolve<ChildFoo>(), Is.Not.Null);
                            return new ChildDependingOnParent(c.Resolve<IParentService>());
                        })
                        .DependsOn(d =>
                        {
                            d.ConstructorDependency<ChildFoo>();
                            d.ConstructorDependency<IParentService>();
                        });
                });
                middle.Bind<ParentConsumer>()
                    .FromMethod(c => new ParentConsumer(c.Resolve<ChildDependingOnParent>()))
                    .DependsOn(d => d.ConstructorDependency<ChildDependingOnParent>());
            });
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<ParentConsumer>();
        Assert.That(consumer.Child.ParentService, Is.SameAs(parentService));
    }

    [Test]
    public async Task BindSubContainer_DisposesApparentAndInternalDisposablesOnceInOrder()
    {
        var parentDep = Substitute.For<IAsyncDisposable>();
        var subInternal = Substitute.For<IAsyncDisposable>();
        var subRoot = new AsyncDisposableResource();
        var subSyncRoot = new DisposableResource();
        var subQueueDispose = Substitute.For<Action>();
        var subQueueAsyncDispose = Substitute.For<Func<ValueTask>>();
        var parentConsumer = Substitute.For<IAsyncDisposable>();
        CancellationToken subCt = default;

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IAsyncDisposable>().FromInstance(parentDep);
            b.BindSubContainer<AsyncDisposableResource>(sub =>
            {
                sub.QueueDispose(subQueueDispose);
                sub.QueueAsyncDispose(subQueueAsyncDispose);
                sub.Bind<IAsyncDisposable>().FromInstance(subInternal);
                sub.Bind<DisposableResource>().FromInstance(subSyncRoot);
                sub.Bind<AsyncDisposableResource>()
                    .FromMethod(c =>
                    {
                        subCt = c.CancellationToken;
                        _ = c.Resolve<IAsyncDisposable>();
                        _ = c.Resolve<DisposableResource>();
                        return subRoot;
                    })
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<IAsyncDisposable>();
                        d.ConstructorDependency<DisposableResource>();
                    });
            });
            b.Bind<object>()
                .FromMethod(c =>
                {
                    _ = c.Resolve<AsyncDisposableResource>();
                    return parentConsumer;
                })
                .DependsOn(d => d.ConstructorDependency<AsyncDisposableResource>());
        }).Build(CancellationToken.None);

        Assert.That(subCt.CanBeCanceled, Is.True);
        Assert.That(subCt.IsCancellationRequested, Is.False);

        await container.DisposeAsync();

        Assert.That(subRoot.DisposeAsyncCount, Is.EqualTo(1));
        Assert.That(subSyncRoot.DisposeCount, Is.EqualTo(1));
        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        Received.InOrder(() =>
        {
            parentConsumer.DisposeAsync();
            subInternal.DisposeAsync();
            subQueueAsyncDispose.Invoke();
            subQueueDispose.Invoke();
            parentDep.DisposeAsync();
        });
    }

    [Test]
    public async Task BindSubContainer_RespectsSkipDisposableOnInnerBinding()
    {
        var subRoot = new AsyncDisposableResource();

        var container = await new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<AsyncDisposableResource>(sub =>
            {
                sub.Bind<AsyncDisposableResource>().FromInstance(subRoot).SkipDisposable();
            });
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Assert.That(subRoot.DisposeAsyncCount, Is.EqualTo(0));
    }

    [Test]
    public async Task BindSubContainer_WhenInitializeCreateThrowsAsync_DisposesSubContainerAndCtsAndPartialInstances()
    {
        var parentDisposable = Substitute.For<IAsyncDisposable>();
        var subSyncDisposable = Substitute.For<IDisposable>();
        var subAsyncDisposable = Substitute.For<IAsyncDisposable>();
        var subQueueDispose = Substitute.For<Action>();
        var subQueueAsyncDispose = Substitute.For<Func<ValueTask>>();
        CancellationToken subCt = default;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<IAsyncDisposable>().FromInstance(parentDisposable);
            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.QueueDispose(subQueueDispose);
                sub.QueueAsyncDispose(subQueueAsyncDispose);
                sub.Bind<IDisposable>().FromInstance(subSyncDisposable);
                sub.Bind<IAsyncDisposable>().FromInstance(subAsyncDisposable);
                sub.Bind<ChildDependingOnParent>()
                    .FromMethodAsync(async (c, ct) =>
                    {
                        subCt = ct;
                        await Task.Yield();
                        throw new InvalidOperationException("async create boom");
                    })
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<IDisposable>();
                        d.ConstructorDependency<IAsyncDisposable>();
                    });
            });
        });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(ex!.Message, Is.EqualTo("async create boom"));

        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        await subAsyncDisposable.Received(1).DisposeAsync();
        subSyncDisposable.Received(1).Dispose();
        await subQueueAsyncDispose.Received(1).Invoke();
        subQueueDispose.Received(1).Invoke();
        await parentDisposable.Received(1).DisposeAsync();
    }

    [Test]
    public async Task BindSubContainer_WhenCancelledDuringInitializeCreate_CancelsAndDisposesSubContainer()
    {
        using var buildCts = new CancellationTokenSource();
        var subSyncDisposable = Substitute.For<IDisposable>();
        var subAsyncDisposable = Substitute.For<IAsyncDisposable>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken subCt = default;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<object>(sub =>
            {
                sub.Bind<IDisposable>().FromInstance(subSyncDisposable);
                sub.Bind<IAsyncDisposable>().FromInstance(subAsyncDisposable);
                sub.Bind<object>()
                    .FromMethodAsync(async (_, ct) =>
                    {
                        subCt = ct;
                        started.SetResult();
                        await Task.Delay(Timeout.Infinite, ct);
                        return new object();
                    })
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<IDisposable>();
                        d.ConstructorDependency<IAsyncDisposable>();
                    });
            });
        });

        var buildTask = bindings.Build(buildCts.Token).AsTask();
        await started.Task;
        buildCts.Cancel();

        Assert.CatchAsync<OperationCanceledException>(async () => await buildTask);

        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        await subAsyncDisposable.Received(1).DisposeAsync();
        subSyncDisposable.Received(1).Dispose();
    }

    [Test]
    public async Task BindSubContainer_WhenResolveApparentThrows_DoesNotLeakSubContainerOrCts()
    {
        var subDisposable = Substitute.For<IDisposable>();
        var subAsyncDisposable = Substitute.For<IAsyncDisposable>();
        var subQueueDispose = Substitute.For<Action>();
        CancellationToken subCt = default;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.QueueDispose(subQueueDispose);
                sub.Bind<IDisposable>().FromInstance(subDisposable);
                sub.Bind<IAsyncDisposable>()
                    .FromMethod(c =>
                    {
                        subCt = c.CancellationToken;
                        return subAsyncDisposable;
                    });
                // Omit ChildDependingOnParent registration so subContainer.Resolve<TApparent>() throws
            });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));

        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        await subAsyncDisposable.Received(1).DisposeAsync();
        subDisposable.Received(1).Dispose();
        subQueueDispose.Received(1).Invoke();
    }

    [Test]
    public void BindSubContainer_WhenInitializeCreateAndDisposeBothThrow_ThrowsAggregateException()
    {
        var buildException = new InvalidOperationException("create failed");
        var disposeException = new InvalidOperationException("dispose failed");

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<object>(sub =>
            {
                sub.QueueDispose(() => throw disposeException);
                sub.Bind<object>().FromMethodAsync((_, _) => throw buildException);
            });
        });

        var aggregate = Assert.ThrowsAsync<AggregateException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(aggregate!.InnerExceptions, Has.Count.EqualTo(2));
        Assert.That(aggregate.InnerExceptions[0], Is.SameAs(buildException));
        Assert.That(aggregate.InnerExceptions[1], Is.SameAs(disposeException));
    }

    [Test]
    public void BindIsolatedSubContainer_DoesNotInheritParentBindingsOrConfigs()
    {
        var config = new SubConfig { Enabled = true };
        var parentService = new ParentService();
        var parentFoo = new ParentFoo();
        var childFoo = new ChildFoo();

        IReadOnlyList<IFoo>? isolatedAllFoos = null;
        bool? isolatedWouldResolve = null;
        bool? isolatedTryResolve = null;
        ParentService? isolatedNullable = null;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<SubConfig>().FromInstance(config);
            b.Bind<ParentService>().FromInstance(parentService);
            b.Bind<IFoo>().FromInstance(parentFoo);

            b.BindIsolatedSubContainer<IFoo>(sub =>
            {
                Assert.That(sub.TryResolveInstance<SubConfig>(out _), Is.False);
                Assert.That(sub.ResolveInstanceNullable<SubConfig>(), Is.Null);
                Assert.Throws<InvalidOperationException>(() => sub.ResolveInstance<SubConfig>());

                sub.Bind<IFoo>().FromInstance(childFoo);
                sub.QueueInitialize(c =>
                {
                    isolatedAllFoos = c.ResolveAll<IFoo>();
                    isolatedWouldResolve = c.WouldResolve<ParentService>();
                    isolatedTryResolve = c.TryResolve<ParentService>(out _);
                    isolatedNullable = c.ResolveNullable<ParentService>();
                    Assert.Throws<InvalidOperationException>(() => c.Resolve<ParentService>());
                });
            });
        });

        Assert.DoesNotThrowAsync(async () =>
        {
            await using var container = await bindings.Build(CancellationToken.None);
            Assert.That(isolatedAllFoos, Is.EqualTo(new IFoo[] { childFoo }));
            Assert.That(isolatedWouldResolve, Is.False);
            Assert.That(isolatedTryResolve, Is.False);
            Assert.That(isolatedNullable, Is.Null);
        });
    }

    [Test]
    public void BindIsolatedSubContainer_DoesNotPropagateDependenciesAndRejectsParentDependencies()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<GeneratedParentDep>().Default().FromConstructor();
            b.BindIsolatedSubContainer<GeneratedChildService>(sub =>
            {
                sub.Bind<GeneratedChildService>().Default().FromConstructor();
            });
        });

        var dependencyResolver = Substitute.For<IDependencyResolver>();
        bindings.GatherDependencies().Invoke(dependencyResolver);
        dependencyResolver.DidNotReceive().ConstructorDependency<GeneratedParentDep>();

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
    }

    [Test]
    public void BindIsolatedSubContainer_RejectsCyclicInjectionFromParent()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<GeneratedParentDep>().Default().FromConstructor();
            b.BindIsolatedSubContainer<GeneratedCyclicChildService>(sub =>
            {
                sub.Bind<GeneratedCyclicChildService>().Default().FromConstructor();
            });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
    }

    [Test]
    public void BindIsolatedSubContainer_CannotResolveParentDependencyViaFromMethod()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<IParentService, ParentService>().FromInstance(new ParentService());
            b.BindIsolatedSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.Bind<ChildDependingOnParent>()
                    .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()));
            });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
    }

    [Test]
    public async Task BindIsolatedSubContainer_DisposesOnceAndDoesNotLeakOnSetupBindingsOrCreateFailure()
    {
        var subRoot = new AsyncDisposableResource();
        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.BindIsolatedSubContainer<AsyncDisposableResource>(sub =>
            {
                sub.Bind<AsyncDisposableResource>().FromInstance(subRoot);
            });
        }).Build(CancellationToken.None))
        {
            Assert.That(container.Resolve<AsyncDisposableResource>(), Is.SameAs(subRoot));
        }

        Assert.That(subRoot.DisposeAsyncCount, Is.EqualTo(1));

        // Failure in SetupBindings (missing dependency inside isolated subcontainer)
        var setupQueueDispose = Substitute.For<Action>();
        var setupBindingsFailure = new DiContainerBindings().Install(b =>
        {
            b.Bind<GeneratedParentDep>().Default().FromConstructor();
            b.BindIsolatedSubContainer<GeneratedChildService>(sub =>
            {
                sub.QueueDispose(setupQueueDispose);
                sub.Bind<GeneratedChildService>().Default().FromConstructor();
            });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await setupBindingsFailure.Build(CancellationToken.None));
        setupQueueDispose.Received(1).Invoke();

        // Failure in InitializeCreate
        var createDisposable = Substitute.For<IDisposable>();
        var createAsyncDisposable = Substitute.For<IAsyncDisposable>();
        var createFailure = new DiContainerBindings().Install(b =>
        {
            b.BindIsolatedSubContainer<object>(sub =>
            {
                sub.Bind<IDisposable>().FromInstance(createDisposable);
                sub.Bind<IAsyncDisposable>().FromInstance(createAsyncDisposable);
                sub.Bind<object>()
                    .FromMethodAsync((_, _) => throw new InvalidOperationException("isolated boom"))
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<IDisposable>();
                        d.ConstructorDependency<IAsyncDisposable>();
                    });
            });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await createFailure.Build(CancellationToken.None));
        await createAsyncDisposable.Received(1).DisposeAsync();
        createDisposable.Received(1).Dispose();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<(IDiContainer Container, WeakReference<DiContainerBindings> BindingsRef)> BuildWithSubContainerAsync()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<SubConfig>().FromInstance(new SubConfig { Enabled = true });
            b.BindSubContainer<string>(sub =>
            {
                _ = sub.ResolveInstance<SubConfig>();
                sub.Bind<string>().FromInstance("42");
            });
        });
        var container = await bindings.Build(CancellationToken.None);
        return (container, new WeakReference<DiContainerBindings>(bindings));
    }

    [Test]
    public async Task BindSubContainer_DoesNotRetainParentDiContainerBindings()
    {
        var (container, bindingsRef) = await BuildWithSubContainerAsync();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(bindingsRef.TryGetTarget(out _), Is.False);
        Assert.That(container.Resolve<string>(), Is.EqualTo("42"));
        await container.DisposeAsync();
    }

    private sealed class InterfaceAsyncDisposableSubRoot : IFoo, IAsyncDisposable
    {
        public int DisposeAsyncCount { get; private set; }
        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return default;
        }
    }

    [ManualDi]
    public sealed class GeneratedNullableAndAllChildService(GeneratedParentDep? parentDep, IReadOnlyList<GeneratedParentDep> allParentDeps)
    {
        public GeneratedParentDep? ParentDep { get; } = parentDep;
        public IReadOnlyList<GeneratedParentDep> AllParentDeps { get; } = allParentDeps;
    }

    [Test]
    public async Task BindSubContainer_DisposesSubContainerBeforeParentDependencyBoundAfterIt()
    {
        var events = new List<string>();
        var parentService = Substitute.For<IParentService, IAsyncDisposable>();
        ((IAsyncDisposable)parentService).DisposeAsync().Returns(_ =>
        {
            events.Add("parentDep");
            return default;
        });

        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.QueueAsyncDispose(() =>
                {
                    events.Add("sub");
                    return default;
                });
                sub.Bind<ChildDependingOnParent>()
                    .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()))
                    .DependsOn(d => d.ConstructorDependency<IParentService>());
            });
            // Bound after BindSubContainer: GatherDependencies ensures parentService is created first and disposed last
            b.Bind<IParentService>().FromInstance(parentService);
        }).Build(CancellationToken.None))
        {
            Assert.That(container.Resolve<ChildDependingOnParent>().ParentService, Is.SameAs(parentService));
        }

        Assert.That(events, Is.EqualTo(new[] { "sub", "parentDep" }));
    }

    [Test]
    public async Task BindSubContainer_SyncDisposableAndInterfaceBackedAsyncDisposable_DisposeOnce()
    {
        var syncRoot = new DisposableResource();
        var ifaceRoot = new InterfaceAsyncDisposableSubRoot();

        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<DisposableResource>(sub =>
            {
                sub.Bind<DisposableResource>().FromInstance(syncRoot);
            });
            b.BindSubContainer<IFoo>(sub =>
            {
                sub.Bind<IFoo, InterfaceAsyncDisposableSubRoot>().FromInstance(ifaceRoot);
            });
        }).Build(CancellationToken.None))
        {
            Assert.That(container.Resolve<DisposableResource>(), Is.SameAs(syncRoot));
            Assert.That(container.Resolve<IFoo>(), Is.SameAs(ifaceRoot));
        }

        Assert.That(syncRoot.DisposeCount, Is.EqualTo(1));
        Assert.That(ifaceRoot.DisposeAsyncCount, Is.EqualTo(1));
    }

    [Test]
    public async Task BindSubContainer_WhenSubContainerInjectOrInitializeOrStartupThrows_DisposesSubContainerAndCts()
    {
        foreach (var failPhase in new[] { "inject", "initialize", "startup" })
        {
            var subSyncDisposable = Substitute.For<IDisposable>();
            var subAsyncDisposable = Substitute.For<IAsyncDisposable>();
            var subQueueDispose = Substitute.For<Action>();
            CancellationToken subCt = default;

            var bindings = new DiContainerBindings().Install(b =>
            {
                b.BindSubContainer<object>(sub =>
                {
                    sub.QueueDispose(subQueueDispose);
                    sub.Bind<IDisposable>().FromInstance(subSyncDisposable);
                    sub.Bind<IAsyncDisposable>().FromInstance(subAsyncDisposable);
                    var objBinding = sub.Bind<object>()
                        .FromMethod(c =>
                        {
                            subCt = c.CancellationToken;
                            return new object();
                        });

                    if (failPhase == "inject")
                    {
                        objBinding.Inject((_, _) => throw new InvalidOperationException("inject boom"));
                    }
                    else if (failPhase == "initialize")
                    {
                        objBinding.InitializeAsync((_, _) => throw new InvalidOperationException("initialize boom"));
                    }
                    else
                    {
                        sub.QueueStartupAsync((_, _) => throw new InvalidOperationException("startup boom"));
                    }
                });
            });

            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
            Assert.That(ex!.Message, Is.EqualTo($"{failPhase} boom"));
            Assert.That(subCt.IsCancellationRequested, Is.True);
            Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
            await subAsyncDisposable.Received(1).DisposeAsync();
            subSyncDisposable.Received(1).Dispose();
            subQueueDispose.Received(1).Invoke();
        }
    }

    [Test]
    public async Task BindSubContainer_WhenLaterParentStartupFails_DisposesSubContainerOnce()
    {
        var subDisposable = Substitute.For<IAsyncDisposable>();
        var subRoot = new AsyncDisposableResource();
        CancellationToken subCt = default;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<AsyncDisposableResource>(sub =>
            {
                sub.Bind<IAsyncDisposable>().FromInstance(subDisposable);
                sub.Bind<AsyncDisposableResource>()
                    .FromMethod(c =>
                    {
                        subCt = c.CancellationToken;
                        return subRoot;
                    })
                    .DependsOn(d => d.ConstructorDependency<IAsyncDisposable>());
            });
            b.QueueStartup(_ => throw new InvalidOperationException("parent startup boom"));
        });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(ex!.Message, Is.EqualTo("parent startup boom"));

        Assert.That(subRoot.DisposeAsyncCount, Is.EqualTo(1));
        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        await subDisposable.Received(1).DisposeAsync();
    }

    [Test]
    public void BindSubContainer_WhenInternalCircularDependencyFailsSetupBindings_DisposesQueuedDisposables()
    {
        var subQueueDispose = Substitute.For<Action>();

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<object>(sub =>
            {
                sub.QueueDispose(subQueueDispose);
                sub.Bind<object>()
                    .FromInstance(new object())
                    .DependsOn(d => d.ConstructorDependency<string>());
                sub.Bind<string>()
                    .FromInstance("cycle")
                    .DependsOn(d => d.ConstructorDependency<object>());
            });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        subQueueDispose.Received(1).Invoke();
    }

    [Test]
    public async Task BindSubContainer_WhenBuildTokenAlreadyCancelled_CancelsAndDisposesSubContainer()
    {
        using var buildCts = new CancellationTokenSource();
        buildCts.Cancel();

        var subQueueDispose = Substitute.For<Action>();
        CancellationToken subCt = default;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<object>(sub =>
            {
                sub.QueueDispose(subQueueDispose);
                sub.Bind<object>().FromMethodAsync((_, ct) =>
                {
                    subCt = ct;
                    ct.ThrowIfCancellationRequested();
                    return Task.FromResult<object?>(new object());
                });
            });
        });

        Assert.CatchAsync<OperationCanceledException>(async () => await bindings.Build(buildCts.Token));
        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        subQueueDispose.Received(1).Invoke();
    }

    [Test]
    public async Task BindIsolatedSubContainer_NullableAndAllDependencies_DoNotPropagateOrResolveFromParent()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<GeneratedParentDep>().Default().FromConstructor();
            b.BindIsolatedSubContainer<GeneratedNullableAndAllChildService>(sub =>
            {
                sub.Bind<GeneratedNullableAndAllChildService>().Default().FromConstructor();
            });
        });

        var dependencyResolver = Substitute.For<IDependencyResolver>();
        bindings.GatherDependencies().Invoke(dependencyResolver);
        dependencyResolver.DidNotReceive().NullableConstructorDependency<GeneratedParentDep>();
        dependencyResolver.DidNotReceive().AllConstructorDependency<GeneratedParentDep>();

        await using var container = await bindings.Build(CancellationToken.None);
        var child = container.Resolve<GeneratedNullableAndAllChildService>();
        Assert.That(child.ParentDep, Is.Null);
        Assert.That(child.AllParentDeps, Is.Empty);
    }

    [Test]
    public async Task BindSubContainer_WithGrandParentContainerAndNestedIsolatedSubContainer_RespectsBoundaries()
    {
        var grandParentService = new ParentService();
        var middleFoo = new ChildFoo();
        bool isolatedSawGrandParent = true;
        bool isolatedSawMiddle = true;
        bool directIsolatedSawGrandParent = true;

        await using var grandParent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IParentService>().FromInstance(grandParentService);
        }).Build(CancellationToken.None);

        await using var parent = await new DiContainerBindings()
            .WithParentContainer(grandParent)
            .Install(b =>
            {
                b.BindIsolatedSubContainer<int[]>(directIsolated =>
                {
                    directIsolated.Bind<int[]>().FromInstance([1]);
                    directIsolated.QueueInitialize(c => directIsolatedSawGrandParent = c.WouldResolve<IParentService>());
                });
                b.BindSubContainer<ParentConsumer>(middle =>
                {
                    middle.Bind<IFoo>().FromInstance(middleFoo);
                    middle.BindIsolatedSubContainer<string>(isolated =>
                    {
                        isolated.Bind<string>().FromInstance("7");
                        isolated.QueueInitialize(c =>
                        {
                            isolatedSawGrandParent = c.WouldResolve<IParentService>();
                            isolatedSawMiddle = c.WouldResolve<IFoo>();
                        });
                    });
                    middle.Bind<ChildDependingOnParent>()
                        .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()))
                        .DependsOn(d => d.ConstructorDependency<IParentService>());
                    middle.Bind<ParentConsumer>()
                        .FromMethod(c => new ParentConsumer(c.Resolve<ChildDependingOnParent>()))
                        .DependsOn(d => d.ConstructorDependency<ChildDependingOnParent>());
                });
            }).Build(CancellationToken.None);

        Assert.That(parent.Resolve<ParentConsumer>().Child.ParentService, Is.SameAs(grandParentService));
        Assert.That(isolatedSawGrandParent, Is.False);
        Assert.That(isolatedSawMiddle, Is.False);
        Assert.That(directIsolatedSawGrandParent, Is.False);
    }

    private interface IBar;
    private sealed class MultiApparentImpl : IFoo, IBar;
    private sealed class SecondFoo : IFoo;
    private readonly struct TestKey;

    private sealed class NoOpDependencyResolver : IDependencyResolver
    {
        public void ConstructorDependency<T>() where T : class { }
        public void NullableConstructorDependency<T>() where T : class { }
        public void AllConstructorDependency<T>() where T : class { }
        public void InjectionDependency<T>() where T : class { }
        public void NullableInjectionDependency<T>() where T : class { }
    }

    [Test]
    public void BindSubContainer_GatherDependencies_MultiApparentBinding_InvokesDependsOnOnce()
    {
        var bindDependsOnCalls = 0;
        var bindAllDependsOnCalls = 0;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<object>(sub =>
            {
                sub.Bind<object>().FromInstance(new object());
                sub.Bind<IFoo, IBar, MultiApparentImpl>()
                    .FromInstance(new MultiApparentImpl())
                    .DependsOn(d =>
                    {
                        bindDependsOnCalls++;
                        d.ConstructorDependency<IParentService>();
                    });
                sub.BindAll<IFoo, IBar, MultiApparentImpl>()
                    .FromInstance(new MultiApparentImpl())
                    .DependsOn(d =>
                    {
                        bindAllDependsOnCalls++;
                        d.ConstructorDependency<SubConfig>();
                    });
            });
        });

        var dependencyResolver = Substitute.For<IDependencyResolver>();
        var gatherDependencies = bindings.GatherDependencies();
        gatherDependencies.Invoke(dependencyResolver);

        Assert.That(bindDependsOnCalls, Is.EqualTo(1));
        Assert.That(bindAllDependsOnCalls, Is.EqualTo(1));
        dependencyResolver.Received(1).ConstructorDependency<IParentService>();
        dependencyResolver.Received(1).ConstructorDependency<SubConfig>();
    }

    [Test]
    public void BindSubContainer_GatherDependencies_KeyedBinding_InvokesDependsOnOnce()
    {
        var keyedWithApparentCalls = 0;
        var keyedConcreteCalls = 0;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<object>(sub =>
            {
                sub.Bind<object>().FromInstance(new object());
                sub.BindKeyed<IFoo, ChildFoo, TestKey>()
                    .FromInstance(new ChildFoo())
                    .DependsOn(d =>
                    {
                        keyedWithApparentCalls++;
                        d.ConstructorDependency<IParentService>();
                    });
                sub.BindKeyed<SecondFoo, TestKey>()
                    .FromInstance(new SecondFoo())
                    .DependsOn(d =>
                    {
                        keyedConcreteCalls++;
                        d.ConstructorDependency<SubConfig>();
                    });
            });
        });

        var dependencyResolver = Substitute.For<IDependencyResolver>();
        bindings.GatherDependencies().Invoke(dependencyResolver);

        Assert.That(keyedWithApparentCalls, Is.EqualTo(1));
        Assert.That(keyedConcreteCalls, Is.EqualTo(1));
        dependencyResolver.Received(1).ConstructorDependency<IParentService>();
        dependencyResolver.Received(1).ConstructorDependency<SubConfig>();
    }

    [Test]
    public void BindSubContainer_GatherDependencies_ChainedBindings_InvokesEachDependsOnOnce()
    {
        var firstCalls = 0;
        var secondCalls = 0;
        var thirdCalls = 0;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<object>(sub =>
            {
                sub.Bind<object>().FromInstance(new object());
                sub.Bind<IFoo, ChildFoo>()
                    .FromInstance(new ChildFoo())
                    .DependsOn(d =>
                    {
                        firstCalls++;
                        d.ConstructorDependency<IParentService>();
                    });
                sub.Bind<IFoo, SecondFoo>()
                    .FromInstance(new SecondFoo())
                    .DependsOn(d =>
                    {
                        secondCalls++;
                        d.ConstructorDependency<SubConfig>();
                    });
                sub.Bind<IFoo, IBar, MultiApparentImpl>()
                    .FromInstance(new MultiApparentImpl())
                    .DependsOn(d =>
                    {
                        thirdCalls++;
                        d.ConstructorDependency<DisposableResource>();
                    });
            });
        });

        var dependencyResolver = Substitute.For<IDependencyResolver>();
        var gatherDependencies = bindings.GatherDependencies();
        gatherDependencies.Invoke(dependencyResolver);

        Assert.That(firstCalls, Is.EqualTo(1));
        Assert.That(secondCalls, Is.EqualTo(1));
        Assert.That(thirdCalls, Is.EqualTo(1));
        dependencyResolver.Received(1).ConstructorDependency<IParentService>();
        dependencyResolver.Received(1).ConstructorDependency<SubConfig>();
        dependencyResolver.Received(1).ConstructorDependency<DisposableResource>();

        // Re-invoking the same delegate must still extract each binding's dependencies once (visited is per call)
        gatherDependencies.Invoke(dependencyResolver);

        Assert.That(firstCalls, Is.EqualTo(2));
        Assert.That(secondCalls, Is.EqualTo(2));
        Assert.That(thirdCalls, Is.EqualTo(2));
    }

    [Test]
    public void BindSubContainer_GatherDependencies_NestedSubContainer_MultiApparentInvokesDependsOnOnce()
    {
        var innerDependsOnCalls = 0;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<ParentConsumer>(middle =>
            {
                middle.Bind<ParentConsumer>().FromInstance(new ParentConsumer(new ChildDependingOnParent(new ParentService())));
                middle.BindSubContainer<IFoo>(leaf =>
                {
                    leaf.Bind<IFoo, IBar, MultiApparentImpl>()
                        .FromInstance(new MultiApparentImpl())
                        .DependsOn(d =>
                        {
                            innerDependsOnCalls++;
                            d.ConstructorDependency<IParentService>();
                        });
                });
            });
        });

        var dependencyResolver = Substitute.For<IDependencyResolver>();
        bindings.GatherDependencies().Invoke(dependencyResolver);

        Assert.That(innerDependsOnCalls, Is.EqualTo(1));
        dependencyResolver.Received(1).ConstructorDependency<IParentService>();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference InvokeGatherDependenciesAndReturnResolverRef(Action<IDependencyResolver> gatherDependencies, bool expectThrow)
    {
        var resolver = new NoOpDependencyResolver();
        if (expectThrow)
        {
            var ex = Assert.Throws<InvalidOperationException>(() => gatherDependencies.Invoke(resolver));
            Assert.That(ex!.Message, Is.EqualTo("dependsOn boom"));
        }
        else
        {
            gatherDependencies.Invoke(resolver);
        }

        return new WeakReference(resolver);
    }

    [Test]
    public void GatherDependencies_WithNullDependencies_ClearsParentResolver()
    {
        var gatherDependencies = new DiContainerBindings().Install(b =>
        {
            b.Bind<IFoo, IBar, MultiApparentImpl>().FromInstance(new MultiApparentImpl());
        }).GatherDependencies();

        var resolverRef = InvokeGatherDependenciesAndReturnResolverRef(gatherDependencies, expectThrow: false);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(resolverRef.IsAlive, Is.False);
        GC.KeepAlive(gatherDependencies);
    }

    [Test]
    public void GatherDependencies_WhenDependenciesThrows_ClearsParentResolverAndPropagatesException()
    {
        var gatherDependencies = new DiContainerBindings().Install(b =>
        {
            b.Bind<IFoo, IBar, MultiApparentImpl>()
                .FromInstance(new MultiApparentImpl())
                .DependsOn(_ => throw new InvalidOperationException("dependsOn boom"));
        }).GatherDependencies();

        var resolverRef = InvokeGatherDependenciesAndReturnResolverRef(gatherDependencies, expectThrow: true);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(resolverRef.IsAlive, Is.False);
        GC.KeepAlive(gatherDependencies);
    }

    [Test]
    public async Task BindSubContainer_CustomDisposeAcrossParentAndSubContainer_PreservesReverseOrder()
    {
        var events = new List<string>();
        var parentConsumer = Substitute.For<IDisposable>();
        parentConsumer.When(x => x.Dispose()).Do(_ => events.Add("ParentConsumer.Dispose"));
        var subInnerDisposable = Substitute.For<IDisposable>();
        subInnerDisposable.When(x => x.Dispose()).Do(_ => events.Add("SubInner.Dispose"));

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IParentService>()
                .FromInstance(new ParentService())
                .Dispose(_ => events.Add("ParentDep.customDispose"));

            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.Bind<IFoo>()
                    .FromInstance(new ChildFoo())
                    .Dispose(_ => events.Add("SubCustom.customDispose"));

                sub.Bind<IDisposable>()
                    .FromMethod(c =>
                    {
                        _ = c.Resolve<IFoo>();
                        return subInnerDisposable;
                    })
                    .DependsOn(d => d.ConstructorDependency<IFoo>());

                sub.Bind<ChildDependingOnParent>()
                    .FromMethod(c =>
                    {
                        _ = c.Resolve<IDisposable>();
                        return new ChildDependingOnParent(c.Resolve<IParentService>());
                    })
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<IDisposable>();
                        d.ConstructorDependency<IParentService>();
                    });
            });

            b.Bind<object>()
                .FromMethod(c =>
                {
                    _ = c.Resolve<ChildDependingOnParent>();
                    return parentConsumer;
                })
                .DependsOn(d => d.ConstructorDependency<ChildDependingOnParent>());
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[]
        {
            "ParentConsumer.Dispose",
            "SubInner.Dispose",
            "SubCustom.customDispose",
            "ParentDep.customDispose",
        }));
    }

    [Test]
    public void BindSubContainer_WhenInnerCreateThrows_InvokesInnerCustomDisposers()
    {
        var events = new List<string>();

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.Bind<IFoo>()
                    .FromInstance(new ChildFoo())
                    .Dispose(_ => events.Add("SubInner.customSync"))
                    .DisposeAsync(_ =>
                    {
                        events.Add("SubInner.customAsync");
                        return default;
                    });

                sub.Bind<ChildDependingOnParent>()
                    .FromMethodAsync(async (c, ct) =>
                    {
                        _ = c.Resolve<IFoo>();
                        await Task.Yield();
                        throw new InvalidOperationException("sub create boom");
                    })
                    .DependsOn(d => d.ConstructorDependency<IFoo>());
            });
        });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(ex!.Message, Is.EqualTo("sub create boom"));
        Assert.That(events, Is.EqualTo(new[] { "SubInner.customAsync", "SubInner.customSync" }));
    }

    private struct PrimarySubKey { }
    private struct SecondarySubKey { }

    private sealed class KeyedSubConfig
    {
        public string Value { get; init; } = "";
    }

    [Test]
    public async Task BindSubContainerKeyed_MultipleKeysGatherDependenciesAndDisposeOrder()
    {
        var events = new List<string>();
        var parentService = new ParentService();
        var primaryCfg = new KeyedSubConfig { Value = "PrimaryCfg" };
        var secondaryCfg = new KeyedSubConfig { Value = "SecondaryCfg" };
        var parentDep = Substitute.For<IParentService, IAsyncDisposable>();
        ((IAsyncDisposable)parentDep).DisposeAsync().Returns(_ =>
        {
            events.Add("parentDep.Dispose");
            return default;
        });

        void InstallChild(DiContainerBindings sub)
        {
            sub.Bind<ChildDependingOnParent>()
                .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()))
                .DependsOn(d => d.ConstructorDependency<IParentService>());
        }

        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.BindKeyed<KeyedSubConfig, PrimarySubKey>().FromInstance(primaryCfg);
            b.BindKeyed<KeyedSubConfig, SecondarySubKey>().FromInstance(secondaryCfg);

            b.BindSubContainerKeyed<ChildDependingOnParent, PrimarySubKey>(sub =>
            {
                Assert.That(sub.ResolveInstanceKeyed<KeyedSubConfig, PrimarySubKey>().Value, Is.EqualTo("PrimaryCfg"));
                sub.QueueAsyncDispose(() =>
                {
                    events.Add("primarySub.Dispose");
                    return default;
                });
                InstallChild(sub);
            });

            b.BindSubContainerKeyed<ChildDependingOnParent, SecondarySubKey>(sub =>
            {
                Assert.That(sub.ResolveInstanceKeyed<KeyedSubConfig, SecondarySubKey>().Value, Is.EqualTo("SecondaryCfg"));
                sub.QueueAsyncDispose(() =>
                {
                    events.Add("secondarySub.Dispose");
                    return default;
                });
                InstallChild(sub);
            });

            // Bound AFTER BindSubContainerKeyed: GatherDependencies must wire ordering before both subcontainers
            b.Bind<IParentService>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                events.Add("parentDep.Create");
                return parentDep;
            });
        }).Build(CancellationToken.None))
        {
            Assert.That(container.WouldResolve<ChildDependingOnParent>(), Is.False);
            var primary = container.ResolveKeyed<ChildDependingOnParent, PrimarySubKey>();
            var secondary = container.ResolveKeyed<ChildDependingOnParent, SecondarySubKey>();
            Assert.That(primary, Is.Not.SameAs(secondary));
            Assert.That(primary.ParentService, Is.SameAs(parentDep));
            Assert.That(secondary.ParentService, Is.SameAs(parentDep));
        }

        Assert.That(events[0], Is.EqualTo("parentDep.Create"));
        Assert.That(events[^1], Is.EqualTo("parentDep.Dispose"));
        Assert.That(events, Contains.Item("primarySub.Dispose"));
        Assert.That(events, Contains.Item("secondarySub.Dispose"));
    }

    [Test]
    public async Task BindSubContainerKeyed_FailureCleanupAndUnbindKeyed()
    {
        var subDisposable = Substitute.For<IAsyncDisposable>();
        var queueDispose = Substitute.For<Action>();
        CancellationToken subCt = default;

        var failingBindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainerKeyed<ChildDependingOnParent, PrimarySubKey>(sub =>
            {
                sub.QueueDispose(queueDispose);
                sub.Bind<IAsyncDisposable>().FromMethod(c =>
                {
                    subCt = c.CancellationToken;
                    return subDisposable;
                });
            });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await failingBindings.Build(CancellationToken.None));
        Assert.That(subCt.IsCancellationRequested, Is.True);
        await subDisposable.Received(1).DisposeAsync();
        queueDispose.Received(1).Invoke();

        var factoryInvoked = false;
        await using var unboundContainer = await new DiContainerBindings().Install(b =>
        {
            b.BindSubContainerKeyed<ChildDependingOnParent, PrimarySubKey>(sub =>
            {
                sub.Bind<ChildDependingOnParent>().FromMethod(_ =>
                {
                    factoryInvoked = true;
                    throw new InvalidOperationException("Should not run");
                });
            });
            b.UnbindKeyed<ChildDependingOnParent, PrimarySubKey>();
        }).Build(CancellationToken.None);

        Assert.That(factoryInvoked, Is.False);
        Assert.That(unboundContainer.WouldResolveKeyed<ChildDependingOnParent, PrimarySubKey>(), Is.False);
    }

    [Test]
    public async Task BindIsolatedSubContainerKeyed_IsolatesParentAndKeyedConfigsAndCleansUp()
    {
        var cfg = new KeyedSubConfig { Value = "ParentKeyedCfg" };
        var root1 = new AsyncDisposableResource();
        var root2 = new AsyncDisposableResource();

        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IParentService>().FromInstance(new ParentService());
            b.BindKeyed<KeyedSubConfig, PrimarySubKey>().FromInstance(cfg);
            b.BindKeyed<IParentService, PrimarySubKey>().FromInstance(new ParentService());

            b.BindIsolatedSubContainerKeyed<AsyncDisposableResource, PrimarySubKey>(sub =>
            {
                Assert.That(sub.TryResolveInstanceKeyed<KeyedSubConfig, PrimarySubKey>(out _), Is.False);
                Assert.That(sub.ResolveInstanceKeyedNullable<KeyedSubConfig, PrimarySubKey>(), Is.Null);
                sub.Bind<AsyncDisposableResource>().FromInstance(root1);
                sub.QueueInitialize(c =>
                {
                    Assert.That(c.WouldResolve<IParentService>(), Is.False);
                    Assert.That(c.WouldResolveKeyed<IParentService, PrimarySubKey>(), Is.False);
                });
            });

            b.BindIsolatedSubContainerKeyed<AsyncDisposableResource, SecondarySubKey>(sub =>
            {
                sub.Bind<AsyncDisposableResource>().FromInstance(root2);
            });
        }).Build(CancellationToken.None))
        {
            Assert.That(container.WouldResolve<AsyncDisposableResource>(), Is.False);
            Assert.That(container.ResolveKeyed<AsyncDisposableResource, PrimarySubKey>(), Is.SameAs(root1));
            Assert.That(container.ResolveKeyed<AsyncDisposableResource, SecondarySubKey>(), Is.SameAs(root2));
        }

        Assert.That(root1.DisposeAsyncCount, Is.EqualTo(1));
        Assert.That(root2.DisposeAsyncCount, Is.EqualTo(1));

        var failedDisposable = Substitute.For<IAsyncDisposable>();
        var failingBindings = new DiContainerBindings().Install(b =>
        {
            b.BindIsolatedSubContainerKeyed<ChildDependingOnParent, PrimarySubKey>(sub =>
            {
                sub.Bind<IAsyncDisposable>().FromInstance(failedDisposable);
            });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await failingBindings.Build(CancellationToken.None));
        await failedDisposable.Received(1).DisposeAsync();
    }
}
