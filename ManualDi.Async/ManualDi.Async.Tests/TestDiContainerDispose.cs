using NSubstitute;
using NUnit.Framework;
using System;
using System.Collections.Generic;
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
    public async Task TestDisposeAsyncContinuesWhenSingleDisposableThrows()
    {
        var order = new List<string>();
        var expectedException = new InvalidOperationException("async dispose failed");

        var container = await new DiContainerBindings().Build(CancellationToken.None);
        container.QueueDispose(() => order.Add("d1"));
        container.QueueAsyncDispose(async () =>
        {
            await Task.Yield();
            order.Add("d2");
            throw expectedException;
        });
        container.QueueDispose(() => order.Add("d3"));

        var thrown = Assert.ThrowsAsync<InvalidOperationException>(async () => await container.DisposeAsync());
        Assert.That(thrown, Is.SameAs(expectedException));
        Assert.That(order, Is.EqualTo(new[] { "d3", "d2", "d1" }));

        Assert.DoesNotThrowAsync(async () => await container.DisposeAsync());
        Assert.That(order, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task TestDisposeAsyncContinuesWhenMultipleDisposablesThrow()
    {
        var order = new List<string>();
        var ex1 = new InvalidOperationException("d1 failed");
        var ex3 = new InvalidOperationException("d3 failed");
        var ex4 = new InvalidOperationException("d4 failed");

        var asyncDisposable = Substitute.For<IAsyncDisposable>();
        asyncDisposable.DisposeAsync().Returns(_ =>
        {
            order.Add("d1");
            return new ValueTask(Task.FromException(ex1));
        });

        var disposable = Substitute.For<IDisposable>();
        disposable.When(x => x.Dispose()).Do(_ =>
        {
            order.Add("d3");
            throw ex3;
        });

        var container = await new DiContainerBindings().Build(CancellationToken.None);
        container.QueueAsyncDispose(asyncDisposable);
        container.QueueDispose(() => order.Add("d2"));
        container.QueueDispose(disposable);
        container.QueueAsyncDispose(async () =>
        {
            await Task.Yield();
            order.Add("d4");
            throw ex4;
        });

        var thrown = Assert.ThrowsAsync<AggregateException>(async () => await container.DisposeAsync())!;
        Assert.That(thrown.InnerExceptions, Has.Count.EqualTo(3));
        Assert.That(thrown.InnerExceptions[0], Is.SameAs(ex4));
        Assert.That(thrown.InnerExceptions[1], Is.SameAs(ex3));
        Assert.That(thrown.InnerExceptions[2], Is.SameAs(ex1));
        Assert.That(order, Is.EqualTo(new[] { "d4", "d3", "d2", "d1" }));

        Assert.DoesNotThrowAsync(async () => await container.DisposeAsync());
        Assert.That(order, Has.Count.EqualTo(4));
    }

    [Test]
    public async Task TestDisposeAsyncContinuesWhenCancellationTokenCancelThrows()
    {
        var cts = new CancellationTokenSource();
        var asyncDisposable = Substitute.For<IAsyncDisposable>();
        var cancelException = new InvalidOperationException("cancel failed");

        var container = await new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Build(CancellationToken.None);
        container.CancellationToken.Register(() => throw cancelException);
        container.QueueAsyncDispose(asyncDisposable);

        var thrown = Assert.ThrowsAsync<AggregateException>(async () => await container.DisposeAsync())!;
        Assert.That(thrown.InnerExceptions, Has.Count.EqualTo(1));
        Assert.That(thrown.InnerExceptions[0], Is.SameAs(cancelException));
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
        _ = asyncDisposable.Received(1).DisposeAsync();
    }

    [Test]
    public async Task TestDisposeAsyncWhenCtsCancelAndDisposableBothThrow()
    {
        var cts = new CancellationTokenSource();
        var asyncDisposable = Substitute.For<IAsyncDisposable>();
        var cancelException = new InvalidOperationException("cancel failed");
        var disposeException = new InvalidOperationException("dispose failed");
        asyncDisposable.DisposeAsync().Returns<ValueTask>(_ => throw disposeException);

        var container = await new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Build(CancellationToken.None);
        container.CancellationToken.Register(() => throw cancelException);
        container.QueueAsyncDispose(asyncDisposable);

        var thrown = Assert.ThrowsAsync<AggregateException>(async () => await container.DisposeAsync())!;
        Assert.That(thrown.InnerExceptions, Has.Count.EqualTo(2));
        Assert.That(thrown.InnerExceptions[0], Is.TypeOf<AggregateException>());
        Assert.That(((AggregateException)thrown.InnerExceptions[0]).InnerExceptions[0], Is.SameAs(cancelException));
        Assert.That(thrown.InnerExceptions[1], Is.SameAs(disposeException));
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
    }

    [Test]
    public async Task TestDisposeAsyncReentrancyFromCancellationTokenCallback()
    {
        var asyncDisposable = Substitute.For<IAsyncDisposable>();
        var callbackCount = 0;

        var container = await new DiContainerBindings().Build(CancellationToken.None);
        container.QueueAsyncDispose(asyncDisposable);
        container.CancellationToken.Register(() =>
        {
            callbackCount++;
            container.DisposeAsync().AsTask().GetAwaiter().GetResult();
        });

        await container.DisposeAsync();

        Assert.That(callbackCount, Is.EqualTo(1));
        _ = asyncDisposable.Received(1).DisposeAsync();
    }

    [Test]
    public async Task TestDisposeAsyncReentrancyFromDisposable()
    {
        var d1 = Substitute.For<IAsyncDisposable>();
        var d2 = Substitute.For<IAsyncDisposable>();

        var container = await new DiContainerBindings().Build(CancellationToken.None);
        d2.DisposeAsync().Returns(_ => container.DisposeAsync());
        container.QueueAsyncDispose(d1);
        container.QueueAsyncDispose(d2);

        await container.DisposeAsync();

        _ = d1.Received(1).DisposeAsync();
        _ = d2.Received(1).DisposeAsync();
    }

    [Test]
    public async Task TestDisposeAsyncContinuesWhenExternalCtsAlreadyDisposed()
    {
        var cts = new CancellationTokenSource();
        var asyncDisposable = Substitute.For<IAsyncDisposable>();

        var container = await new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Build(CancellationToken.None);
        container.QueueAsyncDispose(asyncDisposable);

        cts.Dispose();

        Assert.ThrowsAsync<ObjectDisposedException>(async () => await container.DisposeAsync());
        _ = asyncDisposable.Received(1).DisposeAsync();
    }

    [Test]
    public async Task TestDisposeAsyncThrowingFuncDoesNotReinvokeOnSecondDispose()
    {
        var invokeCount = 0;
        var expectedException = new InvalidOperationException("func failed");

        var container = await new DiContainerBindings().Build(CancellationToken.None);
        container.QueueAsyncDispose(async () =>
        {
            await Task.Yield();
            invokeCount++;
            throw expectedException;
        });

        var thrown = Assert.ThrowsAsync<InvalidOperationException>(async () => await container.DisposeAsync());
        Assert.That(thrown, Is.SameAs(expectedException));
        Assert.That(invokeCount, Is.EqualTo(1));

        Assert.DoesNotThrowAsync(async () => await container.DisposeAsync());
        Assert.That(invokeCount, Is.EqualTo(1));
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

    [Test]
    public async Task TestBindingsQueueDisposeDisposableOrder()
    {
        var action = Substitute.For<Action>();
        var queuedDisposable = Substitute.For<IA>();
        var boundDisposable = Substitute.For<IB>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.QueueDispose(action);
            b.QueueDispose(queuedDisposable);
            b.Bind<IB>().FromInstance(boundDisposable);
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Received.InOrder(() =>
        {
            boundDisposable.Dispose();
            queuedDisposable.Dispose();
            action.Invoke();
        });
    }

    private sealed class NonDisposableA { }
    private sealed class NonDisposableB { }

    [Test]
    public async Task TestDisposeOrder_IDisposableDependsOnCustomDispose()
    {
        var events = new List<string>();
        var a = new NonDisposableA();
        var bDisposable = Substitute.For<IB>();
        bDisposable.When(x => x.Dispose()).Do(_ => events.Add("B.Dispose"));

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableA>()
                .FromInstance(a)
                .Dispose(_ => events.Add("A.customDispose"));

            b.Bind<IB>()
                .FromMethod(c =>
                {
                    _ = c.Resolve<NonDisposableA>();
                    return bDisposable;
                })
                .DependsOn(d => d.ConstructorDependency<NonDisposableA>());
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[] { "B.Dispose", "A.customDispose" }));
    }

    [Test]
    public async Task TestDisposeOrder_IAsyncDisposableDependsOnCustomDisposeAsync()
    {
        var events = new List<string>();
        var a = new NonDisposableA();
        var bDisposable = Substitute.For<IAsyncB>();
        bDisposable.DisposeAsync().Returns(_ =>
        {
            events.Add("B.DisposeAsync");
            return default;
        });

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableA>()
                .FromInstance(a)
                .DisposeAsync(async _ =>
                {
                    await Task.Yield();
                    events.Add("A.customDisposeAsync");
                });

            b.Bind<IAsyncB>()
                .FromMethod(c =>
                {
                    _ = c.Resolve<NonDisposableA>();
                    return bDisposable;
                })
                .DependsOn(d => d.ConstructorDependency<NonDisposableA>());
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[] { "B.DisposeAsync", "A.customDisposeAsync" }));
    }

    [Test]
    public async Task TestDisposeOrder_CustomDisposeDependsOnIDisposableAndIAsyncDisposable()
    {
        var events = new List<string>();
        var aSync = Substitute.For<IA>();
        aSync.When(x => x.Dispose()).Do(_ => events.Add("A.Dispose"));
        var aAsync = Substitute.For<IAsyncA>();
        aAsync.DisposeAsync().Returns(_ =>
        {
            events.Add("A.DisposeAsync");
            return default;
        });

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IA>().FromInstance(aSync);
            b.Bind<IAsyncA>().FromInstance(aAsync);

            b.Bind<NonDisposableA>()
                .FromMethod(c =>
                {
                    _ = c.Resolve<IA>();
                    return new NonDisposableA();
                })
                .DependsOn(d => d.ConstructorDependency<IA>())
                .Dispose(_ => events.Add("B1.customDispose"));

            b.Bind<NonDisposableB>()
                .FromMethod(c =>
                {
                    _ = c.Resolve<IAsyncA>();
                    return new NonDisposableB();
                })
                .DependsOn(d => d.ConstructorDependency<IAsyncA>())
                .DisposeAsync(_ =>
                {
                    events.Add("B2.customDisposeAsync");
                    return default;
                });
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Assert.That(events.IndexOf("B1.customDispose"), Is.LessThan(events.IndexOf("A.Dispose")));
        Assert.That(events.IndexOf("B2.customDisposeAsync"), Is.LessThan(events.IndexOf("A.DisposeAsync")));
    }

    [Test]
    public async Task TestDisposeOrder_SameBindingWithIDisposableAndMultipleCustomDisposers()
    {
        var events = new List<string>();
        var a = Substitute.For<IA>();
        a.When(x => x.Dispose()).Do(_ => events.Add("A.Dispose"));
        var bAsync = Substitute.For<IAsyncB>();
        bAsync.DisposeAsync().Returns(_ =>
        {
            events.Add("B.DisposeAsync");
            return default;
        });

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IA>()
                .FromInstance(a)
                .Dispose(_ => events.Add("A.custom1"))
                .DisposeAsync(_ =>
                {
                    events.Add("A.custom2");
                    return default;
                });

            b.Bind<IAsyncB>()
                .FromMethod(c =>
                {
                    _ = c.Resolve<IA>();
                    return bAsync;
                })
                .DependsOn(d => d.ConstructorDependency<IA>())
                .Dispose(_ => events.Add("B.custom1"))
                .DisposeAsync(_ =>
                {
                    events.Add("B.custom2");
                    return default;
                });
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[]
        {
            "B.custom2",
            "B.custom1",
            "B.DisposeAsync",
            "A.custom2",
            "A.custom1",
            "A.Dispose",
        }));
    }

    [Test]
    public async Task TestDisposeOrder_FluentOrderIndependent_BeforeFromAndInject()
    {
        var events = new List<string>();
        var a = new NonDisposableA();
        var bInstance = new NonDisposableB();
        var cDisposable = Substitute.For<IB>();
        cDisposable.When(x => x.Dispose()).Do(_ => events.Add("C.Dispose"));

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableA>()
                .Dispose(_ => events.Add("A.customDispose"))
                .Inject((_, _) => events.Add("A.inject"))
                .FromInstance(a);

            b.Bind<NonDisposableB>()
                .Dispose(_ => events.Add("B.customDispose"))
                .DependsOn(d => d.ConstructorDependency<NonDisposableA>())
                .FromMethodAsync(async (_, ct) =>
                {
                    await Task.Yield();
                    return bInstance;
                });

            b.Bind<IB>()
                .Dispose(_ => events.Add("C.customDispose"))
                .DependsOn(d => d.ConstructorDependency<NonDisposableB>())
                .FromMethod(c =>
                {
                    _ = c.Resolve<NonDisposableB>();
                    return cDisposable;
                });
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[] { "A.inject" }));
        events.Clear();

        await container.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[]
        {
            "C.customDispose",
            "C.Dispose",
            "B.customDispose",
            "A.customDispose",
        }));
    }

    [Test]
    public void TestPartialInitializeCreateFailure_InvokesCustomDisposersForAlreadyCreatedBindings()
    {
        var events = new List<string>();
        var a = new NonDisposableA();

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableA>()
                .FromInstance(a)
                .Dispose(_ => events.Add("A.customSync"))
                .DisposeAsync(async _ =>
                {
                    await Task.Yield();
                    events.Add("A.customAsync");
                });

            b.Bind<NonDisposableB>()
                .FromMethodAsync(async (c, ct) =>
                {
                    _ = c.Resolve<NonDisposableA>();
                    await Task.Yield();
                    throw new InvalidOperationException("create boom");
                })
                .DependsOn(d => d.ConstructorDependency<NonDisposableA>())
                .Dispose(_ => events.Add("B.shouldNotRun"));
        });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(ex!.Message, Is.EqualTo("create boom"));
        Assert.That(events, Is.EqualTo(new[] { "A.customAsync", "A.customSync" }));
    }

    [Test]
    public async Task TestDisposeObjectContextDelegates_ResolveConstructorDependenciesAndPreserveOrder()
    {
        var events = new List<string>();
        var dep = Substitute.For<IA>();
        dep.When(x => x.Dispose()).Do(_ => events.Add("Dep.Dispose"));
        var a = new NonDisposableA();
        var bInstance = new NonDisposableB();
        IA? resolvedInSync = null;
        IA? resolvedInAsync = null;

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IA>().FromInstance(dep);

            b.Bind<NonDisposableA>()
                .FromInstance(a)
                .DependsOn(d => d.ConstructorDependency<IA>())
                .Dispose((_, c) =>
                {
                    resolvedInSync = c.Resolve<IA>();
                    return () => events.Add("A.contextDispose");
                });

            b.Bind<NonDisposableB>()
                .FromInstance(bInstance)
                .DependsOn(d => d.ConstructorDependency<NonDisposableA>())
                .DisposeAsync((_, c) =>
                {
                    resolvedInAsync = c.Resolve<IA>();
                    return async () =>
                    {
                        await Task.Yield();
                        events.Add("B.contextDisposeAsync");
                    };
                });
        }).Build(CancellationToken.None);

        Assert.That(resolvedInSync, Is.SameAs(dep));
        Assert.That(resolvedInAsync, Is.SameAs(dep));

        await container.DisposeAsync();

        Assert.That(events, Is.EqualTo(new[] { "B.contextDisposeAsync", "A.contextDispose", "Dep.Dispose" }));
    }

    [Test]
    public async Task TestResolveInstanceHelpers_WorkWithCustomDisposeBeforeOrAfterFromInstance()
    {
        var events = new List<string>();
        var instanceA = new NonDisposableA();
        var instanceB = new NonDisposableB();

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableA>()
                .FromInstance(instanceA)
                .Dispose(_ => events.Add("A.dispose"));

            b.Bind<NonDisposableB>()
                .Dispose(_ => events.Add("B.dispose"))
                .FromInstance(instanceB);

            Assert.That(b.ResolveInstance<NonDisposableA>(), Is.SameAs(instanceA));
            Assert.That(b.TryResolveInstance<NonDisposableA>(out var tryA), Is.True);
            Assert.That(tryA, Is.SameAs(instanceA));
            Assert.That(b.ResolveInstanceNullable<NonDisposableA>(), Is.SameAs(instanceA));

            Assert.That(b.ResolveInstance<NonDisposableB>(), Is.SameAs(instanceB));
            Assert.That(b.TryResolveInstance<NonDisposableB>(out var tryB), Is.True);
            Assert.That(tryB, Is.SameAs(instanceB));
            Assert.That(b.ResolveInstanceNullable<NonDisposableB>(), Is.SameAs(instanceB));
        });

        await using var container = await bindings.Build(CancellationToken.None);
        await container.DisposeAsync();

        Assert.That(events, Is.EquivalentTo(new[] { "A.dispose", "B.dispose" }));
    }

    [Test]
    public async Task TestGetFromDelegateNullableHelpers_WorkWithCustomDisposeBeforeOrAfterFromMethod()
    {
        FromDelegate syncFactory = _ => new NonDisposableA();
        FromAsyncDelegate asyncFactory = (_, _) => Task.FromResult<object?>(new NonDisposableB());

        var bindings = new DiContainerBindings().Install(b =>
        {
            var bindingA = b.Bind<NonDisposableA>()
                .Dispose(_ => { })
                .FromMethod(syncFactory);

            var bindingB = b.Bind<NonDisposableB>()
                .FromMethodAsync(asyncFactory)
                .Dispose(_ => { });

            Assert.That(bindingA.GetFromDelegateNullable(), Is.SameAs(syncFactory));
            Assert.That(bindingA.GetFromAsyncDelegateNullable(), Is.Null);
            Assert.That(bindingB.GetFromAsyncDelegateNullable(), Is.SameAs(asyncFactory));
            Assert.That(bindingB.GetFromDelegateNullable(), Is.Null);
        });

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(container.Resolve<NonDisposableA>(), Is.Not.Null);
        Assert.That(container.Resolve<NonDisposableB>(), Is.Not.Null);
    }

    [Test]
    public void TestDisposeWithoutFrom_ThrowsInvalidOperationException()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableA>().Dispose(_ => { });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
    }

    [Test]
    public void TestResolveUncreatedBindingWithCustomDispose_DoesNotLeakDelegate()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableA>()
                .FromMethod(c =>
                {
                    // Intentionally omit DependsOn<NonDisposableB>() so B is not yet created
                    _ = c.Resolve<NonDisposableB>();
                    return new NonDisposableA();
                });

            b.Bind<NonDisposableB>()
                .FromInstance(new NonDisposableB())
                .Dispose(_ => { });
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
    }

    [Test]
    public async Task TestResolveAllUncreatedBindingWithCustomDispose_DoesNotLeakDelegate()
    {
        IReadOnlyList<NonDisposableB>? resolvedAll = null;

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableA>()
                .FromMethod(c =>
                {
                    resolvedAll = c.ResolveAll<NonDisposableB>();
                    return new NonDisposableA();
                });

            b.Bind<NonDisposableB>()
                .FromInstance(new NonDisposableB())
                .Dispose(_ => { });
        }).Build(CancellationToken.None);

        Assert.That(resolvedAll, Is.Not.Null);
        Assert.That(resolvedAll, Has.Count.EqualTo(1));
        Assert.That(resolvedAll![0], Is.Null);
    }
}