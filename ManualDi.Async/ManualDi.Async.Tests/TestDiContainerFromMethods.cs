using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerFromMethods
{
    [Test]
    public async Task TestFromInstance()
    {
        var instance = new object();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(instance);
        }).Build(CancellationToken.None);

        var resolved = container.Resolve<object>();
        Assert.That(resolved, Is.EqualTo(instance));
    }

    [Test]
    public async Task TestFromMethod()
    {
        var instance = new object();
        var fromDelegate = Substitute.For<FromDelegate>();
        fromDelegate.Invoke(Arg.Any<IDiContainer>()).Returns(instance);

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromMethod(fromDelegate);
        }).Build(CancellationToken.None);

        var resolved = container.Resolve<object>();
        Assert.That(resolved, Is.EqualTo(instance));
        fromDelegate.Received(1).Invoke(Arg.Any<IDiContainer>());
    }

    [Test]
    public async Task TestFromContainer()
    {
        string instance = "5";
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance(instance);
            b.Bind<object, string>().FromContainerResolve();
        }).Build(CancellationToken.None);

        var resolved = container.Resolve<object>();
        Assert.That(resolved, Is.EqualTo(instance));
    }

#pragma warning disable CS9113 // Parameter is unread.
    [ManualDi]
    public class ChildTestInject;
    [ManualDi]
    public class ParentPureTestInject(ChildTestInject childTestInjecta);
    [ManualDi]
    public class ParentMonoBehaviourTestInject
    {
        public void Inject(ChildTestInject childTestInject, [CyclicDependency] ParentPureTestInject parentPureTestInject) { }
    }
#pragma warning restore CS9113 // Parameter is unread.

    [Test]
    public async Task TestSubContainerCreatesInReverseOrder()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            //Added in the reverse order they will need to be created in
            b.BindSubContainer<ParentMonoBehaviourTestInject>(b =>
            {
                b.Bind<ParentMonoBehaviourTestInject>().Default().FromInstance(new());
            });

            b.BindSubContainer<ParentPureTestInject>(b =>
            {
                b.Bind<ParentPureTestInject>().Default().FromConstructor();
            });

            b.Bind<ChildTestInject>().Default().FromConstructor();
        }).Build(CancellationToken.None);
    }

    [ManualDi]
    public class ParentConstructorDependency;
    [ManualDi]
    public class ParentNullableConstructorDependency;

    [ManualDi]
    public class ParentInjectionDependency;
    [ManualDi]
    public class ParentNullableInjectionDependency;

    [ManualDi]
    public class ChildConstructorDependency;
    [ManualDi]
    public class ChildNullableConstructorDependency;

    [ManualDi]
    public class ChildInjectionDependency;
    [ManualDi]
    public class ChildNullableInjectionDependency;

    [ManualDi]
    public class ChildResolveAll
    {
        public ChildResolveAll(
            ParentConstructorDependency parentConstructorDependency,
            ParentNullableConstructorDependency? parentNullableConstructorDependency,
            ChildConstructorDependency childConstructorDependency,
            ChildNullableConstructorDependency? childNullableConstructorDependency)
        {
        }

        public void Inject(
            [CyclicDependency] ParentInjectionDependency parentInjectionDependency,
            [CyclicDependency] ParentNullableInjectionDependency? parentNullableInjectionDependency,
            [CyclicDependency] ChildInjectionDependency childInjectionDependency,
            [CyclicDependency] ChildNullableInjectionDependency? childNullableInjectionDependency
        )
        {
        }
    }

    [Test]
    public void TestFromSubContainerResolveDependencies()
    {
        var dependencies = new DiContainerBindings()
            .Install(InstallSubContainerDependencies)
            .GatherDependencies();

        var dependencyResolver = Substitute.For<IDependencyResolver>();
        dependencies.Invoke(dependencyResolver);

        Received.InOrder(() =>
        {
            // Injection first then constructor because that's how the Default then FromConstructor will add them in

            dependencyResolver.InjectionDependency<ParentInjectionDependency>();
            dependencyResolver.NullableInjectionDependency<ParentNullableInjectionDependency>();

            dependencyResolver.ConstructorDependency<ParentConstructorDependency>();
            dependencyResolver.NullableConstructorDependency<ParentNullableConstructorDependency>();
        });
    }

    [Test]
    public async Task TestFromSubContainerResolve()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            InstallSubContainerDependencies(b);

            b.Bind<ParentConstructorDependency>().Default().FromConstructor();
            b.Bind<ParentNullableConstructorDependency>().Default().FromConstructor();
            b.Bind<ParentInjectionDependency>().Default().FromConstructor();
            b.Bind<ParentNullableInjectionDependency>().Default().FromConstructor();
        }).Build(CancellationToken.None);
    }

    private static void InstallSubContainerDependencies(DiContainerBindings b)
    {
        b.BindSubContainer<ChildResolveAll>(b =>
        {
            b.Bind<ChildConstructorDependency>().Default().FromConstructor();
            b.Bind<ChildNullableConstructorDependency>().Default().FromConstructor();
            b.Bind<ChildInjectionDependency>().Default().FromConstructor();
            b.Bind<ChildNullableInjectionDependency>().Default().FromConstructor();

            b.Bind<ChildResolveAll>().Default().FromConstructor(); // This will trigger the resolution of everything else
        });
    }

    private sealed class SubContainerInjectException : Exception { }

    [Test]
    public async Task TestBindSubContainer_SyncInject_ExecutesInInjectPhaseBeforeInitialize()
    {
        var events = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<object>(sub =>
            {
                sub.Bind<object>()
                    .FromInstance(new object())
                    .Inject((_, _) => events.Add("sub_inject"))
                    .Initialize(_ => events.Add("sub_initialize"));

                sub.QueueInject(_ => events.Add("sub_queue_inject"));
                sub.QueueInitialize(_ => events.Add("sub_queue_initialize"));
                sub.QueueStartup(_ => events.Add("sub_queue_startup"));
            });

            b.Bind<string>()
                .FromInstance("parent")
                .Inject((_, _) => events.Add("parent_inject"))
                .Initialize(_ => events.Add("parent_initialize"));
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[]
        {
            "sub_inject",
            "parent_inject",
            "sub_initialize",
            "sub_queue_inject",
            "sub_queue_initialize",
            "sub_queue_startup",
            "parent_initialize",
        }));
    }

    [Test]
    public async Task TestBindSubContainer_NestedSubContainers_SyncInject_ExecutesAllInOrder()
    {
        var events = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<string>(outer =>
            {
                outer.BindSubContainer<object>(inner =>
                {
                    inner.Bind<object>()
                        .FromInstance(new object())
                        .Inject((_, _) => events.Add("inner_sync_inject"))
                        .Initialize(_ => events.Add("inner_initialize"));
                });

                outer.Bind<string>()
                    .FromMethod(c => c.Resolve<object>().ToString()!)
                    .DependsOn(d => d.ConstructorDependency<object>())
                    .Inject((_, _) => events.Add("outer_sync_inject"))
                    .Initialize(_ => events.Add("outer_initialize"));
            });
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[]
        {
            "inner_sync_inject",
            "outer_sync_inject",
            "inner_initialize",
            "outer_initialize",
        }));
    }

    [Test]
    public void TestBindSubContainer_WhenInjectThrows_PropagatesAndDisposesParentAndSubContainer()
    {
        var expected = new SubContainerInjectException();
        var parentDisposed = false;
        var subDisposed = false;

        var thrown = Assert.ThrowsAsync<SubContainerInjectException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.QueueDispose(() => parentDisposed = true);
                b.BindSubContainer<object>(sub =>
                {
                    sub.QueueDispose(() => subDisposed = true);
                    sub.Bind<object>()
                        .FromInstance(new object())
                        .Inject((_, _) => throw expected);
                });
            }).Build(CancellationToken.None);
        });

        Assert.That(thrown, Is.SameAs(expected));
        Assert.That(parentDisposed, Is.True);
        Assert.That(subDisposed, Is.True);
    }

    [Test]
    public async Task TestFromSubContainerResolve_WithPriorSyncInject_ExecutesSyncInjectThenSubContainerInject()
    {
        var events = new List<string>();

#pragma warning disable CS0618 // Type or member is obsolete
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .Inject((_, _) => events.Add("prior_sync_inject"))
                .FromSubContainerResolve(sub =>
                {
                    sub.Bind<object>()
                        .FromInstance(new object())
                        .Inject((_, _) => events.Add("sub_sync_inject"));
                })
                .Initialize(_ => events.Add("parent_initialize"));
        }).Build(CancellationToken.None);
