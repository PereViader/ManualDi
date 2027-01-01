using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestSubContainer
{
    public interface IParentService;
    private sealed class ParentService : IParentService;

    private interface IFoo;
    private sealed class ParentFoo : IFoo;
    private sealed class ChildFoo : IFoo;

    private sealed class SubConfig
    {
        public bool Enabled { get; init; }
    }

    private sealed class ChildDependingOnParent(IParentService parentService)
    {
        public IParentService ParentService { get; } = parentService;
    }

    private sealed class ParentConsumer(ChildDependingOnParent child)
    {
        public ChildDependingOnParent Child { get; } = child;
    }

    private sealed class DisposableResource : IDisposable
    {
        public int DisposeCount { get; private set; }
        public void Dispose() => DisposeCount++;
    }

    [ManualDi]
    public sealed class GeneratedParentDep;

    [ManualDi]
    public sealed class GeneratedChildService(GeneratedParentDep parentDep)
    {
        public GeneratedParentDep ParentDep { get; } = parentDep;
    }

    [Test]
    public void BindSubContainer_ResolvesFromRuntimeParentContainer()
    {
        var parentService = new ParentService();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IParentService>().FromInstance(parentService);
            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.Bind<ChildDependingOnParent>()
                    .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()));
            });
            b.Bind<ParentConsumer>()
                .FromMethod(c => new ParentConsumer(c.Resolve<ChildDependingOnParent>()));
        }).Build();

        var consumer = container.Resolve<ParentConsumer>();
        Assert.That(consumer.Child.ParentService, Is.SameAs(parentService));
    }

    [Test]
    public void BindSubContainer_WithGeneratedConstructor_ResolvesParentBoundAfterSubContainer()
    {
        using var container = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<GeneratedChildService>(sub =>
            {
                sub.Bind<GeneratedChildService>().Default().FromConstructor();
            });
            b.Bind<GeneratedParentDep>().Default().FromConstructor();
        }).Build();

        var child = container.Resolve<GeneratedChildService>();
        var parentDep = container.Resolve<GeneratedParentDep>();
        Assert.That(child.ParentDep, Is.SameAs(parentDep));
    }

    [Test]
    public void BindSubContainer_OverridesParentBindingAndInheritsOthers()
    {
        var parentFoo = new ParentFoo();
        var childFoo = new ChildFoo();

        IFoo? resolvedSubFoo = null;
        IReadOnlyList<IFoo>? allFoos = null;
        bool wouldResolveParent = false;
        bool tryResolvedParent = false;
        ParentService? resolvedParentNullable = null;

        var parentService = new ParentService();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<ParentService>().FromInstance(parentService);
            b.Bind<IFoo>().FromInstance(parentFoo);
            b.BindSubContainer<object>(sub =>
            {
                sub.Bind<IFoo>().FromInstance(childFoo);
                sub.Bind<object>().FromInstance(new object());
                sub.QueueInitialize(c =>
                {
                    resolvedSubFoo = c.Resolve<IFoo>();
                    allFoos = c.ResolveAll<IFoo>();
                    wouldResolveParent = c.WouldResolve<ParentService>();
                    tryResolvedParent = c.TryResolve<ParentService>(out _);
                    resolvedParentNullable = c.ResolveNullable<ParentService>();
                });
            });
        }).Build();

        Assert.That(container.Resolve<IFoo>(), Is.SameAs(parentFoo));
        Assert.That(resolvedSubFoo, Is.SameAs(childFoo));
        Assert.That(allFoos, Is.EqualTo(new IFoo[] { childFoo, parentFoo }));
        Assert.That(wouldResolveParent, Is.True);
        Assert.That(tryResolvedParent, Is.True);
        Assert.That(resolvedParentNullable, Is.SameAs(parentService));
    }

    [Test]
    public void BindSubContainer_NestedSubContainers_ResolveParentServicesAndConfigsAcrossLevels()
    {
        var config = new SubConfig { Enabled = true };
        var parentService = new ParentService();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<SubConfig>().FromInstance(config);
            b.Bind<IParentService>().FromInstance(parentService);

            b.BindSubContainer<ParentConsumer>(middle =>
            {
                middle.Bind<ChildFoo>().FromInstance(new ChildFoo());
                middle.BindSubContainer<ChildDependingOnParent>(leaf =>
                {
                    Assert.That(leaf.ResolveInstance<SubConfig>().Enabled, Is.True);
                    leaf.Bind<ChildDependingOnParent>().FromMethod(c =>
                    {
                        Assert.That(c.Resolve<ChildFoo>(), Is.Not.Null);
                        return new ChildDependingOnParent(c.Resolve<IParentService>());
                    });
                });
                middle.Bind<ParentConsumer>()
                    .FromMethod(c => new ParentConsumer(c.Resolve<ChildDependingOnParent>()));
            });
        }).Build();

        var consumer = container.Resolve<ParentConsumer>();
        Assert.That(consumer.Child.ParentService, Is.SameAs(parentService));
    }

    [Test]
    public void BindSubContainer_DisposesApparentAndInternalDisposablesOnceInOrder()
    {
        var parentDep = Substitute.For<IDisposable>();
        var subInternal = Substitute.For<IDisposable>();
        var subRoot = new DisposableResource();
        var subQueueDispose = Substitute.For<Action>();
        var parentConsumer = Substitute.For<IDisposable>();
        CancellationToken subCt = default;

        var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IDisposable>().FromInstance(parentDep);
            b.BindSubContainer<DisposableResource>(sub =>
            {
                sub.QueueDispose(subQueueDispose);
                sub.Bind<IDisposable>().FromInstance(subInternal);
                sub.Bind<DisposableResource>().FromMethod(c =>
                {
                    subCt = c.CancellationToken;
                    _ = c.Resolve<IDisposable>();
                    return subRoot;
                });
            });
            b.Bind<object>().FromMethod(c =>
            {
                _ = c.Resolve<DisposableResource>();
                return parentConsumer;
            });
        }).Build();

        Assert.That(subCt.CanBeCanceled, Is.True);
        Assert.That(subCt.IsCancellationRequested, Is.False);

        container.Dispose();

        Assert.That(subRoot.DisposeCount, Is.EqualTo(1));
        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        Received.InOrder(() =>
        {
            parentConsumer.Dispose();
            subInternal.Dispose();
            subQueueDispose.Invoke();
            parentDep.Dispose();
        });
    }

    [Test]
    public void BindSubContainer_RespectsSkipDisposableOnInnerBinding()
    {
        var subRoot = new DisposableResource();

        var container = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<DisposableResource>(sub =>
            {
                sub.Bind<DisposableResource>().FromInstance(subRoot).SkipDisposable();
            });
        }).Build();

        container.Dispose();

        Assert.That(subRoot.DisposeCount, Is.EqualTo(0));
    }

    [Test]
    public void BindSubContainer_WhenResolveApparentThrows_DoesNotLeakSubContainerOrCts()
    {
        var parentDisposable = Substitute.For<IDisposable>();
        var subDisposable = Substitute.For<IDisposable>();
        var subQueueDispose = Substitute.For<Action>();
        CancellationToken subCt = default;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<IDisposable>().FromInstance(parentDisposable);
            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.QueueDispose(subQueueDispose);
                sub.Bind<IDisposable>().FromInstance(subDisposable);
                sub.QueueInitialize(c => subCt = c.CancellationToken);
                // Intentionally omit ChildDependingOnParent registration so subContainer.Resolve<TApparent>() throws
            });
        });

        Assert.Throws<InvalidOperationException>(() => bindings.Build());

        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        subDisposable.Received(1).Dispose();
        subQueueDispose.Received(1).Invoke();
        parentDisposable.Received(1).Dispose();
    }

    [Test]
    public void BindSubContainer_WhenSubContainerBuildFails_DoesNotLeakEarlierDisposables()
    {
        var subDisposable = Substitute.For<IDisposable>();
        var subQueueDispose = Substitute.For<Action>();
        CancellationToken subCt = default;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.QueueDispose(subQueueDispose);
                sub.Bind<IDisposable>().FromInstance(subDisposable);
                sub.Bind<ChildDependingOnParent>().FromMethod(c =>
                {
                    subCt = c.CancellationToken;
                    _ = c.Resolve<IDisposable>();
                    throw new InvalidOperationException("sub build boom");
                });
            });
        });

        var ex = Assert.Throws<InvalidOperationException>(() => bindings.Build());
        Assert.That(ex!.Message, Is.EqualTo("sub build boom"));

        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        subDisposable.Received(1).Dispose();
        subQueueDispose.Received(1).Invoke();
    }

    [Test]
    public void BindSubContainer_WhenLaterParentBindingFails_DisposesSubContainer()
    {
        var subDisposable = Substitute.For<IDisposable>();
        var subRoot = new DisposableResource();
        CancellationToken subCt = default;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<DisposableResource>(sub =>
            {
                sub.Bind<IDisposable>().FromInstance(subDisposable);
                sub.Bind<DisposableResource>().FromMethod(c =>
                {
                    subCt = c.CancellationToken;
                    _ = c.Resolve<IDisposable>();
                    return subRoot;
                });
            });
            b.QueueStartup(_ => throw new InvalidOperationException("parent startup boom"));
        });

        var ex = Assert.Throws<InvalidOperationException>(() => bindings.Build());
        Assert.That(ex!.Message, Is.EqualTo("parent startup boom"));

        Assert.That(subRoot.DisposeCount, Is.EqualTo(1));
        Assert.That(subCt.IsCancellationRequested, Is.True);
        subDisposable.Received(1).Dispose();
    }

    [Test]
    public void BindIsolatedSubContainer_DoesNotResolveParentBindingsOrConfigs()
    {
        var config = new SubConfig { Enabled = true };
        var parentService = new ParentService();
        var parentFoo = new ParentFoo();
        var childFoo = new ChildFoo();

        IReadOnlyList<IFoo>? isolatedAllFoos = null;
        bool? isolatedWouldResolve = null;
        bool? isolatedTryResolve = null;
        ParentService? isolatedNullable = null;

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<SubConfig>().FromInstance(config);
            b.Bind<ParentService>().FromInstance(parentService);
            b.Bind<IFoo>().FromInstance(parentFoo);

            b.BindIsolatedSubContainer<IFoo>(sub =>
            {
                Assert.That(sub.TryResolveInstance<SubConfig>(out _), Is.False);
                Assert.That(sub.ResolveInstanceNullable<SubConfig>(), Is.Null);
                Assert.Throws<InvalidOperationException>(() => sub.ResolveInstance<SubConfig>());

                sub.Bind<IFoo>().FromInstance(childFoo);
                sub.QueueInitialize(c =>
                {
                    isolatedAllFoos = c.ResolveAll<IFoo>();
                    isolatedWouldResolve = c.WouldResolve<ParentService>();
                    isolatedTryResolve = c.TryResolve<ParentService>(out _);
                    isolatedNullable = c.ResolveNullable<ParentService>();
                    Assert.Throws<InvalidOperationException>(() => c.Resolve<ParentService>());
                });
            });
        }).Build();

        Assert.That(isolatedAllFoos, Is.EqualTo(new IFoo[] { childFoo }));
        Assert.That(isolatedWouldResolve, Is.False);
        Assert.That(isolatedTryResolve, Is.False);
        Assert.That(isolatedNullable, Is.Null);
    }

    [Test]
    public void BindIsolatedSubContainer_CannotResolveParentDependencyAtRuntime()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<IParentService, ParentService>().FromInstance(new ParentService());
            b.BindIsolatedSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.Bind<ChildDependingOnParent>()
                    .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()));
            });
        });

        Assert.Throws<InvalidOperationException>(() => bindings.Build());
    }

    [Test]
    public void BindIsolatedSubContainer_DisposesOnceAndDoesNotLeakOnResolveFailure()
    {
        var subRoot = new DisposableResource();
        using (var container = new DiContainerBindings().Install(b =>
        {
            b.BindIsolatedSubContainer<DisposableResource>(sub =>
            {
                sub.Bind<DisposableResource>().FromInstance(subRoot);
            });
        }).Build())
        {
            Assert.That(container.Resolve<DisposableResource>(), Is.SameAs(subRoot));
        }

        Assert.That(subRoot.DisposeCount, Is.EqualTo(1));

        var leakedDisposable = Substitute.For<IDisposable>();
        var queueDispose = Substitute.For<Action>();
        CancellationToken subCt = default;

        var failingBindings = new DiContainerBindings().Install(b =>
        {
            b.BindIsolatedSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.QueueDispose(queueDispose);
                sub.Bind<IDisposable>().FromInstance(leakedDisposable);
                sub.QueueInitialize(c => subCt = c.CancellationToken);
            });
        });

        Assert.Throws<InvalidOperationException>(() => failingBindings.Build());
        leakedDisposable.Received(1).Dispose();
        queueDispose.Received(1).Invoke();
        Assert.That(subCt.IsCancellationRequested, Is.True);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (IDiContainer Container, WeakReference<DiContainerBindings> BindingsRef) BuildWithSubContainer()
    {
        var bindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<SubConfig>().FromInstance(new SubConfig { Enabled = true });
            b.BindSubContainer<string>(sub =>
            {
                _ = sub.ResolveInstance<SubConfig>();
                sub.Bind<string>().FromInstance("42");
            });
        });
        var container = bindings.Build();
        return (container, new WeakReference<DiContainerBindings>(bindings));
    }

    [Test]
    public void BindSubContainer_DoesNotRetainParentDiContainerBindings()
    {
        var (container, bindingsRef) = BuildWithSubContainer();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(bindingsRef.TryGetTarget(out _), Is.False);
        Assert.That(container.Resolve<string>(), Is.EqualTo("42"));
        container.Dispose();
    }

    private sealed class InterfaceDisposableSubRoot : IFoo, IDisposable
    {
        public int DisposeCount { get; private set; }
        public void Dispose() => DisposeCount++;
    }

    [Test]
    public void BindSubContainer_DisposesSubContainerBeforeParentDependencyBoundAfterIt()
    {
        var events = new List<string>();
        var parentService = Substitute.For<IParentService, IDisposable>();
        ((IDisposable)parentService).When(x => x.Dispose()).Do(_ => events.Add("parentDep"));

        using (var container = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<ChildDependingOnParent>(sub =>
            {
                sub.QueueDispose(() => events.Add("sub"));
                sub.Bind<ChildDependingOnParent>()
                    .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()));
            });
            // Bound after BindSubContainer: resolved on-demand by subcontainer before subcontainer is queued for dispose
            b.Bind<IParentService>().FromInstance(parentService);
        }).Build())
        {
            Assert.That(container.Resolve<ChildDependingOnParent>().ParentService, Is.SameAs(parentService));
        }

        Assert.That(events, Is.EqualTo(new[] { "sub", "parentDep" }));
    }

    [Test]
    public void BindSubContainer_InterfaceApparentTypeBackedByDisposable_DisposesOnce()
    {
        var subRoot = new InterfaceDisposableSubRoot();

        using (var container = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<IFoo>(sub =>
            {
                sub.Bind<IFoo, InterfaceDisposableSubRoot>().FromInstance(subRoot);
            });
        }).Build())
        {
            Assert.That(container.Resolve<IFoo>(), Is.SameAs(subRoot));
        }

        Assert.That(subRoot.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public void BindSubContainer_WhenSubContainerStartupThrows_DisposesSubContainerAndDisposables()
    {
        var subDisposable = Substitute.For<IDisposable>();
        var subQueueDispose = Substitute.For<Action>();
        CancellationToken subCt = default;

        var bindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<object>(sub =>
            {
                sub.QueueDispose(subQueueDispose);
                sub.Bind<IDisposable>().FromInstance(subDisposable);
                sub.Bind<object>().FromMethod(c =>
                {
                    subCt = c.CancellationToken;
                    return new object();
                });
                sub.QueueStartup(_ => throw new InvalidOperationException("sub startup boom"));
            });
        });

        var ex = Assert.Throws<InvalidOperationException>(() => bindings.Build());
        Assert.That(ex!.Message, Is.EqualTo("sub startup boom"));

        Assert.That(subCt.IsCancellationRequested, Is.True);
        Assert.Throws<ObjectDisposedException>(() => _ = subCt.WaitHandle);
        subDisposable.Received(1).Dispose();
        subQueueDispose.Received(1).Invoke();
    }

    [Test]
    public void BindSubContainer_WithGrandParentContainerAndNestedIsolatedSubContainer_RespectsBoundaries()
    {
        var grandParentService = new ParentService();
        var middleFoo = new ChildFoo();
        bool isolatedSawGrandParent = true;
        bool isolatedSawMiddle = true;
        bool directIsolatedSawGrandParent = true;

        using var grandParent = new DiContainerBindings().Install(b =>
        {
            b.Bind<IParentService>().FromInstance(grandParentService);
        }).Build();

        using var parent = new DiContainerBindings()
            .WithParentContainer(grandParent)
            .Install(b =>
            {
                b.BindIsolatedSubContainer<int[]>(directIsolated =>
                {
                    directIsolated.Bind<int[]>().FromInstance([1]);
                    directIsolated.QueueInitialize(c => directIsolatedSawGrandParent = c.WouldResolve<IParentService>());
                });
                b.BindSubContainer<ParentConsumer>(middle =>
                {
                    middle.Bind<IFoo>().FromInstance(middleFoo);
                    middle.BindIsolatedSubContainer<string>(isolated =>
                    {
                        isolated.Bind<string>().FromInstance("7");
                        isolated.QueueInitialize(c =>
                        {
                            isolatedSawGrandParent = c.WouldResolve<IParentService>();
                            isolatedSawMiddle = c.WouldResolve<IFoo>();
                        });
                    });
                    middle.Bind<ChildDependingOnParent>()
                        .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()));
                    middle.Bind<ParentConsumer>()
                        .FromMethod(c => new ParentConsumer(c.Resolve<ChildDependingOnParent>()));
                });
            }).Build();

        Assert.That(parent.Resolve<ParentConsumer>().Child.ParentService, Is.SameAs(grandParentService));
        Assert.That(isolatedSawGrandParent, Is.False);
        Assert.That(isolatedSawMiddle, Is.False);
        Assert.That(directIsolatedSawGrandParent, Is.False);
    }

    private struct PrimarySubKey { }
    private struct SecondarySubKey { }

    private sealed class KeyedSubConfig
    {
        public string Value { get; init; } = "";
    }

    [Test]
    public void BindSubContainerKeyed_MultipleKeysReusableInstaller_IsolatesAndDisposesInOrder()
    {
        var events = new List<string>();
        var parentService = new ParentService();
        var primaryCfg = new KeyedSubConfig { Value = "PrimaryCfg" };
        var secondaryCfg = new KeyedSubConfig { Value = "SecondaryCfg" };
        var parentDisposable = Substitute.For<IDisposable>();
        parentDisposable.When(x => x.Dispose()).Do(_ => events.Add("parentDep.Dispose"));
        string? seenInsideSub = null;

        void InstallChild(DiContainerBindings sub)
        {
            sub.Bind<ChildDependingOnParent>()
                .FromMethod(c => new ChildDependingOnParent(c.Resolve<IParentService>()));
        }

        using (var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IParentService>().FromInstance(parentService);
            b.Bind<IDisposable>().FromInstance(parentDisposable);
            b.BindKeyed<KeyedSubConfig, PrimarySubKey>().FromInstance(primaryCfg);
            b.BindKeyed<KeyedSubConfig, SecondarySubKey>().FromInstance(secondaryCfg);

            b.BindSubContainerKeyed<ChildDependingOnParent, PrimarySubKey>(sub =>
            {
                seenInsideSub = sub.ResolveInstanceKeyed<KeyedSubConfig, PrimarySubKey>().Value;
                sub.QueueDispose(() => events.Add("primarySub.Dispose"));
                InstallChild(sub);
            });

            b.BindSubContainerKeyed<ChildDependingOnParent, SecondarySubKey>(sub =>
            {
                Assert.That(sub.ResolveInstanceKeyed<KeyedSubConfig, SecondarySubKey>().Value, Is.EqualTo("SecondaryCfg"));
                sub.QueueDispose(() => events.Add("secondarySub.Dispose"));
                InstallChild(sub);
            });
        }).Build())
        {
            Assert.That(seenInsideSub, Is.EqualTo("PrimaryCfg"));
            Assert.That(container.WouldResolve<ChildDependingOnParent>(), Is.False);

            var primary = container.ResolveKeyed<ChildDependingOnParent, PrimarySubKey>();
            var secondary = container.ResolveKeyed<ChildDependingOnParent, SecondarySubKey>();
            Assert.That(primary, Is.Not.SameAs(secondary));
            Assert.That(primary.ParentService, Is.SameAs(parentService));
            Assert.That(secondary.ParentService, Is.SameAs(parentService));
        }

        Assert.That(events, Is.EqualTo(new[]
        {
            "secondarySub.Dispose",
            "primarySub.Dispose",
            "parentDep.Dispose"
        }));
    }

    [Test]
    public void BindSubContainerKeyed_FailureCleanupAndUnbindKeyed()
    {
        var subDisposable = Substitute.For<IDisposable>();
        var queueDispose = Substitute.For<Action>();
        CancellationToken subCt = default;

        var failingBindings = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainerKeyed<ChildDependingOnParent, PrimarySubKey>(sub =>
            {
                sub.QueueDispose(queueDispose);
                sub.Bind<IDisposable>().FromInstance(subDisposable);
                sub.QueueInitialize(c => subCt = c.CancellationToken);
                // Omit ChildDependingOnParent binding to trigger resolve failure
            });
        });

        Assert.Throws<InvalidOperationException>(() => failingBindings.Build());
        Assert.That(subCt.IsCancellationRequested, Is.True);
        subDisposable.Received(1).Dispose();
        queueDispose.Received(1).Invoke();

        var installerInvoked = false;
        using var unboundContainer = new DiContainerBindings().Install(b =>
        {
            b.BindSubContainerKeyed<ChildDependingOnParent, PrimarySubKey>(sub =>
            {
                sub.Bind<ChildDependingOnParent>().FromMethod(_ =>
                {
                    installerInvoked = true;
                    throw new InvalidOperationException("Should not run");
                });
            });
            b.UnbindKeyed<ChildDependingOnParent, PrimarySubKey>();
        }).Build();

        Assert.That(installerInvoked, Is.False);
        Assert.That(unboundContainer.WouldResolveKeyed<ChildDependingOnParent, PrimarySubKey>(), Is.False);
    }

    [Test]
    public void BindIsolatedSubContainerKeyed_IsolatesParentAndKeyedConfigsAndCleansUp()
    {
        var cfg = new KeyedSubConfig { Value = "ParentKeyedCfg" };
        var root1 = new DisposableResource();
        var root2 = new DisposableResource();

        using (var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IParentService>().FromInstance(new ParentService());
            b.BindKeyed<KeyedSubConfig, PrimarySubKey>().FromInstance(cfg);
            b.BindKeyed<IParentService, PrimarySubKey>().FromInstance(new ParentService());

            b.BindIsolatedSubContainerKeyed<DisposableResource, PrimarySubKey>(sub =>
            {
                Assert.That(sub.TryResolveInstanceKeyed<KeyedSubConfig, PrimarySubKey>(out _), Is.False);
                Assert.That(sub.ResolveInstanceKeyedNullable<KeyedSubConfig, PrimarySubKey>(), Is.Null);
                sub.Bind<DisposableResource>().FromInstance(root1);
                sub.QueueInitialize(c =>
                {
                    Assert.That(c.WouldResolve<IParentService>(), Is.False);
                    Assert.That(c.WouldResolveKeyed<IParentService, PrimarySubKey>(), Is.False);
                });
            });

            b.BindIsolatedSubContainerKeyed<DisposableResource, SecondarySubKey>(sub =>
            {
                sub.Bind<DisposableResource>().FromInstance(root2);
            });
        }).Build())
        {
            Assert.That(container.WouldResolve<DisposableResource>(), Is.False);
            Assert.That(container.ResolveKeyed<DisposableResource, PrimarySubKey>(), Is.SameAs(root1));
            Assert.That(container.ResolveKeyed<DisposableResource, SecondarySubKey>(), Is.SameAs(root2));
        }

        Assert.That(root1.DisposeCount, Is.EqualTo(1));
        Assert.That(root2.DisposeCount, Is.EqualTo(1));

        var failedDisposable = Substitute.For<IDisposable>();
        var failingBindings = new DiContainerBindings().Install(b =>
        {
            b.BindIsolatedSubContainerKeyed<ChildDependingOnParent, PrimarySubKey>(sub =>
            {
                sub.Bind<IDisposable>().FromInstance(failedDisposable);
            });
        });

        Assert.Throws<InvalidOperationException>(() => failingBindings.Build());
        failedDisposable.Received(1).Dispose();
    }
}
