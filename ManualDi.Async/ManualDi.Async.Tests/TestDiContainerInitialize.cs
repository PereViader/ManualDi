using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerInitialize
{
    private sealed class CustomInitializeException : Exception { }

    public sealed class SyncAndAsyncInitLog
    {
        public List<string> Events { get; } = [];
    }

    [ManualDi]
    public sealed class SyncAndAsyncInitializable(SyncAndAsyncInitLog log)
    {
        public CancellationToken ReceivedToken { get; private set; }

        public void Initialize()
        {
            log.Events.Add("sync");
        }

        public async Task InitializeAsync(CancellationToken ct)
        {
            ReceivedToken = ct;
            log.Events.Add("async_start");
            await Task.Yield();
            log.Events.Add("async_end");
        }
    }

    [Test]
    public async Task TestInitialize()
    {
        var instance = new object();
        var initializationDelegate = Substitute.For<InitializeDelegate<object>>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .Initialize(initializationDelegate);
        }).Build(CancellationToken.None);
        
        initializationDelegate.Received(1).Invoke(Arg.Is(instance));
    }

    [Test]
    public async Task TestInitializeThenInitializeAsync_ExecutesInOrderAndAwaitsAsync()
    {
        var instance = new object();
        var events = new List<string>();
        var asyncStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cts = new CancellationTokenSource();
        CancellationToken receivedToken = default;

        var buildTask = new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .Initialize(o =>
                {
                    Assert.That(o, Is.SameAs(instance));
                    events.Add("sync");
                })
                .InitializeAsync(async (o, ct) =>
                {
                    Assert.That(o, Is.SameAs(instance));
                    receivedToken = ct;
                    events.Add("async_start");
                    asyncStarted.SetResult();
                    await gate.Task;
                    events.Add("async_end");
                });
        }).Build(cts.Token).AsTask();

        await asyncStarted.Task;
        Assert.That(buildTask.IsCompleted, Is.False);
        Assert.That(events, Is.EqualTo(new[] { "sync", "async_start" }));

        gate.SetResult();
        await using var container = await buildTask;

        Assert.That(receivedToken.CanBeCanceled, Is.True);
        Assert.That(events, Is.EqualTo(new[] { "sync", "async_start", "async_end" }));
    }

    [Test]
    public async Task TestInitializeMultipleThenInitializeAsync_ExecutesAllInOrder()
    {
        var events = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(new object())
                .Initialize(_ => events.Add("sync1"))
                .Initialize(_ => events.Add("sync2"))
                .InitializeAsync((_, _) =>
                {
                    events.Add("async");
                    return Task.CompletedTask;
                });
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[] { "sync1", "sync2", "async" }));
    }

    [Test]
    public async Task TestInitializeThenInitializeAsyncThenInitialize_AwaitsAsyncBeforeSubsequentSync()
    {
        var events = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(new object())
                .Initialize(_ => events.Add("sync1"))
                .InitializeAsync(async (_, _) =>
                {
                    events.Add("async_start");
                    await Task.Yield();
                    events.Add("async_end");
                })
                .Initialize(_ => events.Add("sync2"));
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[] { "sync1", "async_start", "async_end", "sync2" }));
    }

    [Test]
    public async Task TestInitializeThenInitializeAsyncThenInitializeAsync_AwaitsEachInOrder()
    {
        var events = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(new object())
                .Initialize(_ => events.Add("sync"))
                .InitializeAsync(async (_, _) =>
                {
                    events.Add("async1_start");
                    await Task.Yield();
                    events.Add("async1_end");
                })
                .InitializeAsync(async (_, _) =>
                {
                    events.Add("async2_start");
                    await Task.Yield();
                    events.Add("async2_end");
                });
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[] { "sync", "async1_start", "async1_end", "async2_start", "async2_end" }));
    }

    [Test]
    public void TestInitializeThenInitializeAsync_WhenSyncThrows_DoesNotInvokeAsyncAndDisposes()
    {
        var expected = new CustomInitializeException();
        var asyncCalled = false;
        var disposed = false;

        var thrown = Assert.ThrowsAsync<CustomInitializeException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.QueueDispose(() => disposed = true);
                b.Bind<object>()
                    .FromInstance(new object())
                    .Initialize(_ => throw expected)
                    .InitializeAsync((_, _) =>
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
    public void TestInitializeThenInitializeAsync_WhenAsyncThrows_PropagatesAndDisposes(bool throwSynchronously)
    {
        var expected = new CustomInitializeException();
        var syncCalled = false;
        var disposed = false;

        var thrown = Assert.ThrowsAsync<CustomInitializeException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.QueueDispose(() => disposed = true);
                b.Bind<object>()
                    .FromInstance(new object())
                    .Initialize(_ => syncCalled = true)
                    .InitializeAsync(throwSynchronously
                        ? (_, _) => throw expected
                        : async (_, _) =>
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

    [Test]
    public async Task TestSourceGeneratedSyncAndAsyncInitialize_ExecutesSyncThenAsync()
    {
        var log = new SyncAndAsyncInitLog();
        using var cts = new CancellationTokenSource();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<SyncAndAsyncInitLog>().FromInstance(log);
            b.Bind<SyncAndAsyncInitializable>().Default().FromConstructor();
        }).Build(cts.Token);

        var instance = container.Resolve<SyncAndAsyncInitializable>();
        Assert.That(log.Events, Is.EqualTo(new[] { "sync", "async_start", "async_end" }));
        Assert.That(instance.ReceivedToken.CanBeCanceled, Is.True);
    }
}