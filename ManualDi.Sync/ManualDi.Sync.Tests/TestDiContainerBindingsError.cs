using NSubstitute;
using NUnit.Framework;
using System;

namespace ManualDi.Sync.Tests;

public class TestDiContainerBindingsError
{
    private class BuildException : Exception { }
    private class DisposeException : Exception { }

    [Test]
    public void TestBuildExceptionAndDisposeException()
    {
        var buildException = new BuildException();
        var disposeException = new DisposeException();

        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueInitialization(_ => throw buildException);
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
                b.QueueInitialization(_ => throw buildException);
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
                b.QueueInitialization(_ => throw buildException);
                b.QueueDispose(disposeAction);
            });

        var thrownException = Assert.Throws<BuildException>(() => bindings.Build());
        Assert.That(thrownException, Is.SameAs(buildException));
        disposeAction.Received(1).Invoke();
    }
}
