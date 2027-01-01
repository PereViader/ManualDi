using NSubstitute;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Threading;

namespace ManualDi.Sync.Tests;

public class TestDiContainerBindingsError
{
    private class BuildException : Exception { }
    private class DisposeException : Exception { }

    private sealed class TrackingDisposable(string name, List<string> events) : IDisposable
    {
        public void Dispose() => events.Add(name);
    }

    private sealed class ThrowingDisposable(Exception exception) : IDisposable
    {
        public void Dispose() => throw exception;
    }

    [Test]
    public void TestBuildExceptionAndDisposeException()
    {
        var buildException = new BuildException();
        var disposeException = new DisposeException();

        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueInitialize(_ => throw buildException);
                b.QueueDispose(() => throw disposeException);
            });

        var aggregateException = Assert.Throws<AggregateException>(() => bindings.Build())!;
        Assert.That(aggregateException.InnerExceptions, Has.Count.EqualTo(2));
        Assert.That(aggregateException.InnerExceptions[0], Is.SameAs(buildException));
        Assert.That(aggregateException.InnerExceptions[1], Is.SameAs(disposeException));
    }

    [Test]
    public void TestBuildExceptionAndMultipleDisposeExceptions()
    {
        var buildException = new BuildException();
        var disposeException1 = new DisposeException();
        var disposeException2 = new DisposeException();
        var disposed = false;

        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueInitialize(_ => throw buildException);
                b.QueueDispose(() => throw disposeException1);
                b.QueueDispose(() => disposed = true);
                b.QueueDispose(() => throw disposeException2);
            });

        var aggregateException = Assert.Throws<AggregateException>(() => bindings.Build())!;
        Assert.That(disposed, Is.True);
        Assert.That(aggregateException.InnerExceptions, Has.Count.EqualTo(2));
        Assert.That(aggregateException.InnerExceptions[0], Is.SameAs(buildException));

        var innerDisposeAggregate = aggregateException.InnerExceptions[1] as AggregateException;
        Assert.That(innerDisposeAggregate, Is.Not.Null);
        Assert.That(innerDisposeAggregate!.InnerExceptions, Has.Count.EqualTo(2));
        Assert.That(innerDisposeAggregate.InnerExceptions[0], Is.SameAs(disposeException2));
        Assert.That(innerDisposeAggregate.InnerExceptions[1], Is.SameAs(disposeException1));
    }

    [Test]
    public void TestBuildExceptionNoDisposeException()
    {
        var buildException = new BuildException();
        var disposeAction = Substitute.For<Action>();

        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueInitialize(_ => throw buildException);
                b.QueueDispose(disposeAction);
            });

        var thrownException = Assert.Throws<BuildException>(() => bindings.Build());
        Assert.That(thrownException, Is.SameAs(buildException));
        disposeAction.Received(1).Invoke();
    }

    [Test]
    public void TestBuildRollback_WhenFromMethodThrows_DisposesEarlierBindingsAndCtsInReverseOrder()
    {
        var events = new List<string>();
        using var cts = new CancellationTokenSource();
        var buildException = new BuildException();
        var thirdCreated = false;

        var bindings = new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Install(b =>
            {
                b.QueueDispose(() => events.Add("queue_dispose"));
                b.Bind<TrackingDisposable>()
                    .FromMethod(_ => new TrackingDisposable("b1_dispose", events))
                    .Dispose((_, _) => events.Add("b1_custom_dispose"));
                b.Bind<string>().FromMethod(_ => throw buildException);
                b.Bind<object>().FromMethod(_ =>
                {
                    thirdCreated = true;
                    return new object();
                });
            });

        var thrown = Assert.Throws<BuildException>(() => bindings.Build());
        Assert.That(thrown, Is.SameAs(buildException));
        Assert.That(thirdCreated, Is.False);
        Assert.That(events, Is.EqualTo(new[] { "b1_dispose", "b1_custom_dispose", "queue_dispose" }));
        Assert.That(cts.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
    }

    [Test]
    public void TestBuildRollback_WhenBindingInjectThrows_RollsBackEarlierBindingsAndCts()
    {
        var events = new List<string>();
        using var cts = new CancellationTokenSource();
        var buildException = new BuildException();

        var bindings = new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Install(b =>
            {
                b.QueueDispose(() => events.Add("queue_dispose"));
                b.Bind<TrackingDisposable>().FromMethod(_ => new TrackingDisposable("b1", events));
                b.Bind<object>()
                    .FromInstance(new object())
                    .Inject((_, _) => throw buildException);
            });

        var thrown = Assert.Throws<BuildException>(() => bindings.Build());
        Assert.That(thrown, Is.SameAs(buildException));
        Assert.That(events, Is.EqualTo(new[] { "b1", "queue_dispose" }));
        Assert.That(cts.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
    }

    [TestCase("binding_initialize")]
    [TestCase("queue_injection")]
    [TestCase("queue_startup")]
    public void TestBuildRollback_WhenPostCreatePhaseThrows_DisposesAllCreatedBindingsAndCtsInReverseOrder(string failPhase)
    {
        var events = new List<string>();
        using var cts = new CancellationTokenSource();
        var buildException = new BuildException();

        var bindings = new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Install(b =>
            {
                b.QueueDispose(() => events.Add("queue_dispose"));
                b.Bind<TrackingDisposable>()
                    .FromMethod(_ => new TrackingDisposable("b1", events));
                var second = b.Bind<string>()
                    .FromMethod(_ => "b2_instance")
                    .Dispose((_, _) => events.Add("b2_custom"));

                if (failPhase == "binding_initialize")
                {
                    second.Initialize((_, _) => throw buildException);
                }
                else if (failPhase == "queue_injection")
                {
                    b.QueueInject(_ => throw buildException);
                }
                else
                {
                    b.QueueStartup(_ => throw buildException);
                }
            });

        var thrown = Assert.Throws<BuildException>(() => bindings.Build());
        Assert.That(thrown, Is.SameAs(buildException));
        Assert.That(events, Is.EqualTo(new[] { "b2_custom", "b1", "queue_dispose" }));
        Assert.That(cts.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
    }

    [Test]
    public void TestBuildRollback_WhenMissingFromDelegateOrNullFactory_ThrowsAndRollsBack()
    {
        var eventsMissing = new List<string>();
        using var ctsMissing = new CancellationTokenSource();
        var missingBindings = new DiContainerBindings()
            .WithCancellationTokenSource(ctsMissing)
            .Install(b =>
            {
                b.Bind<TrackingDisposable>().FromMethod(_ => new TrackingDisposable("b1", eventsMissing));
                b.Bind<string>();
            });

        var missingEx = Assert.Throws<InvalidOperationException>(() => missingBindings.Build());
        Assert.That(missingEx!.Message, Is.EqualTo($"The from delegate for Binding with Concrete type {typeof(string)} is null"));
        Assert.That(eventsMissing, Is.EqualTo(new[] { "b1" }));
        Assert.That(ctsMissing.IsCancellationRequested, Is.True);

        var eventsNull = new List<string>();
        using var ctsNull = new CancellationTokenSource();
        var nullBindings = new DiContainerBindings()
            .WithCancellationTokenSource(ctsNull)
            .Install(b =>
            {
                b.Bind<TrackingDisposable>().FromMethod(_ => new TrackingDisposable("b1", eventsNull));
                b.Bind<string>().FromMethod(_ => null!);
            });

        var nullEx = Assert.Throws<InvalidOperationException>(() => nullBindings.Build());
        Assert.That(nullEx!.Message, Is.EqualTo($"Could not create object for Binding with Concrete type {typeof(string)}"));
        Assert.That(eventsNull, Is.EqualTo(new[] { "b1" }));
        Assert.That(ctsNull.IsCancellationRequested, Is.True);
    }

    [Test]
    public void TestBuildRollback_WhenBindingDisposeThrowsDuringBuildFailure_ThrowsAggregateException()
    {
        var buildException = new BuildException();
        var disposeException = new DisposeException();

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<ThrowingDisposable>().FromMethod(_ => new ThrowingDisposable(disposeException));
            b.QueueStartup(_ => throw buildException);
        });

        var aggregate = Assert.Throws<AggregateException>(() => bindings.Build())!;
        Assert.That(aggregate.InnerExceptions, Has.Count.EqualTo(2));
        Assert.That(aggregate.InnerExceptions[0], Is.SameAs(buildException));
        Assert.That(aggregate.InnerExceptions[1], Is.SameAs(disposeException));
    }

    [Test]
    public void TestBuild_CalledTwice_ThrowsInvalidOperationException()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("value");
        });

        using var container = bindings.Build();
        Assert.Throws<InvalidOperationException>(() => bindings.Build());
        Assert.That(container.Resolve<string>(), Is.EqualTo("value"));
    }

    [Test]
    public void TestBuild_CalledTwiceAfterBuildFailure_ThrowsInvalidOperationException()
    {
        var buildException = new BuildException();
        var initializeCalls = 0;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.QueueInitialize(_ =>
            {
                initializeCalls++;
                throw buildException;
            });
        });

        var firstException = Assert.Throws<BuildException>(() => bindings.Build());
        Assert.That(firstException, Is.SameAs(buildException));
        Assert.That(initializeCalls, Is.EqualTo(1));

        Assert.Throws<InvalidOperationException>(() => bindings.Build());
        Assert.That(initializeCalls, Is.EqualTo(1));
    }

    [Test]
    public void TestBindSubContainer_CallingBuildInsideInstall_ThrowsInvalidOperationException()
    {
        IDiContainer? manuallyBuiltSubContainer = null;
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
            {
                new DiContainerBindings().Install(b =>
                {
                    b.BindSubContainer<object>(sub =>
                    {
                        sub.Bind<object>().FromInstance(new object());
                        manuallyBuiltSubContainer = sub.Build();
                    });
                });
            });
        }
        finally
        {
            manuallyBuiltSubContainer?.Dispose();
        }
    }

    [Test]
    public void TestBindSubContainer_CallingBuildOnCapturedSubBindings_ThrowsInvalidOperationException()
    {
        DiContainerBindings? capturedSub = null;
        DiContainerBindings? capturedIsolatedSub = null;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<string>(sub =>
            {
                capturedSub = sub;
                sub.Bind<string>().FromInstance("sub");
            });
            b.BindIsolatedSubContainer<object>(sub =>
            {
                capturedIsolatedSub = sub;
                sub.Bind<object>().FromInstance(new object());
            });
        });

        Assert.That(capturedSub, Is.Not.Null);
        Assert.That(capturedIsolatedSub, Is.Not.Null);
        Assert.Throws<InvalidOperationException>(() => capturedSub!.Build());
        Assert.Throws<InvalidOperationException>(() => capturedIsolatedSub!.Build());

        using var container = bindings.Build();
        Assert.That(container.Resolve<string>(), Is.EqualTo("sub"));
        Assert.That(container.Resolve<object>(), Is.Not.Null);

        Assert.Throws<InvalidOperationException>(() => capturedSub!.Build());
        Assert.Throws<InvalidOperationException>(() => capturedIsolatedSub!.Build());
    }
}
