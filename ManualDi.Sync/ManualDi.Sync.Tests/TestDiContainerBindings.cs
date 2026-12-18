using NSubstitute;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;

namespace ManualDi.Sync.Tests;

public class TestDiContainerBindings
{
    private interface IInterface1;
    private interface IInterface2;
    private interface IInterface3;
    private interface IInterface4;

    private class Type : IInterface1, IInterface2;

    private sealed class MultiInterfaceService : IInterface1, IInterface2, IInterface3, IInterface4, IDisposable
    {
        public int InjectCount { get; set; }
        public int InitializeCount { get; set; }
        public int DisposeCount { get; private set; }

        public void Dispose() => DisposeCount++;
    }
    
    [Test]
    public void TestBindingReturnsInstanceAndCallsOnlyOnce()
    {
        int counter = 0;
        var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, IInterface2, Type>()
                .FromMethod(c =>
                {
                    counter++;
                    return new Type();
                })
                .Inject(((o, c) => counter++))
                .Initialize((o, c) => counter++);
        }).Build();

        var instance1 = container.Resolve<IInterface1>();
        var instance2 = container.Resolve<IInterface2>();

        Assert.That(counter, Is.EqualTo(3));
        Assert.That(instance1, Is.EqualTo(instance2));
    }

    [Test]
    public void TestBindAll_AllOverloads_ResolveSameInstanceAcrossConcreteAndApparentsWithSingleLifecycle()
    {
        void VerifyBindAll(Func<DiContainerBindings, Binding<MultiInterfaceService>> bindFunc, Func<IDiContainer, object[]> resolveApparents)
        {
            int createCount = 0;
            MultiInterfaceService instance;

            using (var container = new DiContainerBindings().Install(b =>
            {
                bindFunc(b)
                    .FromMethod(_ =>
                    {
                        createCount++;
                        return new MultiInterfaceService();
                    })
                    .Inject((o, _) => ((MultiInterfaceService)o).InjectCount++)
                    .Initialize((o, _) => ((MultiInterfaceService)o).InitializeCount++);
            }).Build())
            {
                instance = container.Resolve<MultiInterfaceService>();
                foreach (var apparent in resolveApparents(container))
                {
                    Assert.That(apparent, Is.SameAs(instance));
                }

                Assert.That(createCount, Is.EqualTo(1));
                Assert.That(instance.InjectCount, Is.EqualTo(1));
                Assert.That(instance.InitializeCount, Is.EqualTo(1));
                Assert.That(instance.DisposeCount, Is.EqualTo(0));
            }

            Assert.That(instance.DisposeCount, Is.EqualTo(1));
        }

        VerifyBindAll(
            b => b.BindAll<IInterface1, MultiInterfaceService>(),
            c => [c.Resolve<IInterface1>()]);

        VerifyBindAll(
            b => b.BindAll<IInterface1, IInterface2, MultiInterfaceService>(),
            c => [c.Resolve<IInterface1>(), c.Resolve<IInterface2>()]);

        VerifyBindAll(
            b => b.BindAll<IInterface1, IInterface2, IInterface3, MultiInterfaceService>(),
            c => [c.Resolve<IInterface1>(), c.Resolve<IInterface2>(), c.Resolve<IInterface3>()]);

        VerifyBindAll(
            b => b.BindAll<IInterface1, IInterface2, IInterface3, IInterface4, MultiInterfaceService>(),
            c => [c.Resolve<IInterface1>(), c.Resolve<IInterface2>(), c.Resolve<IInterface3>(), c.Resolve<IInterface4>()]);
    }

    [Test]
    public void TestBindAll_DoesNotCrossWireWithOtherBindingsAndSupportsResolveAll()
    {
        var multi = new MultiInterfaceService();
        var other = new Other();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.BindAll<IInterface1, IInterface2, MultiInterfaceService>().FromInstance(multi);
            b.Bind<IInterface2, Other>().FromInstance(other);
        }).Build();

        Assert.That(container.Resolve<MultiInterfaceService>(), Is.SameAs(multi));
        Assert.That(container.ResolveAll<MultiInterfaceService>(), Is.EqualTo(new[] { multi }));
        Assert.That(container.ResolveAll<IInterface1>(), Is.EqualTo(new IInterface1[] { multi }));
        Assert.That(container.ResolveAll<IInterface2>(), Is.EqualTo(new IInterface2[] { multi, other }));
    }
    
    [Test]
    public void TestUnbind()
    {
        var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
            b.Unbind<string>();
        }).Build();

        var resolved = container.ResolveNullable<string>();
        Assert.That(resolved, Is.Null);
    }
    
    [Test]
    public void TestQueueDispose()
    {
        var action = Substitute.For<Action>();

        var container = new DiContainerBindings()
            .Install(b => b.QueueDispose(action))
            .Build();

        action.DidNotReceive().Invoke();

        container.Dispose();

        action.Received(1).Invoke();
    }
    
    [Test]
    public void TestQueueInject()
    {
        var injectionDelegate = Substitute.For<ContainerDelegate>();

        var container = new DiContainerBindings()
            .Install(b => b.QueueInjection(injectionDelegate))
            .Build();

        injectionDelegate.Received(1).Invoke(Arg.Is<IDiContainer>(container));
    }

    [Test]
    public void TestQueueInitialization()
    {
        var initializationDelegate = Substitute.For<ContainerDelegate>();

        var container = new DiContainerBindings()
            .Install(b => b.QueueInitialization(initializationDelegate))
            .Build();

        initializationDelegate.Received(1).Invoke(Arg.Is<IDiContainer>(container));
    }
    
    [Test]
    public void TestQueueStartup()
    {
        var startupDelegate = Substitute.For<ContainerDelegate>();

        var container = new DiContainerBindings()
            .Install(b => b.QueueStartup(startupDelegate))
            .Build();

        startupDelegate.Received(1).Invoke(Arg.Is<IDiContainer>(container));
    }

    [Test]
    public void TestQueueStartupAsync_ResolvesServicePassesCancellationTokenAndRunsInStartupOrder()
    {
        using var cts = new CancellationTokenSource();
        var service = new NumberedItem(7);
        var events = new List<string>();
        NumberedItem? receivedService = null;
        CancellationToken receivedToken = default;

        var bindings = new DiContainerBindings().WithCancellationTokenSource(cts);
        var returnedBindings = bindings
            .Install(b =>
            {
                b.Bind<NumberedItem>()
                    .FromInstance(service)
                    .Inject((_, _) => events.Add("inject"))
                    .Initialize((_, _) => events.Add("initialize"));
                b.QueueInjection(_ => events.Add("queue_inject"));
                b.QueueInitialization(_ => events.Add("queue_init"));
                b.QueueStartup(_ => events.Add("startup_1"));
            })
            .QueueStartupAsync<NumberedItem>((item, ct) =>
            {
                receivedService = item;
                receivedToken = ct;
                events.Add("startup_async");
            });

        Assert.That(returnedBindings, Is.SameAs(bindings));
        returnedBindings.QueueStartup(_ => events.Add("startup_2"));

        using var container = bindings.Build();

        Assert.That(receivedService, Is.SameAs(service));
        Assert.That(receivedToken, Is.EqualTo(cts.Token));
        Assert.That(events, Is.EqualTo(new[]
        {
            "inject",
            "initialize",
            "queue_inject",
            "queue_init",
            "startup_1",
            "startup_async",
            "startup_2",
        }));
    }

    [Test]
    public void TestQueueStartupAsync_WhenServiceUnbound_ThrowsAndRollsBackContainer()
    {
        var disposed = false;
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(() => disposed = true);
            b.QueueStartupAsync<NumberedItem>((_, _) => { });
        });

        Assert.Throws<InvalidOperationException>(() => bindings.Build());
        Assert.That(disposed, Is.True);
    }
    
    [Test]
    public void TestQueueOrder()
    {
        var injectionDelegate = Substitute.For<ContainerDelegate>();
        var initializationDelegate = Substitute.For<ContainerDelegate>();
        var startupDelegate = Substitute.For<ContainerDelegate>();
        var disposeDelegate = Substitute.For<Action>();

        var container = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueInjection(injectionDelegate);
                b.QueueInitialization(initializationDelegate);
                b.QueueStartup(startupDelegate);
                b.QueueDispose(disposeDelegate);
            })
            .Build();
        
        container.Dispose();
        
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
    public void TestMultipleApparentTypesDoesNotCrossWireBindings()
    {
        var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, IInterface2, Type>().FromMethod(_ => new Type());
            b.Bind<IInterface2, Other>().FromMethod(_ => new Other());
        }).Build();

        var resolutions1 = container.ResolveAll<IInterface1>();
        var resolutions2 = container.ResolveAll<IInterface2>();

        Assert.That(resolutions1.Count, Is.EqualTo(1));
        Assert.That(resolutions1[0], Is.TypeOf<Type>());
        
        Assert.That(resolutions2.Count, Is.EqualTo(2));
        Assert.That(resolutions2[0], Is.TypeOf<Type>());
        Assert.That(resolutions2[1], Is.TypeOf<Other>());
    }

    private class ParentType
    {
        public ParentType(UnregisteredDependency dependency) {}
    }

    private class UnregisteredDependency {}

    [Test]
    public void TestRootResolutionFailureMessageIncludesNullInjectedInto()
    {
        var container = new DiContainerBindings().Build();
        var ex = Assert.Throws<InvalidOperationException>(() => container.Resolve<UnregisteredDependency>());
        Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(UnregisteredDependency).FullName} injected into null"));
    }

    [Test]
    public void TestNestedResolutionFailureMessageIncludesParentType()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            new DiContainerBindings().Install(b =>
            {
                b.Bind<ParentType>().FromMethod(c => new ParentType(c.Resolve<UnregisteredDependency>()));
            }).Build();
        });

        Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(UnregisteredDependency).FullName} injected into {typeof(ParentType).FullName}"));
    }

    private sealed class NumberedItem : IInterface1, IDisposable
    {
        public int Id { get; }
        public bool Initialized { get; private set; }
        public bool Disposed { get; private set; }

        public NumberedItem(int id) => Id = id;
        public void MarkInitialized() => Initialized = true;
        public void Dispose() => Disposed = true;
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(100)]
    [TestCase(1000)]
    public void TestMultipleBindingsForSameApparentTypePreservesOrderAndLifecycle(int count)
    {
        var items = new NumberedItem[count];
        var disposeOrder = new System.Collections.Generic.List<int>();

        var container = new DiContainerBindings().Install(b =>
        {
            for (int i = 0; i < count; i++)
            {
                var item = new NumberedItem(i);
                items[i] = item;
                b.Bind<IInterface1, NumberedItem>()
                    .FromInstance(item)
                    .Initialize((o, _) => ((NumberedItem)o).MarkInitialized())
                    .Dispose((o, _) => disposeOrder.Add(((NumberedItem)o).Id));
            }
        }).Build();

        var first = container.Resolve<IInterface1>();
        var all = container.ResolveAll<IInterface1>();

        Assert.That(first, Is.SameAs(items[0]));
        Assert.That(all, Has.Count.EqualTo(count));
        for (int i = 0; i < count; i++)
        {
            Assert.That(all[i], Is.SameAs(items[i]));
            Assert.That(items[i].Initialized, Is.True);
        }

        container.Dispose();

        Assert.That(disposeOrder, Has.Count.EqualTo(count));
        for (int i = 0; i < count; i++)
        {
            Assert.That(items[i].Disposed, Is.True);
        }
    }

    [Test]
    public void TestUnbindAndRebindWithChainedBindings()
    {
        using var container1 = new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(1));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(2));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(3));
            b.Unbind<IInterface1>();
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(4));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(5));
        }).Build();

        Assert.That(((NumberedItem)container1.Resolve<IInterface1>()).Id, Is.EqualTo(4));
        var all1 = container1.ResolveAll<IInterface1>();
        Assert.That(all1, Has.Count.EqualTo(2));
        Assert.That(((NumberedItem)all1[0]).Id, Is.EqualTo(4));
        Assert.That(((NumberedItem)all1[1]).Id, Is.EqualTo(5));

        using var container2 = new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(1));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(2));
            b.Bind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(3));
            b.Rebind<IInterface1, NumberedItem>().FromInstance(new NumberedItem(99));
        }).Build();

        Assert.That(((NumberedItem)container2.Resolve<IInterface1>()).Id, Is.EqualTo(99));
        var all2 = container2.ResolveAll<IInterface1>();
        Assert.That(all2, Has.Count.EqualTo(1));
        Assert.That(((NumberedItem)all2[0]).Id, Is.EqualTo(99));
    }

    [Test]
    public void TestRebind_SingleConcrete_ReplacesExistingWithoutInvokingOldAndWorksWhenUnbound()
    {
        int oldCreated = 0;
        int oldDisposed = 0;
        var replacement = new NumberedItem(2);
        var fresh = new Type();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<NumberedItem>()
                .FromMethod(_ =>
                {
                    oldCreated++;
                    return new NumberedItem(1);
                })
                .Dispose((_, _) => oldDisposed++);
            b.Rebind<NumberedItem>().FromInstance(replacement);
            b.Rebind<Type>().FromInstance(fresh);
        }).Build();

        Assert.That(oldCreated, Is.EqualTo(0));
        Assert.That(container.Resolve<NumberedItem>(), Is.SameAs(replacement));
        Assert.That(container.ResolveAll<NumberedItem>(), Is.EqualTo(new[] { replacement }));
        Assert.That(container.Resolve<Type>(), Is.SameAs(fresh));

        container.Dispose();
        Assert.That(oldDisposed, Is.EqualTo(0));
    }

    [Test]
    public void TestRebind_MultiApparentOverloads_ReplaceAllApparentTypesAndShareSingleInstance()
    {
        void VerifyRebind(
            Func<DiContainerBindings, Action> setupInitialWithOldCounter,
            Func<DiContainerBindings, Binding<MultiInterfaceService>> rebindFunc,
            Func<IDiContainer, object[]> resolveApparents)
        {
            int newCreated = 0;
            Action assertOldNeverCalled = null!;

            using var container = new DiContainerBindings().Install(b =>
            {
                assertOldNeverCalled = setupInitialWithOldCounter(b);
                rebindFunc(b).FromMethod(_ =>
                {
                    newCreated++;
                    return new MultiInterfaceService();
                });
            }).Build();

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
        VerifyRebind(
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
        VerifyRebind(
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
        VerifyRebind(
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
    public void TestRebind_PartialApparent_LeavesUnreboundApparentUntouched()
    {
        var original = new Type();
        var replacement = new MultiInterfaceService();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IInterface1, IInterface2, Type>().FromInstance(original);
            b.Rebind<IInterface1, MultiInterfaceService>().FromInstance(replacement);
        }).Build();

        Assert.That(container.Resolve<IInterface1>(), Is.SameAs(replacement));
        Assert.That(container.Resolve<IInterface2>(), Is.SameAs(original));
    }

    [Test]
    public void TestBindingsCapacityEdgeCases()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiContainerBindings(bindingsCapacity: -1));

        using var empty = new DiContainerBindings(bindingsCapacity: 0).Build();
        Assert.That(empty.WouldResolve<NumberedItem>(), Is.False);

        var item1 = new NumberedItem(1);
        var item2 = new NumberedItem(2);
        using var grownFromZero = new DiContainerBindings(bindingsCapacity: 0).Install(b =>
        {
            b.Bind<NumberedItem>().FromInstance(item1);
            b.Bind<NumberedItem>().FromInstance(item2);
            b.Bind<string>().FromInstance("ok");
        }).Build();
        Assert.That(grownFromZero.ResolveAll<NumberedItem>(), Is.EqualTo(new[] { item1, item2 }));
        Assert.That(grownFromZero.Resolve<string>(), Is.EqualTo("ok"));

        var p0 = new Pair<S0, S0>(10);
        var p1 = new Pair<S0, S1>(25);
        var p2 = new Pair<S0, S2>(3);
        var p3 = new Pair<S0, S3>(1);
        using var grownFromOne = new DiContainerBindings(bindingsCapacity: 1).Install(b =>
        {
            b.Bind<Pair<S0, S0>>().FromInstance(p0);
            b.Bind<string>().FromInstance("a");
            b.Bind<Pair<S0, S1>>().FromInstance(p1);
            b.Bind<Pair<S0, S2>>().FromInstance(p2);
            b.Bind<Pair<S0, S3>>().FromInstance(p3);
        }).Build();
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
    public void TestManyDistinctTypesWithResizesCollisionsAndRemovals()
    {
        var bindings = new DiContainerBindings();
        VisitAll256Pairs(new StressBindVisitor(bindings));
        VisitAll256Pairs(new StressMutateVisitor(bindings));

        using var container = bindings.Build();
        VisitAll256Pairs(new StressVerifyVisitor(container));
    }

    [Test]
    public void TestBindingFieldsAreInternal()
    {
        var publicFields = typeof(Binding).GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
        Assert.That(publicFields, Is.Empty);

        var genericPublicFields = typeof(Binding<>).GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy);
        Assert.That(genericPublicFields, Is.Empty);

        var expectedInternalFields = new[]
        {
            "TryToDispose",
            "FromDelegate",
            "InjectionDelegate",
            "InitializationDelegate",
            "Instance",
            "isResolving"
        };

        foreach (var fieldName in expectedInternalFields)
        {
            var field = typeof(Binding).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, $"Expected field {fieldName} on Binding");
            Assert.That(field!.IsAssembly, Is.True, $"Expected field {fieldName} to be internal");
        }
    }
}