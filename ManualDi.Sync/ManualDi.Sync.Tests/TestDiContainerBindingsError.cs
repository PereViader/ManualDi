using NSubstitute;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;

namespace ManualDi.Sync.Tests;

public class TestDiContainerBindingsError
{
    private class BuildException : Exception { }
    private class DisposeException : Exception { }
    private sealed class CycleA;
    private sealed class CycleB;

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
    public void TestFailureDebugReportNotAttachedWhenDisabled()
    {
        var buildException = new BuildException();

        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<string>().FromInstance("ok");
                b.QueueInitialize(_ => throw buildException);
            });

        var thrownException = Assert.Throws<BuildException>(() => bindings.Build())!;
        Assert.That(thrownException, Is.SameAs(buildException));
        Assert.That(thrownException.Data.Contains(DiContainer.FailureDebugReportKey), Is.False);
    }

    [Test]
    public void TestFailureDebugReportAttached()
    {
        var buildException = new BuildException();

        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<string>().FromInstance("ok");
                b.QueueInitialize(_ => throw buildException);
            })
            .WithFailureDebugReport();

        var thrownException = Assert.Throws<BuildException>(() => bindings.Build())!;
        Assert.That(thrownException, Is.SameAs(buildException));
        Assert.That(thrownException.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
        var report = thrownException.Data[DiContainer.FailureDebugReportKey] as string;
        Assert.That(report, Does.Contain("Concrete: System.String"));
    }

    [Test]
    public void TestNestedBuildWithFailureDebugReportDoesNotCrashAndDisposesOuterContainer()
    {
        var innerException = new BuildException();
        var outerDisposed = false;
        var innerDisposed = false;

        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.QueueDispose(() => outerDisposed = true);
                b.Bind<object>().FromMethod(_ =>
                {
                    new DiContainerBindings()
                        .WithFailureDebugReport()
                        .Install(sub =>
                        {
                            sub.QueueDispose(() => innerDisposed = true);
                            sub.Bind<string>().FromMethod(_ => throw innerException);
                        })
                        .Build();
                    return new object();
                });
            });

        var thrownException = Assert.Throws<BuildException>(() => bindings.Build())!;
        Assert.That(thrownException, Is.SameAs(innerException));
        Assert.That(innerDisposed, Is.True);
        Assert.That(outerDisposed, Is.True);
        Assert.That(thrownException.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
        var report = thrownException.Data[DiContainer.FailureDebugReportKey] as string;
        Assert.That(report, Does.Contain("System.String"));
    }

    [Test]
    public void TestPrePopulatedFailureDebugReportKeyDoesNotCrashAndDisposesContainer()
    {
        var buildException = new BuildException();
        const string existingReport = "existing-report";
        buildException.Data[DiContainer.FailureDebugReportKey] = existingReport;
        var disposed = false;

        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.QueueDispose(() => disposed = true);
                b.QueueInitialize(_ => throw buildException);
            });

        var thrownException = Assert.Throws<BuildException>(() => bindings.Build())!;
        Assert.That(thrownException, Is.SameAs(buildException));
        Assert.That(disposed, Is.True);
        Assert.That(thrownException.Data[DiContainer.FailureDebugReportKey], Is.EqualTo(existingReport));
    }

    private sealed class ReadOnlyDataException : Exception
    {
        private sealed class ReadOnlyDictionary : Dictionary<object, object>, IDictionary
        {
            bool IDictionary.IsReadOnly => true;
        }

        public override IDictionary Data { get; } = new ReadOnlyDictionary();
    }

    [Test]
    public void TestReadOnlyExceptionDataDoesNotCrashAndDisposesContainer()
    {
        var buildException = new ReadOnlyDataException();
        var disposed = false;

        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.QueueDispose(() => disposed = true);
                b.QueueInitialize(_ => throw buildException);
            });

        var thrownException = Assert.Throws<ReadOnlyDataException>(() => bindings.Build())!;
        Assert.That(thrownException, Is.SameAs(buildException));
        Assert.That(disposed, Is.True);
    }

    [Test]
    public void TestSubContainerFailureInCreateDisposesSubAndOuterResourcesAndAttachesReport()
    {
        var outerDisposable = Substitute.For<IDisposable>();
        var subDisposable = Substitute.For<IDisposable>();
        var subCts = new CancellationTokenSource();
        var expectedException = new BuildException();

        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.Bind<IDisposable>().FromInstance(outerDisposable);
                b.BindSubContainer<object>(sub =>
                {
                    sub.WithCancellationTokenSource(subCts);
                    sub.Bind<IDisposable>().FromInstance(subDisposable);
                    sub.Bind<object>().FromMethod(c =>
                    {
                        _ = c.Resolve<IDisposable>();
                        throw expectedException;
                    });
                });
            });

        var thrownException = Assert.Throws<BuildException>(() => bindings.Build())!;
        Assert.That(thrownException, Is.SameAs(expectedException));
        subDisposable.Received(1).Dispose();
        outerDisposable.Received(1).Dispose();
        Assert.That(subCts.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCts.Token);
        Assert.That(thrownException.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
    }

    [Test]
    public void TestMissingDependencyWithFailureDebugReportDisposesQueuedDisposablesAndCts()
    {
        var cts = new CancellationTokenSource();
        var disposed = false;

        var bindings = new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.QueueDispose(() => disposed = true);
                b.Bind<object>().FromMethod(c => c.Resolve<string>());
            });

        var thrown = Assert.Throws<InvalidOperationException>(() => bindings.Build())!;
        Assert.That(disposed, Is.True);
        Assert.That(cts.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
        Assert.That(thrown.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
        var report = thrown.Data[DiContainer.FailureDebugReportKey] as string;
        Assert.That(report, Does.Contain("Concrete: System.Object"));
    }

    [Test]
    public void TestCircularDependencyWithFailureDebugReport()
    {
        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.Bind<CycleA>().FromMethod(c => { _ = c.Resolve<CycleB>(); return new CycleA(); });
                b.Bind<CycleB>().FromMethod(c => { _ = c.Resolve<CycleA>(); return new CycleB(); });
            });

        var thrown = Assert.Throws<InvalidOperationException>(() => bindings.Build())!;
        Assert.That(thrown.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
        var report = thrown.Data[DiContainer.FailureDebugReportKey] as string;
        Assert.That(report, Does.Contain("CycleB"));
        Assert.That(report, Does.Contain("CycleA"));
    }

    [Test]
    public void TestGetFailureDebugReportReflectsWithFailureDebugReportSetting()
    {
        using var disabledContainer = new DiContainerBindings()
            .Install(b => b.Bind<string>().FromInstance("value"))
            .Build();
        Assert.That(((DiContainer)disabledContainer).GetFailureDebugReport(), Is.EqualTo(string.Empty));

        using var enabledContainer = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b => b.Bind<string>().FromInstance("value"))
            .Build();
        Assert.That(((DiContainer)enabledContainer).GetFailureDebugReport(), Does.Contain("Concrete: System.String"));
    }
}
