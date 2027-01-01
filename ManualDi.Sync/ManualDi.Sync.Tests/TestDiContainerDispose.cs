using NSubstitute;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace ManualDi.Sync.Tests;

public class TestDiContainerDispose
{
    public interface IA : IDisposable { }
    public interface IB : IDisposable { }

    [Test]
    public void TestDisposeCalledByDefault()
    {
        IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IDisposable>().FromInstance(Substitute.For<IDisposable>());
        }).Build();

        var disposable = container.Resolve<IDisposable>();
            
        container.Dispose();
            
        disposable.Received(1).Dispose();
    }
        
    [Test]
    public void TestSkipDisposablePreventsDispose()
    {
        IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IDisposable>().FromInstance(Substitute.For<IDisposable>()).SkipDisposable();
        }).Build();

        var disposable = container.Resolve<IDisposable>();
            
        container.Dispose();
            
        disposable.DidNotReceive().Dispose();
    }
        
    [Test]
    public void TestDisposeOrder()
    {
        var disposable1 = Substitute.For<IA>();
        var disposable2 = Substitute.For<IB>();
            
        IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IA>().FromMethod(c =>
            {
                _ = c.Resolve<IB>();
                return disposable1;
            });

            b.Bind<IB>().FromInstance(disposable2);
        }).Build();

        _ = container.Resolve<IA>();
            
        container.Dispose();
            
        Received.InOrder(() => {
            disposable1.Dispose();
            disposable2.Dispose();
        });
    }

    [Test]
    public void TestQueueDisposeOrder()
    {
        var action1 = Substitute.For<Action>();
        var action2 = Substitute.For<Action>();

        IDiContainer container = new DiContainerBindings().Build();
        container.QueueDispose(action1);
        container.QueueDispose(action2);

        container.Dispose();

        Received.InOrder(() =>
        {
            action2.Invoke();
            action1.Invoke();
        });
    }

    [Test]
    public void TestBindingsQueueDisposeOrder()
    {
        var action1 = Substitute.For<Action>();
        var action2 = Substitute.For<Action>();
        var disposable = Substitute.For<IA>();

        IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(action1);
            b.QueueDispose(action2);
            b.Bind<IA>().FromInstance(disposable);
        }).Build();

        container.Dispose();

        Received.InOrder(() =>
        {
            disposable.Dispose();
            action2.Invoke();
            action1.Invoke();
        });
    }

    [Test]
    public void TestDisposeCustomOrder()
    {
        var instance1 = new object();
        var instance2 = new object();
        var dispose1 = Substitute.For<InstanceContainerDelegate>();
        var dispose2 = Substitute.For<InstanceContainerDelegate>();

        IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IA>().FromMethod(c =>
            {
                _ = c.Resolve<IB>();
                return Substitute.For<IA>();
            }).SkipDisposable().Dispose((o, c) => dispose1.Invoke(instance1, c));

            b.Bind<IB>().FromInstance(Substitute.For<IB>())
                .SkipDisposable()
                .Dispose((o, c) => dispose2.Invoke(instance2, c));
        }).Build();

        container.Dispose();

        Received.InOrder(() =>
        {
            dispose1.Invoke(instance1, container);
            dispose2.Invoke(instance2, container);
        });
    }
        
    [Test]
    public void TestDisposeCustom()
    {
        var instance = new object();
        var disposeAction = Substitute.For<InstanceContainerDelegate>();

        IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .Dispose(disposeAction);
        }).Build();

        _ = container.Resolve<object>();

        disposeAction.DidNotReceive().Invoke(Arg.Any<object>(), Arg.Any<IDiContainer>());

        container.Dispose();

        disposeAction.Received(1).Invoke(Arg.Is<object>(instance), Arg.Is<IDiContainer>(container));
        disposeAction.ClearReceivedCalls();

        container.Dispose();

        disposeAction.DidNotReceive().Invoke(Arg.Any<object>(), Arg.Any<IDiContainer>());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (IDiContainer Container, WeakReference<DiContainerBindings> BindingsRef) BuildContainerWithDisposeAction(Action disposeAction)
    {
        var bindings = new DiContainerBindings();
        bindings.QueueDispose(disposeAction);
        var container = bindings.Build();
        return (container, new WeakReference<DiContainerBindings>(bindings));
    }

    [Test]
    public void TestBuildDoesNotRetainDiContainerBindings()
    {
        var disposed = false;
        var (container, bindingsRef) = BuildContainerWithDisposeAction(() => disposed = true);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(bindingsRef.TryGetTarget(out _), Is.False);

        container.Dispose();

        Assert.That(disposed, Is.True);
        GC.KeepAlive(container);
    }

    [Test]
    public void TestDisposeContinuesWhenSingleDisposableThrows()
    {
        var d1 = Substitute.For<IDisposable>();
        var d2 = Substitute.For<IDisposable>();
        var d3 = Substitute.For<IDisposable>();
        var expectedException = new InvalidOperationException("d2 failed");
        d2.When(x => x.Dispose()).Do(_ => throw expectedException);

        var container = new DiContainerBindings().Build();
        container.QueueDispose(d1);
        container.QueueDispose(d2);
        container.QueueDispose(d3);

        var thrown = Assert.Throws<InvalidOperationException>(() => container.Dispose());
        Assert.That(thrown, Is.SameAs(expectedException));

        Received.InOrder(() =>
        {
            d3.Dispose();
            d2.Dispose();
            d1.Dispose();
        });

        Assert.DoesNotThrow(() => container.Dispose());
        d1.Received(1).Dispose();
        d2.Received(1).Dispose();
        d3.Received(1).Dispose();
    }

    [Test]
    public void TestDisposeContinuesWhenMultipleDisposablesThrow()
    {
        var d1 = Substitute.For<IDisposable>();
        var d2 = Substitute.For<IDisposable>();
        var d3 = Substitute.For<IDisposable>();
        var ex1 = new InvalidOperationException("d1 failed");
        var ex3 = new InvalidOperationException("d3 failed");
        d1.When(x => x.Dispose()).Do(_ => throw ex1);
        d3.When(x => x.Dispose()).Do(_ => throw ex3);

        var container = new DiContainerBindings().Build();
        container.QueueDispose(d1);
        container.QueueDispose(d2);
        container.QueueDispose(d3);

        var thrown = Assert.Throws<AggregateException>(() => container.Dispose())!;
        Assert.That(thrown.InnerExceptions, Has.Count.EqualTo(2));
        Assert.That(thrown.InnerExceptions[0], Is.SameAs(ex3));
        Assert.That(thrown.InnerExceptions[1], Is.SameAs(ex1));

        Received.InOrder(() =>
        {
            d3.Dispose();
            d2.Dispose();
            d1.Dispose();
        });

        Assert.DoesNotThrow(() => container.Dispose());
        d1.Received(1).Dispose();
        d2.Received(1).Dispose();
        d3.Received(1).Dispose();
    }

    [Test]
    public void TestBindingsQueueDisposeContinuesWhenActionThrows()
    {
        var order = new List<string>();
        var ex2 = new InvalidOperationException("action2 failed");

        var container = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueDispose(() => order.Add("a1"));
                b.QueueDispose(() =>
                {
                    order.Add("a2");
                    throw ex2;
                });
                b.QueueDispose(() => order.Add("a3"));
            })
            .Build();

        var thrown = Assert.Throws<InvalidOperationException>(() => container.Dispose());
        Assert.That(thrown, Is.SameAs(ex2));
        Assert.That(order, Is.EqualTo(new[] { "a3", "a2", "a1" }));

        Assert.DoesNotThrow(() => container.Dispose());
        Assert.That(order, Has.Count.EqualTo(3));
    }

    [Test]
    public void TestBindingsQueueDisposeAndContainerDisposablesAggregateInOrder()
    {
        var ex1 = new InvalidOperationException("a1 failed");
        var ex2 = new InvalidOperationException("a2 failed");
        var ex3 = new InvalidOperationException("d3 failed");
        var d3 = Substitute.For<IDisposable>();
        d3.When(x => x.Dispose()).Do(_ => throw ex3);

        var container = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueDispose(() => throw ex1);
                b.QueueDispose(() => throw ex2);
            })
            .Build();
        container.QueueDispose(d3);

        var thrown = Assert.Throws<AggregateException>(() => container.Dispose())!;
        Assert.That(thrown.InnerExceptions, Has.Count.EqualTo(3));
        Assert.That(thrown.InnerExceptions[0], Is.SameAs(ex3));
        Assert.That(thrown.InnerExceptions[1], Is.SameAs(ex2));
        Assert.That(thrown.InnerExceptions[2], Is.SameAs(ex1));
    }

    [Test]
    public void TestDisposeContinuesWhenCancellationTokenCancelThrows()
    {
        var cts = new CancellationTokenSource();
        var disposable = Substitute.For<IDisposable>();
        var cancelException = new InvalidOperationException("cancel failed");

        var container = new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Build();
        container.CancellationToken.Register(() => throw cancelException);
        container.QueueDispose(disposable);

        var thrown = Assert.Throws<AggregateException>(() => container.Dispose())!;
        Assert.That(thrown.InnerExceptions, Has.Count.EqualTo(1));
        Assert.That(thrown.InnerExceptions[0], Is.SameAs(cancelException));
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
        disposable.Received(1).Dispose();
    }

    [Test]
    public void TestDisposeWhenCtsCancelAndDisposableBothThrow()
    {
        var cts = new CancellationTokenSource();
        var disposable = Substitute.For<IDisposable>();
        var cancelException = new InvalidOperationException("cancel failed");
        var disposeException = new InvalidOperationException("dispose failed");
        disposable.When(x => x.Dispose()).Do(_ => throw disposeException);

        var container = new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Build();
        container.CancellationToken.Register(() => throw cancelException);
        container.QueueDispose(disposable);

        var thrown = Assert.Throws<AggregateException>(() => container.Dispose())!;
        Assert.That(thrown.InnerExceptions, Has.Count.EqualTo(2));
        Assert.That(thrown.InnerExceptions[0], Is.TypeOf<AggregateException>());
        Assert.That(((AggregateException)thrown.InnerExceptions[0]).InnerExceptions[0], Is.SameAs(cancelException));
        Assert.That(thrown.InnerExceptions[1], Is.SameAs(disposeException));
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
    }

    [Test]
    public void TestDisposeReentrancyFromCancellationTokenCallback()
    {
        var disposable = Substitute.For<IDisposable>();
        var callbackCount = 0;

        var container = new DiContainerBindings().Build();
        container.QueueDispose(disposable);
        container.CancellationToken.Register(() =>
        {
            callbackCount++;
            container.Dispose();
        });

        container.Dispose();

        Assert.That(callbackCount, Is.EqualTo(1));
        disposable.Received(1).Dispose();
    }

    [Test]
    public void TestQueueDisposeMixedOrder()
    {
        var action1 = Substitute.For<Action>();
        var disposable1 = Substitute.For<IA>();
        var action2 = Substitute.For<Action>();
        var disposable2 = Substitute.For<IB>();

        IDiContainer container = new DiContainerBindings().Build();
        container.QueueDispose(action1);
        container.QueueDispose(disposable1);
        container.QueueDispose(action2);
        container.QueueDispose(disposable2);

        container.Dispose();

        Received.InOrder(() =>
        {
            disposable2.Dispose();
            action2.Invoke();
            disposable1.Dispose();
            action1.Invoke();
        });
    }

    [Test]
    public void TestQueueDisposeCalledTwiceOnlyDisposesOnce()
    {
        var action = Substitute.For<Action>();
        var disposable = Substitute.For<IA>();

        IDiContainer container = new DiContainerBindings().Build();
        container.QueueDispose(action);
        container.QueueDispose(disposable);

        container.Dispose();
        container.Dispose();

        action.Received(1).Invoke();
        disposable.Received(1).Dispose();
    }

    [Test]
    public void TestDisposeReentrancyFromDisposable()
    {
        var d1 = Substitute.For<IDisposable>();
        var d2 = Substitute.For<IDisposable>();

        var container = new DiContainerBindings().Build();
        d2.When(x => x.Dispose()).Do(_ => container.Dispose());
        container.QueueDispose(d1);
        container.QueueDispose(d2);

        container.Dispose();

        d1.Received(1).Dispose();
        d2.Received(1).Dispose();
    }

    [Test]
    public void TestQueuedDisposeActionDoesNotReinvokeOnSecondDisposeAfterThrowing()
    {
        var invokeCount = 0;
        var expectedException = new InvalidOperationException("action failed");

        var container = new DiContainerBindings().Build();
        container.QueueDispose(() =>
        {
            invokeCount++;
            throw expectedException;
        });

        var thrown = Assert.Throws<InvalidOperationException>(() => container.Dispose());
        Assert.That(thrown, Is.SameAs(expectedException));
        Assert.That(invokeCount, Is.EqualTo(1));

        Assert.DoesNotThrow(() => container.Dispose());
        Assert.That(invokeCount, Is.EqualTo(1));
    }

    [Test]
    public void TestDisposeContinuesWhenExternalCtsAlreadyDisposed()
    {
        var cts = new CancellationTokenSource();
        var disposable = Substitute.For<IDisposable>();

        var container = new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Build();
        container.QueueDispose(disposable);

        cts.Dispose();

        Assert.Throws<ObjectDisposedException>(() => container.Dispose());
        disposable.Received(1).Dispose();
    }

    [Test]
    public void TestBindingsQueueDisposeSingleActionOrder()
    {
        var action = Substitute.For<Action>();
        var disposable = Substitute.For<IA>();

        IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(action);
            b.Bind<IA>().FromInstance(disposable);
        }).Build();

        container.Dispose();

        Received.InOrder(() =>
        {
            disposable.Dispose();
            action.Invoke();
        });
    }

    [Test]
    public void TestBindingsQueueDisposeSingleInvokedOnBuildFailure()
    {
        var action = Substitute.For<Action>();

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(action);
            b.QueueInitialize(_ => throw new InvalidOperationException("build failure"));
        });

        Assert.Throws<InvalidOperationException>(() => bindings.Build());
        action.Received(1).Invoke();
    }

    [Test]
    public void TestBindingsQueueDisposeMultipleInvokedOnBuildFailure()
    {
        var action1 = Substitute.For<Action>();
        var action2 = Substitute.For<Action>();

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(action1);
            b.QueueDispose(action2);
            b.QueueInitialize(_ => throw new InvalidOperationException("build failure"));
        });

        Assert.Throws<InvalidOperationException>(() => bindings.Build());
        Received.InOrder(() =>
        {
            action2.Invoke();
            action1.Invoke();
        });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (IDiContainer Container, WeakReference<DiContainerBindings> BindingsRef) BuildContainerWithMultipleDisposeActions(
        Action disposeAction1,
        Action disposeAction2)
    {
        var bindings = new DiContainerBindings();
        bindings.QueueDispose(disposeAction1);
        bindings.QueueDispose(disposeAction2);
        var container = bindings.Build();
        return (container, new WeakReference<DiContainerBindings>(bindings));
    }

    [Test]
    public void TestBuildWithMultipleDisposeActionsDoesNotRetainDiContainerBindings()
    {
        var order = new List<int>();
        var (container, bindingsRef) = BuildContainerWithMultipleDisposeActions(
            () => order.Add(1),
            () => order.Add(2));

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(bindingsRef.TryGetTarget(out _), Is.False);

        container.Dispose();

        Assert.That(order, Is.EqualTo(new[] { 2, 1 }));
        GC.KeepAlive(container);
    }

    [Test]
    public void TestQueueDisposeSameActionTwiceInvokesTwice()
    {
        int count = 0;
        Action action = () => count++;

        using IDiContainer container = new DiContainerBindings().Build();
        container.QueueDispose(action);
        container.QueueDispose(action);

        container.Dispose();

        Assert.That(count, Is.EqualTo(2));
    }

    [Test]
    public void TestQueueDisposeDuringDisposeIsIgnoredAndCleared()
    {
        var nestedCalled = false;
        using var container = new DiContainerBindings().Build();
        container.QueueDispose(() => container.QueueDispose(() => nestedCalled = true));

        container.Dispose();
        container.Dispose();

        Assert.That(nestedCalled, Is.False);
    }

    [Test]
    public void TestQueueDisposeNullThrowsSwitchExpressionException()
    {
        var containerWithNullAction = new DiContainerBindings().Build();
        containerWithNullAction.QueueDispose((Action)null!);
        Assert.Throws<SwitchExpressionException>(() => containerWithNullAction.Dispose());

        var containerWithNullDisposable = new DiContainerBindings().Build();
        containerWithNullDisposable.QueueDispose((IDisposable)null!);
        Assert.Throws<SwitchExpressionException>(() => containerWithNullDisposable.Dispose());
    }

    [Test]
    public void TestQueueDisposeActionDoesNotAllocate()
    {
        Action action = static () => { };

        using (var warmup = new DiContainerBindings(containerDisposablesCount: 8).Build())
        {
            warmup.QueueDispose(action);
        }

        using var container = new DiContainerBindings(containerDisposablesCount: 8).Build();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 8; i++)
        {
            container.QueueDispose(action);
        }
        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.That(after - before, Is.EqualTo(0));
    }

    [Test]
    public void TestBindingsQueueDisposeDisposableOrder()
    {
        var action = Substitute.For<Action>();
        var queuedDisposable = Substitute.For<IA>();
        var boundDisposable = Substitute.For<IB>();

        using IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(action);
            b.QueueDispose(queuedDisposable);
            b.Bind<IB>().FromInstance(boundDisposable);
        }).Build();

        container.Dispose();

        Received.InOrder(() =>
        {
            boundDisposable.Dispose();
            queuedDisposable.Dispose();
            action.Invoke();
        });
    }

    [Test]
    public void TestBindingsQueueDisposeDisposableInvokedOnBuildFailure()
    {
        var queuedDisposable = Substitute.For<IA>();

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(queuedDisposable);
            b.QueueInitialize(_ => throw new InvalidOperationException("build failure"));
        });

        Assert.Throws<InvalidOperationException>(() => bindings.Build());
        queuedDisposable.Received(1).Dispose();
    }

    [Test]
    public void TestBindingsQueueDisposeNullThrowsSwitchExpressionException()
    {
        var bindingsWithNullDisposable = new DiContainerBindings()
            .Install(b => b.QueueDispose((IDisposable)null!));
        var container = bindingsWithNullDisposable.Build();

        Assert.Throws<SwitchExpressionException>(() => container.Dispose());
    }

    private sealed class NonDisposableA { }

    [Test]
    public void TestDisposeOrder_IDisposableDependsOnCustomDispose()
    {
        var events = new List<string>();
        var a = new NonDisposableA();
        var bDisposable = Substitute.For<IB>();
        bDisposable.When(x => x.Dispose()).Do(_ => events.Add("B.Dispose"));

        IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableA>()
                .FromInstance(a)
                .Dispose((_, _) => events.Add("A.customDispose"));

            b.Bind<IB>().FromMethod(c =>
            {
                _ = c.Resolve<NonDisposableA>();
                return bDisposable;
            });
        }).Build();

        container.Dispose();

        Assert.That(events, Is.EqualTo(new[] { "B.Dispose", "A.customDispose" }));
    }

    [Test]
    public void TestDisposeOrder_CustomDisposeDependsOnIDisposable()
    {
        var events = new List<string>();
        var aDisposable = Substitute.For<IA>();
        aDisposable.When(x => x.Dispose()).Do(_ => events.Add("A.Dispose"));
        var bInstance = new NonDisposableA();

        IDiContainer container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IA>().FromInstance(aDisposable);

            b.Bind<NonDisposableA>()
                .FromMethod(c =>
                {
                    _ = c.Resolve<IA>();
                    return bInstance;
                })
                .Dispose((_, _) => events.Add("B.customDispose"));
        }).Build();

        container.Dispose();

        Assert.That(events, Is.EqualTo(new[] { "B.customDispose", "A.Dispose" }));
    }
}