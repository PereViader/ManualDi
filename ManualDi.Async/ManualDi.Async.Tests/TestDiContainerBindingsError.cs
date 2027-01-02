using NSubstitute;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests;

public class TestDiContainerBindingsError
{
    private class BuildException : Exception { }
    private class DisposeException : Exception { }

    [Test]
    public async Task TestBuildExceptionAndDisposeException()
    {
        var buildException = new BuildException();
        var disposeException = new DisposeException();

        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueInitialize((_) => throw buildException);
                b.QueueDispose(() => throw disposeException);
            });

        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected an AggregateException to be thrown.");
        }
        catch (AggregateException aggregateException)
        {
            Assert.That(aggregateException, Is.Not.Null);
            Assert.That(aggregateException!.InnerExceptions, Has.Count.EqualTo(2));
            Assert.That(aggregateException.InnerExceptions[0], Is.SameAs(buildException));
            Assert.That(aggregateException.InnerExceptions[1], Is.SameAs(disposeException));
        }
    }

    [Test]
    public async Task TestBuildExceptionNoDisposeException()
    {
        var buildException = new BuildException();
        var disposeAction = Substitute.For<Action>();

        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueInitialize((_) => throw buildException);
                b.QueueDispose(disposeAction);
            });

        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected a BuildException to be thrown.");
        }
        catch (BuildException thrownException)
        {
            Assert.That(thrownException, Is.SameAs(buildException));
            disposeAction.Received(1).Invoke();
        }
    }

    [Test]
    public async Task TestFailureDebugReportAttached()
    {
        var buildException = new BuildException();

        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.QueueInitialize((_) => throw buildException);
            })
            .WithFailureDebugReport();

        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected a BuildException to be thrown.");
        }
        catch (BuildException thrownException)
        {
            Assert.That(thrownException, Is.SameAs(buildException));
            Assert.That(thrownException.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
            var report = thrownException.Data[DiContainer.FailureDebugReportKey] as string;
            Assert.That(report, Is.Not.Null);
        }
    }

    [Test]
    public async Task TestNestedBuildWithFailureDebugReportDoesNotCrashAndDisposesOuterContainer()
    {
        var innerException = new BuildException();
        var outerDisposed = false;
        var innerDisposed = false;

        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.QueueDispose(() => outerDisposed = true);
                b.Bind<object>().FromMethodAsync(async (_, ct) =>
                {
                    await new DiContainerBindings()
                        .WithFailureDebugReport()
                        .Install(sub =>
                        {
                            sub.QueueDispose(() => innerDisposed = true);
                            sub.Bind<string>().FromMethod(_ => throw innerException);
                        })
                        .Build(ct);
                    return new object();
                });
            });

        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected a BuildException to be thrown.");
        }
        catch (BuildException thrownException)
        {
            Assert.That(thrownException, Is.SameAs(innerException));
            Assert.That(innerDisposed, Is.True);
            Assert.That(outerDisposed, Is.True);
            Assert.That(thrownException.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
            var report = thrownException.Data[DiContainer.FailureDebugReportKey] as string;
            Assert.That(report, Does.Contain("System.String"));
        }
    }

    [Test]
    public async Task TestPrePopulatedFailureDebugReportKeyDoesNotCrashAndDisposesContainer()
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

        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected a BuildException to be thrown.");
        }
        catch (BuildException thrownException)
        {
            Assert.That(thrownException, Is.SameAs(buildException));
            Assert.That(disposed, Is.True);
            Assert.That(thrownException.Data[DiContainer.FailureDebugReportKey], Is.EqualTo(existingReport));
        }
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
    public async Task TestReadOnlyExceptionDataDoesNotCrashAndDisposesContainer()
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

        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected a ReadOnlyDataException to be thrown.");
        }
        catch (ReadOnlyDataException thrownException)
        {
            Assert.That(thrownException, Is.SameAs(buildException));
            Assert.That(disposed, Is.True);
        }
    }

    [Test]
    public async Task TestSubContainerFailureInInitializeCreateDisposesSubAndOuterResources()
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
                    sub.Bind<object>()
                        .DependsOn(d => d.ConstructorDependency<IDisposable>())
                        .FromMethod(_ => throw expectedException);
                });
            });

        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected a BuildException to be thrown.");
        }
        catch (BuildException thrownException)
        {
            Assert.That(thrownException, Is.SameAs(expectedException));
            subDisposable.Received(1).Dispose();
            outerDisposable.Received(1).Dispose();
            Assert.That(subCts.IsCancellationRequested, Is.True);
            Assert.Throws<ObjectDisposedException>(() => _ = subCts.Token);
        }
    }

    [Test]
    public async Task TestSetupBindingsFailureDisposesQueuedDisposablesAndCts()
    {
        var cts = new CancellationTokenSource();
        var disposed = false;

        var bindings = new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.QueueDispose(() => disposed = true);
                b.Bind<object>()
                    .DependsOn(d => d.ConstructorDependency<string>())
                    .FromMethod(_ => new object());
            });

        InvalidOperationException? thrown = null;
        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected an InvalidOperationException to be thrown.");
        }
        catch (InvalidOperationException ex)
        {
            thrown = ex;
        }

        Assert.That(thrown, Is.Not.Null);
        Assert.That(disposed, Is.True);
        Assert.That(cts.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
        Assert.That(thrown!.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
    }

    private sealed class CycleA;
    private sealed class CycleB;

    [Test]
    public async Task TestSubContainerSetupBindingsCycleFailureDisposesSubAndOuterResources()
    {
        var outerDisposable = Substitute.For<IDisposable>();
        var subDisposed = false;
        var subCts = new CancellationTokenSource();

        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.Bind<IDisposable>().FromInstance(outerDisposable);
                b.BindSubContainer<object>(sub =>
                {
                    sub.WithCancellationTokenSource(subCts);
                    sub.QueueDispose(() => subDisposed = true);
                    sub.Bind<CycleA>()
                        .DependsOn(d => d.ConstructorDependency<CycleB>())
                        .FromMethod(_ => new CycleA());
                    sub.Bind<CycleB>()
                        .DependsOn(d => d.ConstructorDependency<CycleA>())
                        .FromMethod(_ => new CycleB());
                    sub.Bind<object>().FromInstance(new object());
                });
            });

        InvalidOperationException? thrown = null;
        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected an InvalidOperationException to be thrown.");
        }
        catch (InvalidOperationException ex)
        {
            thrown = ex;
        }

        Assert.That(thrown, Is.Not.Null);
        Assert.That(subDisposed, Is.True);
        outerDisposable.Received(1).Dispose();
        Assert.That(subCts.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCts.Token);
    }

    [Test]
    public async Task TestIsolatedSubContainerSetupBindingsMissingDepDisposesSubAndOuterResources()
    {
        var outerDisposable = Substitute.For<IDisposable>();
        var subDisposed = false;
        var subCts = new CancellationTokenSource();

        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.Bind<IDisposable>().FromInstance(outerDisposable);
                b.BindIsolatedSubContainer<object>(sub =>
                {
                    sub.WithCancellationTokenSource(subCts);
                    sub.QueueDispose(() => subDisposed = true);
                    sub.Bind<object>()
                        .DependsOn(d => d.ConstructorDependency<string>())
                        .FromMethod(_ => new object());
                });
            });

        InvalidOperationException? thrown = null;
        try
        {
            await bindings.Build(CancellationToken.None);
            Assert.Fail("Expected an InvalidOperationException to be thrown.");
        }
        catch (InvalidOperationException ex)
        {
            thrown = ex;
        }

        Assert.That(thrown, Is.Not.Null);
        Assert.That(subDisposed, Is.True);
        outerDisposable.Received(1).Dispose();
        Assert.That(subCts.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCts.Token);
    }

    [TestCase("missing")]
    [TestCase("null_sync")]
    [TestCase("null_async")]
    public async Task TestBuildRollback_WhenMissingFromDelegateOrNullFactory_DisposesSyncAndAsyncQueuedAndCts(string mode)
    {
        var cts = new CancellationTokenSource();
        var syncDisposable = Substitute.For<IDisposable>();
        var asyncDisposable = Substitute.For<IAsyncDisposable>();
        var asyncDisposeFuncCalled = false;

        var bindings = new DiContainerBindings()
            .WithCancellationTokenSource(cts)
            .Install(b =>
            {
                b.QueueDispose(syncDisposable);
                b.QueueAsyncDispose(asyncDisposable);
                b.QueueAsyncDispose(async () =>
                {
                    await Task.Yield();
                    asyncDisposeFuncCalled = true;
                });

                var stringBinding = b.Bind<string>();
                if (mode == "null_sync")
                {
                    stringBinding.FromMethod(_ => null!);
                }
                else if (mode == "null_async")
                {
                    stringBinding.FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        return null!;
                    });
                }
            });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        var expectedMessage = mode == "missing"
            ? $"The from delegate for Binding with Concrete type {typeof(string)} is null"
            : $"Could not create object for Binding with Concrete type {typeof(string)}";
        Assert.That(ex!.Message, Is.EqualTo(expectedMessage));

        Assert.That(asyncDisposeFuncCalled, Is.True);
        await asyncDisposable.Received(1).DisposeAsync();
        syncDisposable.Received(1).Dispose();
        Assert.That(cts.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = cts.Token);
    }

    [Test]
    public async Task TestBuild_CalledTwice_ThrowsInvalidOperationException()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("value");
        });

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(container.Resolve<string>(), Is.EqualTo("value"));
    }

    [Test]
    public async Task TestBuild_CalledTwiceAfterBuildFailure_ThrowsInvalidOperationException()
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

        var firstException = Assert.ThrowsAsync<BuildException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(firstException, Is.SameAs(buildException));
        Assert.That(initializeCalls, Is.EqualTo(1));

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(initializeCalls, Is.EqualTo(1));
    }

    [Test]
    public async Task TestBuild_CalledWhileFirstBuildInFlight_ThrowsInvalidOperationException()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromMethodAsync(async (_, _) =>
            {
                started.SetResult();
                await release.Task;
                return "value";
            });
        });

        var firstBuildTask = bindings.Build(CancellationToken.None).AsTask();
        await started.Task;

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));

        release.SetResult();
        await using var container = await firstBuildTask;
        Assert.That(container.Resolve<string>(), Is.EqualTo("value"));
    }

    [Test]
    public async Task TestBindSubContainer_CallingBuildInsideInstall_ThrowsInvalidOperationException()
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
                        manuallyBuiltSubContainer = sub.Build(CancellationToken.None).GetAwaiter().GetResult();
                    });
                });
            });
        }
        finally
        {
            if (manuallyBuiltSubContainer is not null)
            {
                await manuallyBuiltSubContainer.DisposeAsync();
            }
        }
    }

    [Test]
    public async Task TestBindSubContainer_CallingBuildOnCapturedSubBindings_ThrowsInvalidOperationException()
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
        Assert.ThrowsAsync<InvalidOperationException>(async () => await capturedSub!.Build(CancellationToken.None));
        Assert.ThrowsAsync<InvalidOperationException>(async () => await capturedIsolatedSub!.Build(CancellationToken.None));

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(container.Resolve<string>(), Is.EqualTo("sub"));
        Assert.That(container.Resolve<object>(), Is.Not.Null);

        Assert.ThrowsAsync<InvalidOperationException>(async () => await capturedSub!.Build(CancellationToken.None));
        Assert.ThrowsAsync<InvalidOperationException>(async () => await capturedIsolatedSub!.Build(CancellationToken.None));
    }
}
