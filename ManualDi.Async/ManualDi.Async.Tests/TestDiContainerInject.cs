using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerInject
{
    private sealed class CustomInjectException : Exception { }

    [Test]
    public async Task TestInject()
    {
        var instance = new object();
        var injectMethod = Substitute.For<InjectDelegate>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .Inject(injectMethod)
                .Inject(injectMethod);
        }).Build(CancellationToken.None);

        _ = container.Resolve<object>();

        injectMethod.Received(2).Invoke(Arg.Is(instance), Arg.Is(container));
    }

    [Test]
    public async Task TestInjectThenInjectAsync_ExecutesInOrderAndAwaitsAsyncBeforeInitialize()
    {
        var instance = new object();
        var events = new List<string>();
        var asyncStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cts = new CancellationTokenSource();
        IDiContainer? receivedContainer = null;
        CancellationToken receivedToken = default;

        var buildTask = new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .Inject((o, c) =>
                {
                    Assert.That(o, Is.SameAs(instance));
                    Assert.That(c, Is.Not.Null);
                    events.Add("sync");
                })
                .InjectAsync(async (o, c, ct) =>
                {
                    Assert.That(o, Is.SameAs(instance));
                    receivedContainer = c;
                    receivedToken = ct;
                    events.Add("async_start");
                    asyncStarted.SetResult();
                    await gate.Task;
                    events.Add("async_end");
                })
                .Initialize(_ => events.Add("initialize"));
        }).Build(cts.Token).AsTask();

        await asyncStarted.Task;
        Assert.That(buildTask.IsCompleted, Is.False);
        Assert.That(events, Is.EqualTo(new[] { "sync", "async_start" }));

        gate.SetResult();
        await using var container = await buildTask;

        Assert.That(receivedContainer, Is.SameAs(container));
        Assert.That(receivedToken.CanBeCanceled, Is.True);
        Assert.That(events, Is.EqualTo(new[] { "sync", "async_start", "async_end", "initialize" }));
    }

    [Test]
    public async Task TestInjectMultipleThenInjectAsync_ExecutesAllInOrder()
    {
        var events = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(new object())
                .Inject((_, _) => events.Add("sync1"))
                .Inject((_, _) => events.Add("sync2"))
                .InjectAsync((_, _, _) =>
                {
                    events.Add("async");
                    return Task.CompletedTask;
                });
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[] { "sync1", "sync2", "async" }));
    }

    [Test]
    public async Task TestInjectThenInjectAsyncThenInject_AwaitsAsyncBeforeSubsequentSync()
    {
        var events = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(new object())
                .Inject((_, _) => events.Add("sync1"))
                .InjectAsync(async (_, _, _) =>
                {
                    events.Add("async_start");
                    await Task.Yield();
                    events.Add("async_end");
                })
                .Inject((_, _) => events.Add("sync2"));
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[] { "sync1", "async_start", "async_end", "sync2" }));
    }

    [Test]
    public async Task TestInjectThenInjectAsyncThenInjectAsync_AwaitsEachInOrder()
    {
        var events = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(new object())
                .Inject((_, _) => events.Add("sync"))
                .InjectAsync(async (_, _, _) =>
                {
                    events.Add("async1_start");
                    await Task.Yield();
                    events.Add("async1_end");
                })
                .InjectAsync(async (_, _, _) =>
                {
                    events.Add("async2_start");
                    await Task.Yield();
                    events.Add("async2_end");
                });
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[] { "sync", "async1_start", "async1_end", "async2_start", "async2_end" }));
    }

    [Test]
    public void TestInjectThenInjectAsync_WhenSyncThrows_DoesNotInvokeAsyncAndDisposes()
    {
        var expected = new CustomInjectException();
        var asyncCalled = false;
        var disposed = false;

        var thrown = Assert.ThrowsAsync<CustomInjectException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.QueueDispose(() => disposed = true);
                b.Bind<object>()
                    .FromInstance(new object())
                    .Inject((_, _) => throw expected)
                    .InjectAsync((_, _, _) =>
                    {
                        asyncCalled = true;
                        return Task.CompletedTask;
                    });
            }).Build(CancellationToken.None);
        });

        Assert.That(thrown, Is.SameAs(expected));
        Assert.That(asyncCalled, Is.False);
        Assert.That(disposed, Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void TestInjectThenInjectAsync_WhenAsyncThrows_PropagatesAndDisposes(bool throwSynchronously)
    {
        var expected = new CustomInjectException();
        var syncCalled = false;
        var disposed = false;

        var thrown = Assert.ThrowsAsync<CustomInjectException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.QueueDispose(() => disposed = true);
                b.Bind<object>()
                    .FromInstance(new object())
                    .Inject((_, _) => syncCalled = true)
                    .InjectAsync(throwSynchronously
                        ? (_, _, _) => throw expected
                        : async (_, _, _) =>
                        {
                            await Task.Yield();
                            throw expected;
                        });
            }).Build(CancellationToken.None);
        });

        Assert.That(thrown, Is.SameAs(expected));
        Assert.That(syncCalled, Is.True);
        Assert.That(disposed, Is.True);
    }
}