#pragma warning restore CS0618

        Assert.That(events, Is.EqualTo(new[]
        {
            "prior_sync_inject",
            "sub_sync_inject",
            "parent_initialize",
        }));
    }

    [Test]
    public void TestGetFromDelegateNullableAndGetFromAsyncDelegateNullable()
    {
        var bindings = new DiContainerBindings();

        var unsetBinding = bindings.Bind<string>();
        Assert.That(unsetBinding.GetFromDelegateNullable(), Is.Null);
        Assert.That(unsetBinding.GetFromAsyncDelegateNullable(), Is.Null);

        FromDelegate syncDelegate = _ => "sync";
        var syncBinding = bindings.Bind<object>().FromMethod(syncDelegate);
        Assert.That(syncBinding.GetFromDelegateNullable(), Is.SameAs(syncDelegate));
        Assert.That(syncBinding.GetFromAsyncDelegateNullable(), Is.Null);

        FromAsyncDelegate asyncDelegate = (_, _) => Task.FromResult<object?>("async");
        var asyncBinding = bindings.Bind<IDisposable>().FromMethodAsync(asyncDelegate);
        Assert.That(asyncBinding.GetFromAsyncDelegateNullable(), Is.SameAs(asyncDelegate));
        Assert.That(asyncBinding.GetFromDelegateNullable(), Is.Null);

        var instanceBinding = bindings.Bind<Exception>().FromInstance(new Exception());
        Assert.That(instanceBinding.GetFromDelegateNullable(), Is.Null);
        Assert.That(instanceBinding.GetFromAsyncDelegateNullable(), Is.Null);
    }
}