using NSubstitute;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests;

public class TestDiContainerBindings
{
    private interface IInterface1;
    private interface IInterface2;
    private interface IInterface3;
    private interface IInterface4;

    private class Type : IInterface1, IInterface2;

    private sealed class MultiInterfaceService : IInterface1, IInterface2, IInterface3, IInterface4, IAsyncDisposable
    {
        public int InjectCount { get; set; }
        public int InitializeCount { get; set; }
        public int DisposeAsyncCount { get; private set; }

        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return default;
        }
    }
    
    [Test]
    public async Task TestBindingReturnsInstanceAndCallsOnlyOnce()
    {
        int counter = 0;
        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, IInterface2, Type>()
                .FromMethod(c =>
                {
                    counter++;
                    return new Type();
                })
                .Inject(((o, c) => counter++))
                .Initialize((o) => counter++);
        }).Build(CancellationToken.None);

        var instance1 = container.Resolve<IInterface1>();
        var instance2 = container.Resolve<IInterface2>();

        Assert.That(counter, Is.EqualTo(3));
        Assert.That(instance1, Is.EqualTo(instance2));
    }

    [Test]
    public async Task TestBindAll_AllOverloads_ResolveSameInstanceAcrossConcreteAndApparentsWithSingleLifecycle()
    {
        async Task VerifyBindAll(Func<DiContainerBindings, Binding<MultiInterfaceService>> bindFunc, Func<IDiContainer, object[]> resolveApparents)
        {
            int createCount = 0;
            MultiInterfaceService instance;

            await using (var container = await new DiContainerBindings().Install(b =>
            {
                bindFunc(b)
                    .FromMethod(_ =>
                    {
                        createCount++;
                        return new MultiInterfaceService();
                    })
                    .Inject((o, _) => o.InjectCount++)
                    .Initialize(o => o.InitializeCount++);
            }).Build(CancellationToken.None))
            {
                instance = container.Resolve<MultiInterfaceService>();
                foreach (var apparent in resolveApparents(container))
                {
                    Assert.That(apparent, Is.SameAs(instance));
                }

                Assert.That(createCount, Is.EqualTo(1));
                Assert.That(instance.InjectCount, Is.EqualTo(1));
                Assert.That(instance.InitializeCount, Is.EqualTo(1));
                Assert.That(instance.DisposeAsyncCount, Is.EqualTo(0));
            }

            Assert.That(instance.DisposeAsyncCount, Is.EqualTo(1));
        }

        await VerifyBindAll(
            b => b.BindAll<IInterface1, MultiInterfaceService>(),
            c => [c.Resolve<IInterface1>()]);

        await VerifyBindAll(
            b => b.BindAll<IInterface1, IInterface2, MultiInterfaceService>(),
            c => [c.Resolve<IInterface1>(), c.Resolve<IInterface2>()]);

        await VerifyBindAll(
            b => b.BindAll<IInterface1, IInterface2, IInterface3, MultiInterfaceService>(),
            c => [c.Resolve<IInterface1>(), c.Resolve<IInterface2>(), c.Resolve<IInterface3>()]);

        await VerifyBindAll(
            b => b.BindAll<IInterface1, IInterface2, IInterface3, IInterface4, MultiInterfaceService>(),
            c => [c.Resolve<IInterface1>(), c.Resolve<IInterface2>(), c.Resolve<IInterface3>(), c.Resolve<IInterface4>()]);
    }

    [Test]
    public async Task TestBindAll_DoesNotCrossWireWithOtherBindingsAndSupportsResolveAll()
    {
        var multi = new MultiInterfaceService();
        var other = new Other();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.BindAll<IInterface1, IInterface2, MultiInterfaceService>().FromInstance(multi);
            b.Bind<IInterface2, Other>().FromInstance(other);
        }).Build(CancellationToken.None);

        Assert.That(container.Resolve<MultiInterfaceService>(), Is.SameAs(multi));
        Assert.That(container.ResolveAll<MultiInterfaceService>(), Is.EqualTo(new[] { multi }));
        Assert.That(container.ResolveAll<IInterface1>(), Is.EqualTo(new IInterface1[] { multi }));
        Assert.That(container.ResolveAll<IInterface2>(), Is.EqualTo(new IInterface2[] { multi, other }));
    }
    
    [Test]
    public async Task TestUnbind()
    {
        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
            b.Unbind<string>();
        }).Build(CancellationToken.None);

        var resolved = container.ResolveNullable<string>();
        Assert.That(resolved, Is.Null);
    }
    
    [Test]
    public async Task TestQueueDispose()
    {
        var action = Substitute.For<Action>();

        var container = await new DiContainerBindings()
            .Install(b => b.QueueDispose(action))
            .Build(CancellationToken.None);

        action.DidNotReceive().Invoke();

        await container.DisposeAsync();

        action.Received(1).Invoke();
    }

    [Test]
    public async Task TestQueueAsyncDispose_FuncAndIAsyncDisposableAndIDisposableOnBindings()
    {
        var events = new List<string>();
        var syncDisposable = Substitute.For<IDisposable>();
        syncDisposable.When(x => x.Dispose()).Do(_ => events.Add("sync_disposable"));

        var asyncDisposable = Substitute.For<IAsyncDisposable>();
        asyncDisposable.DisposeAsync().Returns(_ => new ValueTask(RecordAsyncDispose()));

        async Task RecordAsyncDispose()
        {
            await Task.Yield();
            events.Add("async_disposable");
        }

        var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.QueueDispose(syncDisposable);
                b.QueueAsyncDispose(asyncDisposable);
                b.QueueAsyncDispose(async () =>
                {
                    await Task.Yield();
                    events.Add("async_func");
                });
            })
            .Build(CancellationToken.None);

        Assert.That(events, Is.Empty);

        await container.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[] { "async_func", "async_disposable", "sync_disposable" }));
    }
    
    [Test]
    public async Task TestQueueDisposeDisposable()
    {
        var disposable = Substitute.For<IDisposable>();

        var container = await new DiContainerBindings()
            .Install(b => b.QueueDispose(disposable))
            .Build(CancellationToken.None);

        disposable.DidNotReceive().Dispose();

        await container.DisposeAsync();

        disposable.Received(1).Dispose();
    }

    [Test]
    public async Task TestQueueInject()
    {
        var injectionDelegate = Substitute.For<ContainerDelegate>();

        await using var container = await new DiContainerBindings()
            .Install(b => b.QueueInject(injectionDelegate))
            .Build(CancellationToken.None);

        injectionDelegate.Received(1).Invoke(Arg.Is<IDiContainer>(container));
    }

    [Test]
    public async Task TestQueueInitialize()
    {
        var initializationDelegate = Substitute.For<ContainerDelegate>();

        await using var container = await new DiContainerBindings()
            .Install(b => b.QueueInitialize(initializationDelegate))
            .Build(CancellationToken.None);

        initializationDelegate.Received(1).Invoke(Arg.Is<IDiContainer>(container));
    }
    
    [Test]
    public async Task TestQueueInitializeAsync()
    {
        var initializationDelegate = Substitute.For<AsyncContainerDelegate>();

        await using var container = await new DiContainerBindings()
            .Install(b => b.QueueInitializeAsync(initializationDelegate))
            .Build(CancellationToken.None);

        await initializationDelegate.Received(1).Invoke(Arg.Is<IDiContainer>(container), Arg.Any<CancellationToken>());
    }
    
    [Test]
    public async Task TestQueueStartup()
    {
        var startupDelegate = Substitute.For<ContainerDelegate>();

        await using var container = await new DiContainerBindings()
            .Install(b => b.QueueStartup(startupDelegate))
            .Build(CancellationToken.None);

        startupDelegate.Received(1).Invoke(Arg.Is<IDiContainer>(container));
    }

    [Test]
    public async Task TestBuildReturnTypeIsValueTaskOfIDiContainer()
    {
        var returnType = typeof(DiContainerBindings).GetMethod(nameof(DiContainerBindings.Build))!.ReturnType;
        Assert.That(returnType, Is.EqualTo(typeof(ValueTask<IDiContainer>)));

        IDiContainer container = await new DiContainerBindings()
            .Install(b => b.Bind<string>().FromInstance("ok"))
            .Build(CancellationToken.None);

        Assert.That(container.Resolve<string>(), Is.EqualTo("ok"));
        await container.DisposeAsync();
    }

    [Test]
    public async Task TestQueueStartupAsync_DelegateAndGeneric_AwaitCompletionAndPassCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        var item = new NumberedItem(42);
        var events = new List<string>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken delegateCt = default;
        CancellationToken genericCt = default;
        NumberedItem? resolvedInStartup = null;

        var bindings = new DiContainerBindings().WithCancellationTokenSource(cts);
        var chained = bindings
            .Install(b =>
            {
                b.Bind<NumberedItem>().FromInstance(item);
                b.QueueStartupAsync(async (c, ct) =>
                {
                    delegateCt = ct;
                    events.Add("delegate_start");
                    started.SetResult();
                    await gate.Task;
                    events.Add("delegate_end");
                    Assert.That(c.Resolve<NumberedItem>(), Is.SameAs(item));
                });
            })
            .QueueStartupAsync<NumberedItem>(async (resolved, ct) =>
            {
                resolvedInStartup = resolved;
                genericCt = ct;
                await Task.Yield();
                events.Add("generic_async");
            });

        Assert.That(chained, Is.SameAs(bindings));

        var buildTask = bindings.Build(CancellationToken.None).AsTask();
        await started.Task;
        Assert.That(buildTask.IsCompleted, Is.False);

        gate.SetResult();
        await using var container = await buildTask;

        Assert.That(resolvedInStartup, Is.SameAs(item));
        Assert.That(delegateCt, Is.EqualTo(cts.Token));
        Assert.That(genericCt, Is.EqualTo(cts.Token));
        Assert.That(events, Is.EqualTo(new[] { "delegate_start", "delegate_end", "generic_async" }));
    }

    [Test]
    public void TestQueueStartupAsync_Generic_WhenUnbound_ThrowsAndRollsBack()
    {
        var disposed = false;
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(() => disposed = true);
            b.QueueStartupAsync<NumberedItem>((_, _) => Task.CompletedTask);
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(disposed, Is.True);
    }
    
    [Test]
    public async Task TestQueueOrder()
    {
        var injectionDelegate = Substitute.For<ContainerDelegate>();
        var initializationDelegate = Substitute.For<ContainerDelegate>();
        var startupDelegate = Substitute.For<ContainerDelegate>();
        var disposeDelegate = Substitute.For<Action>();

        var container = await new DiContainerBindings()
            .Install(b =>
            {
                b.QueueInject(injectionDelegate);
                b.QueueInitialize(initializationDelegate);
                b.QueueStartup(startupDelegate);
                b.QueueDispose(disposeDelegate);
            })
            .Build(CancellationToken.None);
        
        await container.DisposeAsync();
        
        Received.InOrder(() =>
        {
            injectionDelegate.Invoke(Arg.Is<IDiContainer>(container));
            initializationDelegate.Invoke(Arg.Is<IDiContainer>(container));
            startupDelegate.Invoke(Arg.Is<IDiContainer>(container));
            disposeDelegate.Invoke();
        });
    }

    private class Other : IInterface2;

    [Test]
    public async Task TestMultipleApparentTypesDoesNotCrossWireBindings()
    {
        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, IInterface2, Type>().FromMethod(_ => new Type());
            b.Bind<IInterface2, Other>().FromMethod(_ => new Other());
        }).Build(CancellationToken.None);

        var resolutions1 = container.ResolveAll<IInterface1>();
        var resolutions2 = container.ResolveAll<IInterface2>();

        Assert.That(resolutions1.Count, Is.EqualTo(1));
        Assert.That(resolutions1[0], Is.TypeOf<Type>());
        
        Assert.That(resolutions2.Count, Is.EqualTo(2));
        Assert.That(resolutions2[0], Is.TypeOf<Type>());
        Assert.That(resolutions2[1], Is.TypeOf<Other>());
    }

    private static List<Binding> GetContainerBindings(IDiContainer container)
    {
        var field = typeof(DiContainer).GetField("bindings", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (List<Binding>)field.GetValue(container)!;
    }

    [Test]
    public async Task TestContainerBindingsCapacityOnUnbindAll()
    {
        var bindings = new DiContainerBindings();
        bindings.Bind<object>().FromInstance(new object());
        bindings.Unbind<string>();
        bindings.Unbind<object>();

        await using var container = await bindings.Build(CancellationToken.None);
        var containerBindings = GetContainerBindings(container);
        Assert.That(containerBindings.Count, Is.EqualTo(0));
        Assert.That(containerBindings.Capacity, Is.EqualTo(0));
    }

    [Test]
    public async Task TestContainerBindingsCapacityOnSingleTypeRebind()
    {
        int countDuringBuild = -1;
        int capacityDuringBuild = -1;

        var bindings = new DiContainerBindings();
        bindings.Bind<string>().FromInstance("1");
        bindings.Rebind<string>().FromInstance("2");
        bindings.QueueStartup(c =>
        {
            var duringBuild = GetContainerBindings(c);
            countDuringBuild = duringBuild.Count;
            capacityDuringBuild = duringBuild.Capacity;
        });

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(countDuringBuild, Is.EqualTo(1));
        Assert.That(capacityDuringBuild, Is.EqualTo(1));
        var containerBindings = GetContainerBindings(container);
        Assert.That(containerBindings.Count, Is.EqualTo(0));
        Assert.That(containerBindings.Capacity, Is.EqualTo(0));
        Assert.That(container.Resolve<string>(), Is.EqualTo("2"));
    }

    [Test]
    public async Task TestContainerBindingsCountWithMultiApparentAndChainedUnbind()
    {
        int countDuringBuild = -1;
        int capacityDuringBuild = -1;

        var bindings = new DiContainerBindings();
        bindings.Bind<IInterface1, IInterface2, Type>().FromMethod(_ => new Type());
        bindings.Bind<IInterface2, Other>().FromMethod(_ => new Other());
        bindings.Unbind<IInterface2>();
        bindings.QueueStartup(c =>
        {
            var duringBuild = GetContainerBindings(c);
            countDuringBuild = duringBuild.Count;
            capacityDuringBuild = duringBuild.Capacity;
        });

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(countDuringBuild, Is.EqualTo(1));
        Assert.That(capacityDuringBuild, Is.EqualTo(1));
        var containerBindings = GetContainerBindings(container);
        Assert.That(containerBindings.Count, Is.EqualTo(0));
        Assert.That(containerBindings.Capacity, Is.EqualTo(0));
    }

    private sealed class NumberedItem : IInterface1, IAsyncDisposable
    {
        public int Id { get; }
        public bool Initialized { get; private set; }
        public bool Disposed { get; private set; }

        public NumberedItem(int id) => Id = id;

        public Task InitializeAsync(CancellationToken ct)
        {
            Initialized = true;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(100)]
    [TestCase(1000)]
    public async Task TestMultipleBindingsForSameApparentTypePreservesOrderAndLifecycle(int count)
    {
        var items = new NumberedItem[count];

        var container = await new DiContainerBindings().Install(b =>
        {
            for (int i = 0; i < count; i++)
            {
                var item = new NumberedItem(i);
                items[i] = item;
                b.Bind<IInterface1, NumberedItem>()
                    .FromInstance(item)
                    .InitializeAsync((o, ct) => o.InitializeAsync(ct));
            }
        }).Build(CancellationToken.None);

        var first = container.Resolve<IInterface1>();
        var all = container.ResolveAll<IInterface1>();

        Assert.That(first, Is.SameAs(items[0]));
        Assert.That(all, Has.Count.EqualTo(count));
        for (int i = 0; i < count; i++)
        {
            Assert.That(all[i], Is.SameAs(items[i]));
            Assert.That(items[i].Initialized, Is.True);
        }

        await container.DisposeAsync();

        for (int i = 0; i < count; i++)
        {
            Assert.That(items[i].Disposed, Is.True);
        }
    }

    [Test]
    public async Task TestUnbindAndRebindWithChainedBindings()
    {
        await using var container1 = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(1));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(2));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(3));
            b.Unbind<IInterface1>();
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(4));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(5));
        }).Build(CancellationToken.None);

        Assert.That(((NumberedItem)container1.Resolve<IInterface1>()).Id, Is.EqualTo(4));
        var all1 = container1.ResolveAll<IInterface1>();
        Assert.That(all1, Has.Count.EqualTo(2));
        Assert.That(((NumberedItem)all1[0]).Id, Is.EqualTo(4));
        Assert.That(((NumberedItem)all1[1]).Id, Is.EqualTo(5));

        await using var container2 = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(1));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(2));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(3));
            b.Rebind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(99));
        }).Build(CancellationToken.None);

        Assert.That(((NumberedItem)container2.Resolve<IInterface1>()).Id, Is.EqualTo(99));
        var all2 = container2.ResolveAll<IInterface1>();
        Assert.That(all2, Has.Count.EqualTo(1));
        Assert.That(((NumberedItem)all2[0]).Id, Is.EqualTo(99));
    }

    [Test]
    public async Task TestRebind_SingleConcrete_ReplacesExistingWithoutInvokingOldAndWorksWhenUnbound()
    {
        int oldCreated = 0;
        int oldDisposed = 0;
        var replacement = new NumberedItem(2);
        var fresh = new Type();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<NumberedItem>()
                .FromMethod(_ =>
                {
                    oldCreated++;
                    return new NumberedItem(1);
                })
                .Dispose(_ => oldDisposed++);
            b.Rebind<NumberedItem>().FromInstance(replacement);
            b.Rebind<Type>().FromInstance(fresh);
        }).Build(CancellationToken.None);

        Assert.That(oldCreated, Is.EqualTo(0));
        Assert.That(container.Resolve<NumberedItem>(), Is.SameAs(replacement));
        Assert.That(container.ResolveAll<NumberedItem>(), Is.EqualTo(new[] { replacement }));
        Assert.That(container.Resolve<Type>(), Is.SameAs(fresh));

        await container.DisposeAsync();
        Assert.That(oldDisposed, Is.EqualTo(0));
    }

    [Test]
    public async Task TestRebind_MultiApparentOverloads_ReplaceAllApparentTypesAndShareSingleInstance()
    {
        async Task VerifyRebind(
            Func<DiContainerBindings, Action> setupInitialWithOldCounter,
            Func<DiContainerBindings, Binding<MultiInterfaceService>> rebindFunc,
            Func<IDiContainer, object[]> resolveApparents)
        {
            int newCreated = 0;
            Action assertOldNeverCalled = null!;

            await using var container = await new DiContainerBindings().Install(b =>
            {
                assertOldNeverCalled = setupInitialWithOldCounter(b);
                rebindFunc(b).FromMethod(_ =>
                {
                    newCreated++;
                    return new MultiInterfaceService();
                });
            }).Build(CancellationToken.None);

            assertOldNeverCalled();
            Assert.That(newCreated, Is.EqualTo(1));

            var resolved = resolveApparents(container);
            var expected = resolved[0];
            foreach (var item in resolved)
            {
                Assert.That(item, Is.SameAs(expected));
            }
        }

        // 2 apparent types (with chained + single prior bindings)
        await VerifyRebind(
            b =>
            {
                int oldCreated = 0;
                b.Bind<IInterface1, Type>().FromMethod(_ => { oldCreated++; return new Type(); });
                b.Bind<IInterface1, Type>().FromMethod(_ => { oldCreated++; return new Type(); });
                b.Bind<IInterface2, Other>().FromMethod(_ => { oldCreated++; return new Other(); });
                return () => Assert.That(oldCreated, Is.EqualTo(0));
            },
            b => b.Rebind<IInterface1, IInterface2, MultiInterfaceService>(),
            c =>
            {
                Assert.That(c.ResolveAll<IInterface1>(), Has.Count.EqualTo(1));
                Assert.That(c.ResolveAll<IInterface2>(), Has.Count.EqualTo(1));
                return [c.Resolve<IInterface1>(), c.Resolve<IInterface2>()];
            });

        // 3 apparent types (mix of bound and previously unbound)
        await VerifyRebind(
            b =>
            {
                int oldCreated = 0;
                b.Bind<IInterface1, MultiInterfaceService>().FromMethod(_ => { oldCreated++; return new MultiInterfaceService(); });
                b.Bind<IInterface3, MultiInterfaceService>().FromMethod(_ => { oldCreated++; return new MultiInterfaceService(); });
                return () => Assert.That(oldCreated, Is.EqualTo(0));
            },
            b => b.Rebind<IInterface1, IInterface2, IInterface3, MultiInterfaceService>(),
            c =>
            {
                Assert.That(c.ResolveAll<IInterface1>(), Has.Count.EqualTo(1));
                Assert.That(c.ResolveAll<IInterface2>(), Has.Count.EqualTo(1));
                Assert.That(c.ResolveAll<IInterface3>(), Has.Count.EqualTo(1));
                return [c.Resolve<IInterface1>(), c.Resolve<IInterface2>(), c.Resolve<IInterface3>()];
            });

        // 4 apparent types
        await VerifyRebind(
            b =>
            {
                int oldCreated = 0;
                b.Bind<IInterface1, MultiInterfaceService>().FromMethod(_ => { oldCreated++; return new MultiInterfaceService(); });
                b.Bind<IInterface2, MultiInterfaceService>().FromMethod(_ => { oldCreated++; return new MultiInterfaceService(); });
                b.Bind<IInterface3, MultiInterfaceService>().FromMethod(_ => { oldCreated++; return new MultiInterfaceService(); });
                b.Bind<IInterface4, MultiInterfaceService>().FromMethod(_ => { oldCreated++; return new MultiInterfaceService(); });
                return () => Assert.That(oldCreated, Is.EqualTo(0));
            },
            b => b.Rebind<IInterface1, IInterface2, IInterface3, IInterface4, MultiInterfaceService>(),
            c =>
            {
                Assert.That(c.ResolveAll<IInterface1>(), Has.Count.EqualTo(1));
                Assert.That(c.ResolveAll<IInterface2>(), Has.Count.EqualTo(1));
                Assert.That(c.ResolveAll<IInterface3>(), Has.Count.EqualTo(1));
                Assert.That(c.ResolveAll<IInterface4>(), Has.Count.EqualTo(1));
                return [c.Resolve<IInterface1>(), c.Resolve<IInterface2>(), c.Resolve<IInterface3>(), c.Resolve<IInterface4>()];
            });
    }

    [Test]
    public async Task TestRebind_PartialApparent_LeavesUnreboundApparentUntouched()
    {
        var original = new Type();
        var replacement = new MultiInterfaceService();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, IInterface2, Type>().FromInstance(original);
            b.Rebind<IInterface1, MultiInterfaceService>().FromInstance(replacement);
        }).Build(CancellationToken.None);

        Assert.That(container.Resolve<IInterface1>(), Is.SameAs(replacement));
        Assert.That(container.Resolve<IInterface2>(), Is.SameAs(original));
    }

    [Test]
    public async Task TestBindingsCapacityEdgeCases()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiContainerBindings(bindingsCapacity: -1));

        await using var empty = await new DiContainerBindings(bindingsCapacity: 0).Build(CancellationToken.None);
        Assert.That(empty.WouldResolve<NumberedItem>(), Is.False);

        var item1 = new NumberedItem(1);
        var item2 = new NumberedItem(2);
        await using var grownFromZero = await new DiContainerBindings(bindingsCapacity: 0).Install(b =>
        {
            b.Bind<NumberedItem>().FromInstance(item1);
            b.Bind<NumberedItem>().FromInstance(item2);
            b.Bind<string>().FromInstance("ok");
        }).Build(CancellationToken.None);
        Assert.That(grownFromZero.ResolveAll<NumberedItem>(), Is.EqualTo(new[] { item1, item2 }));
        Assert.That(grownFromZero.Resolve<string>(), Is.EqualTo("ok"));

        var p0 = new Pair<S0, S0>(10);
        var p1 = new Pair<S0, S1>(25);
        var p2 = new Pair<S0, S2>(3);
        var p3 = new Pair<S0, S3>(1);
        await using var grownFromOne = await new DiContainerBindings(bindingsCapacity: 1).Install(b =>
        {
            b.Bind<Pair<S0, S0>>().FromInstance(p0);
            b.Bind<string>().FromInstance("a");
            b.Bind<Pair<S0, S1>>().FromInstance(p1);
            b.Bind<Pair<S0, S2>>().FromInstance(p2);
            b.Bind<Pair<S0, S3>>().FromInstance(p3);
        }).Build(CancellationToken.None);
        Assert.That(grownFromOne.Resolve<Pair<S0, S0>>(), Is.SameAs(p0));
        Assert.That(grownFromOne.Resolve<string>(), Is.EqualTo("a"));
        Assert.That(grownFromOne.Resolve<Pair<S0, S1>>(), Is.SameAs(p1));
        Assert.That(grownFromOne.Resolve<Pair<S0, S2>>(), Is.SameAs(p2));
        Assert.That(grownFromOne.Resolve<Pair<S0, S3>>(), Is.SameAs(p3));
    }

    [Test]
    public void TestResolveInstanceWithMultipleBindingsReturnsFirstAndRespectsUnbind()
    {
        var first = new NumberedItem(10);
        var second = new NumberedItem(20);
        var bindings = new DiContainerBindings();
        bindings.Bind<NumberedItem>().FromInstance(first);
        bindings.Bind<NumberedItem>().FromInstance(second);

        Assert.That(bindings.ResolveInstance<NumberedItem>(), Is.SameAs(first));

        bindings.Unbind<NumberedItem>();
        Assert.That(bindings.TryResolveInstance<NumberedItem>(out _), Is.False);
    }

    private struct S0; private struct S1; private struct S2; private struct S3;
    private struct S4; private struct S5; private struct S6; private struct S7;
    private struct S8; private struct S9; private struct S10; private struct S11;
    private struct S12; private struct S13; private struct S14; private struct S15;

    private sealed class Pair<T1, T2>
    {
        public int Value { get; }
        public Pair(int value) => Value = value;
    }

    private interface IPairVisitor
    {
        void Visit<T1, T2>(int id);
    }

    private static void VisitRow<T1>(int rowIndex, IPairVisitor visitor)
    {
        int b = rowIndex * 16;
        visitor.Visit<T1, S0>(b + 0); visitor.Visit<T1, S1>(b + 1);
        visitor.Visit<T1, S2>(b + 2); visitor.Visit<T1, S3>(b + 3);
        visitor.Visit<T1, S4>(b + 4); visitor.Visit<T1, S5>(b + 5);
        visitor.Visit<T1, S6>(b + 6); visitor.Visit<T1, S7>(b + 7);
        visitor.Visit<T1, S8>(b + 8); visitor.Visit<T1, S9>(b + 9);
        visitor.Visit<T1, S10>(b + 10); visitor.Visit<T1, S11>(b + 11);
        visitor.Visit<T1, S12>(b + 12); visitor.Visit<T1, S13>(b + 13);
        visitor.Visit<T1, S14>(b + 14); visitor.Visit<T1, S15>(b + 15);
    }

    private static void VisitAll256Pairs(IPairVisitor visitor)
    {
        VisitRow<S0>(0, visitor); VisitRow<S1>(1, visitor);
        VisitRow<S2>(2, visitor); VisitRow<S3>(3, visitor);
        VisitRow<S4>(4, visitor); VisitRow<S5>(5, visitor);
        VisitRow<S6>(6, visitor); VisitRow<S7>(7, visitor);
        VisitRow<S8>(8, visitor); VisitRow<S9>(9, visitor);
        VisitRow<S10>(10, visitor); VisitRow<S11>(11, visitor);
        VisitRow<S12>(12, visitor); VisitRow<S13>(13, visitor);
        VisitRow<S14>(14, visitor); VisitRow<S15>(15, visitor);
    }

    private sealed class StressBindVisitor(DiContainerBindings bindings) : IPairVisitor
    {
        public void Visit<T1, T2>(int id)
        {
            bindings.Bind<Pair<T1, T2>>().FromInstance(new Pair<T1, T2>(id));
            if (id % 10 == 0)
            {
                bindings.Bind<Pair<T1, T2>>().FromInstance(new Pair<T1, T2>(id + 1000));
            }
        }
    }

    private sealed class StressMutateVisitor(DiContainerBindings bindings) : IPairVisitor
    {
        public void Visit<T1, T2>(int id)
        {
            if (id % 2 == 1)
            {
                bindings.Unbind<Pair<T1, T2>>();
                if (id % 8 == 1)
                {
                    bindings.Bind<Pair<T1, T2>>().FromInstance(new Pair<T1, T2>(id + 2000));
                }
            }
        }
    }

    private sealed class StressVerifyVisitor(IDiContainer container) : IPairVisitor
    {
        public void Visit<T1, T2>(int id)
        {
            if (id % 2 == 1 && id % 8 != 1)
            {
                Assert.That(container.WouldResolve<Pair<T1, T2>>(), Is.False);
                Assert.That(container.ResolveAll<Pair<T1, T2>>(), Is.Empty);
                return;
            }

            var expectedFirst = id % 2 == 1 ? id + 2000 : id;
            Assert.That(container.WouldResolve<Pair<T1, T2>>(), Is.True);
            Assert.That(container.Resolve<Pair<T1, T2>>().Value, Is.EqualTo(expectedFirst));

            var all = container.ResolveAll<Pair<T1, T2>>();
            if (id % 2 == 0 && id % 10 == 0)
            {
                Assert.That(all, Has.Count.EqualTo(2));
                Assert.That(all[0].Value, Is.EqualTo(id));
                Assert.That(all[1].Value, Is.EqualTo(id + 1000));
            }
            else
            {
                Assert.That(all, Has.Count.EqualTo(1));
                Assert.That(all[0].Value, Is.EqualTo(expectedFirst));
            }
        }
    }

    [Test]
    public async Task TestManyDistinctTypesWithResizesCollisionsAndRemovals()
    {
        var bindings = new DiContainerBindings();
        VisitAll256Pairs(new StressBindVisitor(bindings));
        VisitAll256Pairs(new StressMutateVisitor(bindings));

        await using var container = await bindings.Build(CancellationToken.None);
        VisitAll256Pairs(new StressVerifyVisitor(container));
    }

    [Test]
    public void TestBindingFieldsAreInternal()
    {
        var publicFields = typeof(Binding).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static);
        Assert.That(publicFields, Is.Empty);

        var genericPublicFields = typeof(Binding<>).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.FlattenHierarchy);
        Assert.That(genericPublicFields, Is.Empty);

        var expectedBindingInternalFields = new[]
        {
            "Dependencies",
            "FromDelegate",
            "Instance",
            "TryToDispose",
            "WireState",
            "DependenciesVisited",
            "FromKind",
            "HasInjection",
            "HasInitialization",
            "IsAsyncInitialization",
            "HasExtraData"
        };

        foreach (var fieldName in expectedBindingInternalFields)
        {
            var field = typeof(Binding).GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly);
            Assert.That(field, Is.Not.Null, $"Expected field {fieldName} on Binding");
            Assert.That(field!.IsAssembly, Is.True, $"Expected field {fieldName} to be internal");
        }

        var expectedGenericInternalFields = new[]
        {
            "InjectionDelegate",
            "InitializationDelegate"
        };

        foreach (var fieldName in expectedGenericInternalFields)
        {
            var field = typeof(Binding<>).GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly);
            Assert.That(field, Is.Not.Null, $"Expected field {fieldName} on Binding<>");
            Assert.That(field!.IsAssembly, Is.True, $"Expected field {fieldName} to be internal");
        }
    }
}