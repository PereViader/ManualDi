using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using VerifyNUnit;
using VerifyTests;

namespace ManualDi.Async.Tests;

public class TestDiContainerDebugReport
{
    [Test]
    public async Task TestDebugReport()
    {
        try
        {
            await using var container = await new DiContainerBindings()
                .Install(b =>
                {
                    b.Bind<object>()
                        .DependsOn(x => x.ConstructorDependency<string>())
                        .FromMethod(x => throw new Exception());
                    b.Bind<string>();
                })
                .WithFailureDebugReport()
                .Build(CancellationToken.None);
        }
        catch (Exception e)
        {
            var report = (string)e.Data[DiContainer.FailureDebugReportKey]!;
            await Verifier.Verify(report);
            return;
        }
        
        throw new Exception("Could not verify debug report");
    }

    private sealed class ParentMarker;
    private sealed class SubMarker;
    private sealed class InnerSubMarker;

    private static void ThrowFromCreate() => throw new InvalidOperationException("create boom");
    private static void ThrowFromInject() => throw new InvalidOperationException("inject boom");
    private static void ThrowFromInitialize() => throw new InvalidOperationException("initialize boom");

    [TestCase("setup")]
    [TestCase("create")]
    [TestCase("resolve")]
    [TestCase("inject")]
    [TestCase("initialize")]
    [TestCase("queued_initialize")]
    [TestCase("queued_startup")]
    public void TestSubContainerFailureAttachesSubContainerDebugReport(string phase)
    {
        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<ParentMarker>().FromInstance(new ParentMarker());
                b.BindSubContainer<SubMarker>(sub =>
                {
                    sub.WithFailureDebugReport();
                    if (phase == "resolve")
                    {
                        sub.QueueDispose(() => { });
                        // Omit SubMarker binding so Resolve<SubMarker>() throws.
                        sub.Bind<string>().FromInstance("other");
                        return;
                    }

                    var subBinding = sub.Bind<SubMarker>();

                    if (phase == "setup")
                    {
                        subBinding
                            .DependsOn(d => d.ConstructorDependency<string>())
                            .FromInstance(new SubMarker());
                        sub.Bind<string>()
                            .DependsOn(d => d.ConstructorDependency<SubMarker>())
                            .FromInstance("cycle");
                        return;
                    }

                    if (phase == "create")
                    {
                        subBinding.FromMethod(_ =>
                        {
                            ThrowFromCreate();
                            return new SubMarker();
                        });
                        return;
                    }

                    subBinding.FromInstance(new SubMarker());

                    if (phase == "inject")
                    {
                        subBinding.Inject((_, _) => ThrowFromInject());
                    }
                    else if (phase == "initialize")
                    {
                        subBinding.InitializeAsync((_, _) =>
                        {
                            ThrowFromInitialize();
                            return Task.CompletedTask;
                        });
                    }
                    else if (phase == "queued_initialize")
                    {
                        sub.QueueInitialize(_ => ThrowFromInitialize());
                    }
                    else if (phase == "queued_startup")
                    {
                        sub.QueueStartup(_ => ThrowFromInitialize());
                    }
                });
            });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(ex, Is.Not.Null);
        Assert.That(ex!.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
        var report = ex.Data[DiContainer.FailureDebugReportKey] as string;
        Assert.That(report, Is.Not.Null);
        Assert.That(report, Does.Not.Contain(typeof(ParentMarker).FullName!));

        if (phase == "setup")
        {
            return;
        }

        if (phase == "resolve")
        {
            Assert.That(report, Does.Contain(typeof(string).FullName!));
            return;
        }

        Assert.That(report, Does.Contain(typeof(SubMarker).FullName!));

        if (phase == "create")
        {
            Assert.That(ex.StackTrace, Does.Contain(nameof(ThrowFromCreate)));
        }
        else if (phase == "inject")
        {
            Assert.That(ex.StackTrace, Does.Contain(nameof(ThrowFromInject)));
        }
        else
        {
            Assert.That(ex.StackTrace, Does.Contain(nameof(ThrowFromInitialize)));
        }
    }

    [Test]
    public void TestSubContainerFailureWithoutDebugReportDoesNotAttachReport()
    {
        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.BindSubContainer<SubMarker>(sub =>
                {
                    sub.Bind<SubMarker>().FromMethod(_ => throw new InvalidOperationException("boom"));
                });
            });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(ex!.Data.Contains(DiContainer.FailureDebugReportKey), Is.False);
    }

    [Test]
    public void TestIsolatedSubContainerFailureAttachesDebugReport()
    {
        var bindings = new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<ParentMarker>().FromInstance(new ParentMarker());
                b.BindIsolatedSubContainer<SubMarker>(sub =>
                {
                    sub.WithFailureDebugReport();
                    sub.Bind<SubMarker>()
                        .FromInstance(new SubMarker())
                        .InitializeAsync((_, _) => throw new InvalidOperationException("isolated init boom"));
                });
            });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(ex!.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
        var report = ex.Data[DiContainer.FailureDebugReportKey] as string;
        Assert.That(report, Does.Contain(typeof(SubMarker).FullName!));
        Assert.That(report, Does.Not.Contain(typeof(ParentMarker).FullName!));
    }

    [Test]
    public void TestNestedSubContainerFailurePreservesInnerDebugReport()
    {
        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.Bind<ParentMarker>().FromInstance(new ParentMarker());
                b.BindSubContainer<SubMarker>(outerSub =>
                {
                    outerSub.WithFailureDebugReport();
                    outerSub.Bind<SubMarker>().FromInstance(new SubMarker());
                    outerSub.BindSubContainer<InnerSubMarker>(innerSub =>
                    {
                        innerSub.WithFailureDebugReport();
                        innerSub.Bind<InnerSubMarker>()
                            .FromMethod(_ => throw new InvalidOperationException("inner boom"));
                    });
                });
            });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(ex!.Message, Is.EqualTo("inner boom"));
        Assert.That(ex.Data.Contains(DiContainer.FailureDebugReportKey), Is.True);
        var report = ex.Data[DiContainer.FailureDebugReportKey] as string;
        Assert.That(report, Does.Contain(typeof(InnerSubMarker).FullName!));
        Assert.That(report, Does.Not.Contain(typeof(SubMarker).FullName!));
        Assert.That(report, Does.Not.Contain(typeof(ParentMarker).FullName!));
    }

    [Test]
    public void TestSubContainerFailureDoesNotOverwritePrePopulatedDebugReport()
    {
        const string existingReport = "existing-sub-report";
        var thrownException = new InvalidOperationException("pre-populated boom");
        thrownException.Data[DiContainer.FailureDebugReportKey] = existingReport;

        var bindings = new DiContainerBindings()
            .WithFailureDebugReport()
            .Install(b =>
            {
                b.BindSubContainer<SubMarker>(sub =>
                {
                    sub.WithFailureDebugReport();
                    sub.Bind<SubMarker>()
                        .FromInstance(new SubMarker())
                        .Inject((_, _) => throw thrownException);
                });
            });

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
        Assert.That(ex, Is.SameAs(thrownException));
        Assert.That(ex!.Data[DiContainer.FailureDebugReportKey], Is.EqualTo(existingReport));
    }
}