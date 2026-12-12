using NSubstitute;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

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
    private static (DiContainer Container, WeakReference<DiContainerBindings> BindingsRef) BuildContainerWithDisposeAction(Action disposeAction)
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
            b.QueueInitialization(_ => throw new InvalidOperationException("build failure"));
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
            b.QueueInitialization(_ => throw new InvalidOperationException("build failure"));
        });

        Assert.Throws<InvalidOperationException>(() => bindings.Build());
        Received.InOrder(() =>
        {
            action2.Invoke();
            action1.Invoke();
        });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (DiContainer Container, WeakReference<DiContainerBindings> BindingsRef) BuildContainerWithMultipleDisposeActions(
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
}