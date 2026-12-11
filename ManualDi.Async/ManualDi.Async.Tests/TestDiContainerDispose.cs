using NSubstitute;
using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests;

public class TestDiContainerDispose
{
    public interface IA : IDisposable { }
    public interface IB : IDisposable { }

    [Test]
    public async Task TestDisposeCalledByDefault()
    {
        IDiContainer container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IDisposable>().FromInstance(Substitute.For<IDisposable>());
        }).Build(CancellationToken.None);

        var disposable = container.Resolve<IDisposable>();
            
        await container.DisposeAsync();
            
        disposable.Received(1).Dispose();
    }
        
    [Test]
    public async Task TestDontDisposePreventsDispose()
    {
        IDiContainer container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IDisposable>().FromInstance(Substitute.For<IDisposable>()).SkipDisposable();
        }).Build(CancellationToken.None);

        var disposable = container.Resolve<IDisposable>();
            
        await container.DisposeAsync();
            
        disposable.DidNotReceive().Dispose();
    }
        
    [Test]
    public async Task TestDisposeOrder()
    {
        var disposable1 = Substitute.For<IA>();
        var disposable2 = Substitute.For<IB>();
            
        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IA>()
                .FromMethod(c =>
                {
                    _ = c.Resolve<IB>();
                    return disposable1;
                })
                .DependsOn(d => d.ConstructorDependency<IB>());

            b.Bind<IB>().FromInstance(disposable2);
        }).Build(CancellationToken.None);
        
        await container.DisposeAsync();
            
        Received.InOrder(() => {
            disposable1.Dispose();
            disposable2.Dispose();
        });
    }

    public interface IAsyncA : IAsyncDisposable { }
    public interface IAsyncB : IAsyncDisposable { }

    [Test]
    public async Task TestDisposeAsyncOrder()
    {
        var disposable1 = Substitute.For<IAsyncA>();
        var disposable2 = Substitute.For<IB>();

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IAsyncA>()
                .FromInstance(disposable1)
                .DependsOn(d => d.ConstructorDependency<IB>());

            b.Bind<IB>().FromInstance(disposable2);
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Received.InOrder(() =>
        {
            disposable1.DisposeAsync();
            disposable2.Dispose();
        });
    }

    [Test]
    public async Task TestQueueDisposeOrder()
    {
        var action1 = Substitute.For<Action>();
        var asyncAction2 = Substitute.For<Func<ValueTask>>();

        var container = await new DiContainerBindings().Build(CancellationToken.None);
        container.QueueDispose(action1);
        container.QueueAsyncDispose(asyncAction2);

        await container.DisposeAsync();

        Received.InOrder(() =>
        {
            asyncAction2.Invoke();
            action1.Invoke();
        });
    }

    [Test]
    public async Task TestBindingsQueueDisposeOrder()
    {
        var action1 = Substitute.For<Action>();
        var asyncAction2 = Substitute.For<Func<ValueTask>>();
        var disposable = Substitute.For<IA>();

        var container = await new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(action1);
            b.QueueAsyncDispose(asyncAction2);
            b.Bind<IA>().FromInstance(disposable);
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Received.InOrder(() =>
        {
            disposable.Dispose();
            asyncAction2.Invoke();
            action1.Invoke();
        });
    }

    [Test]
    public async Task TestDisposeCustomOrder()
    {
        var dispose1 = Substitute.For<DisposeObjectDelegate>();
        var dispose2 = Substitute.For<AsyncDisposeObjectDelegate>();
        var a = Substitute.For<IA>();
        var bInstance = Substitute.For<IAsyncB>();

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IA>()
                .FromInstance(a)
                .DependsOn(d => d.ConstructorDependency<IAsyncB>())
                .SkipDisposable()
                .Dispose(dispose1);

            b.Bind<IAsyncB>()
                .FromInstance(bInstance)
                .SkipDisposable()
                .DisposeAsync(dispose2);
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Received.InOrder(() =>
        {
            dispose1.Invoke(a);
            dispose2.Invoke(bInstance);
        });
    }
        
    [Test]
    public async Task TestDisposeCustom()
    {
        var instance = new object();
        var disposeAction = Substitute.For<DisposeObjectDelegate>();

        IDiContainer container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .Dispose(disposeAction);
        }).Build(CancellationToken.None);

        _ = container.Resolve<object>();

        disposeAction.DidNotReceive().Invoke(Arg.Any<object>());

        await container.DisposeAsync();

        disposeAction.Received(1).Invoke(Arg.Is<object>(instance));
        disposeAction.ClearReceivedCalls();

        await container.DisposeAsync();

        disposeAction.DidNotReceive().Invoke(Arg.Any<object>());
    }

    [ManualDi]
    public class AsyncDisposableService : IAsyncDisposable
    {
        public int DisposeAsyncCount { get; private set; }

        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return default;
        }
    }

    [Test]
    public async Task TestManualDiAsyncDisposableIsDisposed()
    {
        IDiContainer container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<AsyncDisposableService>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var service = container.Resolve<AsyncDisposableService>();

        await container.DisposeAsync();

        Assert.That(service.DisposeAsyncCount, Is.EqualTo(1));
    }

    public interface IBothDisposable : IDisposable, IAsyncDisposable { }

    [Test]
    public async Task TestBothDisposableAndAsyncDisposablePrefersDisposeAsync()
    {
        var disposable = Substitute.For<IBothDisposable>();

        IDiContainer container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IBothDisposable>().FromInstance(disposable);
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        _ = disposable.Received(1).DisposeAsync();
        disposable.DidNotReceive().Dispose();
    }

    [Test]
    public async Task TestQueueAsyncDisposeBothDisposableAndAsyncDisposablePrefersDisposeAsync()
    {
        var disposable = Substitute.For<IBothDisposable>();

        var container = await new DiContainerBindings().Build(CancellationToken.None);
        container.QueueAsyncDispose(disposable);

        await container.DisposeAsync();

        _ = disposable.Received(1).DisposeAsync();
        disposable.DidNotReceive().Dispose();
    }

    [Test]
    public async Task TestDisposeAsyncCustom_SyncCompletion_InvokedOnceWithInstance()
    {
        var instance = new object();
        object? disposedInstance = null;
        var callCount = 0;

        IDiContainer container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .DisposeAsync(o =>
                {
                    callCount++;
                    disposedInstance = o;
                    return default;
                });
        }).Build(CancellationToken.None);

        Assert.That(callCount, Is.EqualTo(0));

        await container.DisposeAsync();

        Assert.That(callCount, Is.EqualTo(1));
        Assert.That(disposedInstance, Is.SameAs(instance));

        await container.DisposeAsync();

        Assert.That(callCount, Is.EqualTo(1));
    }

    [Test]
    public async Task TestDisposeAsyncCustom_AsyncCompletion_AwaitsBeforeCompleting()
    {
        var instance = new object();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completed = false;
        object? disposedInstance = null;

        IDiContainer container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .DisposeAsync(async o =>
                {
                    disposedInstance = o;
                    started.SetResult();
                    await gate.Task;
                    completed = true;
                });
        }).Build(CancellationToken.None);

        var disposeTask = container.DisposeAsync().AsTask();
        await started.Task;

        Assert.That(disposeTask.IsCompleted, Is.False);
        Assert.That(completed, Is.False);

        gate.SetResult();
        await disposeTask;

        Assert.That(completed, Is.True);
        Assert.That(disposedInstance, Is.SameAs(instance));
    }

    [Test]
    public async Task TestDisposeAsyncCustom_MultipleDisposeAndDisposeAsync_ExecutesInReverseOrder()
    {
        var events = new System.Collections.Generic.List<string>();
        var instance = new object();

        IDiContainer container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .Dispose(_ => events.Add("sync1"))
                .DisposeAsync(async _ =>
                {
                    events.Add("async1_start");
                    await Task.Yield();
                    events.Add("async1_end");
                })
                .Dispose(_ => events.Add("sync2"))
                .DisposeAsync(async _ =>
                {
                    events.Add("async2_start");
                    await Task.Yield();
                    events.Add("async2_end");
                });
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[]
        {
            "async2_start",
            "async2_end",
            "sync2",
            "async1_start",
            "async1_end",
            "sync1",
        }));
    }

    private sealed class CustomDisposeException : Exception { }

    [TestCase(true)]
    [TestCase(false)]
    public async Task TestDisposeAsyncCustom_WhenDelegateThrows_PropagatesException(bool throwSynchronously)
    {
        var expected = new CustomDisposeException();

        IDiContainer container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(new object())
                .DisposeAsync(throwSynchronously
                    ? _ => throw expected
                    : async _ =>
                    {
                        await Task.Yield();
                        throw expected;
                    });
        }).Build(CancellationToken.None);

        var thrown = Assert.ThrowsAsync<CustomDisposeException>(async () => await container.DisposeAsync());
        Assert.That(thrown, Is.SameAs(expected));
    }
}