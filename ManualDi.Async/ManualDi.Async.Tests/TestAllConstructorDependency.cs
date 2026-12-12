using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestAllConstructorDependency
{
    public interface IFoo;

    [ManualDi]
    public class Foo1 : IFoo;

    [ManualDi]
    public class Foo2 : IFoo;

    [ManualDi]
    public class Foo3 : IFoo;

    [ManualDi]
    public class FooConsumer
    {
        public IReadOnlyList<IFoo> Foos { get; }

        public FooConsumer(IReadOnlyList<IFoo> foos)
        {
            Foos = foos;
        }
    }

    [ManualDi]
    public class IntConsumer
    {
        public IReadOnlyList<int> Values { get; }

        public IntConsumer(IReadOnlyList<int> values)
        {
            Values = values;
        }
    }

    private class NullableFooConsumer
    {
        public IFoo? Foo { get; }

        public NullableFooConsumer(IFoo? foo)
        {
            Foo = foo;
        }
    }

    private class Foo2DependingOnConsumer : IFoo
    {
        public FooConsumer Consumer { get; }

        public Foo2DependingOnConsumer(FooConsumer consumer)
        {
            Consumer = consumer;
        }
    }

    private class Foo2DependingOnNullableConsumer : IFoo
    {
        public NullableFooConsumer Consumer { get; }

        public Foo2DependingOnNullableConsumer(NullableFooConsumer consumer)
        {
            Consumer = consumer;
        }
    }

    [ManualDi]
    public class CyclicFooConsumer
    {
        public IReadOnlyList<IFoo> Foos { get; private set; } = [];

        public void Inject([CyclicDependency] IReadOnlyList<IFoo> foos)
        {
            Foos = foos;
        }
    }

    [ManualDi]
    public class FooDependingOnCyclicConsumer : IFoo
    {
        public CyclicFooConsumer Consumer { get; }

        public FooDependingOnCyclicConsumer(CyclicFooConsumer consumer)
        {
            Consumer = consumer;
        }
    }

    [ManualDi]
    public class NullableFoosConsumer
    {
        public IReadOnlyList<IFoo> Foos { get; }
        public IReadOnlyList<IFoo>? NullableFoos { get; }

        public NullableFoosConsumer(IReadOnlyList<IFoo> foos, IReadOnlyList<IFoo>? nullableFoos)
        {
            Foos = foos;
            NullableFoos = nullableFoos;
        }
    }

    public sealed class LifecycleLog
    {
        public List<string> Events { get; } = [];
    }

    public interface IAsyncFoo : IAsyncDisposable
    {
        bool IsInitialized { get; }
    }

    [ManualDi]
    public class AsyncFoo1(LifecycleLog log) : IAsyncFoo
    {
        public bool IsInitialized { get; private set; }

        public async Task InitializeAsync(CancellationToken ct)
        {
            log.Events.Add("Foo1.InitStart");
            await Task.Yield();
            IsInitialized = true;
            log.Events.Add("Foo1.InitEnd");
        }

        public async ValueTask DisposeAsync()
        {
            log.Events.Add("Foo1.DisposeStart");
            await Task.Yield();
            log.Events.Add("Foo1.DisposeEnd");
        }
    }

    [ManualDi]
    public class AsyncFoo2(LifecycleLog log) : IAsyncFoo
    {
        public bool IsInitialized { get; private set; }

        public async Task InitializeAsync(CancellationToken ct)
        {
            log.Events.Add("Foo2.InitStart");
            await Task.Yield();
            IsInitialized = true;
            log.Events.Add("Foo2.InitEnd");
        }

        public async ValueTask DisposeAsync()
        {
            log.Events.Add("Foo2.DisposeStart");
            await Task.Yield();
            log.Events.Add("Foo2.DisposeEnd");
        }
    }

    [ManualDi]
    public class AsyncFooConsumer(IReadOnlyList<IAsyncFoo> foos, LifecycleLog log) : IAsyncDisposable
    {
        public bool AllFoosInitializedBeforeConsumerInit { get; private set; }

        public async Task InitializeAsync(CancellationToken ct)
        {
            AllFoosInitializedBeforeConsumerInit = foos.All(f => f.IsInitialized);
            log.Events.Add("Consumer.InitStart");
            await Task.Yield();
            log.Events.Add("Consumer.InitEnd");
        }

        public async ValueTask DisposeAsync()
        {
            log.Events.Add("Consumer.DisposeStart");
            await Task.Yield();
            log.Events.Add("Consumer.DisposeEnd");
        }
    }

    [Test]
    public async Task TestConsumerWiredBeforeMultipleBindingsResolvesAllInstances()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            // Consumer registered BEFORE the IFoo implementations
            b.Bind<FooConsumer>().Default().FromConstructor();
            b.Bind<IFoo, Foo1>().Default().FromConstructor();
            b.Bind<IFoo, Foo2>().Default().FromConstructor();
            b.Bind<IFoo, Foo3>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<FooConsumer>();

        Assert.That(consumer.Foos, Has.Count.EqualTo(3));
        Assert.That(consumer.Foos[0], Is.InstanceOf<Foo1>());
        Assert.That(consumer.Foos[1], Is.InstanceOf<Foo2>());
        Assert.That(consumer.Foos[2], Is.InstanceOf<Foo3>());
    }

    [Test]
    public async Task TestConsumerWiredBeforeMultipleValueTypeBindingsResolvesAllValues()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            // Consumer registered BEFORE the int bindings
            b.Bind<IntConsumer>().Default().FromConstructor();
            b.Bind<int>().FromMethod(_ => 1);
            b.Bind<int>().FromMethod(_ => 2);
            b.Bind<int>().FromMethod(_ => 3);
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<IntConsumer>();

        Assert.That(consumer.Values, Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [Test]
    public void TestCircularDependencyThroughSecondaryBindingThrows()
    {
        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<FooConsumer>().Default().FromConstructor();
                b.Bind<IFoo, Foo1>().Default().FromConstructor();
                b.Bind<IFoo, Foo2DependingOnConsumer>()
                    .FromMethod(c => new Foo2DependingOnConsumer(c.Resolve<FooConsumer>()))
                    .DependsOn(d => d.ConstructorDependency<FooConsumer>());
            }).Build(CancellationToken.None);
        });

        Assert.That(ex!.Message, Does.Contain("Circular dependency detected"));
    }

    [Test]
    public async Task TestNullableSingleDependencyDoesNotFalseCycleOnSecondaryBinding()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<NullableFooConsumer>()
                .FromMethod(c => new NullableFooConsumer(c.ResolveNullable<IFoo>()))
                .DependsOn(d => d.NullableConstructorDependency<IFoo>());

            b.Bind<IFoo, Foo1>().Default().FromConstructor();
            b.Bind<IFoo, Foo2DependingOnNullableConsumer>()
                .FromMethod(c => new Foo2DependingOnNullableConsumer(c.Resolve<NullableFooConsumer>()))
                .DependsOn(d => d.ConstructorDependency<NullableFooConsumer>());
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<NullableFooConsumer>();
        var foos = container.ResolveAll<IFoo>();

        Assert.That(consumer.Foo, Is.InstanceOf<Foo1>());
        Assert.That(foos, Has.Count.EqualTo(2));
        Assert.That(((Foo2DependingOnNullableConsumer)foos[1]).Consumer, Is.SameAs(consumer));
    }

    [Test]
    public async Task TestSubContainerResolvesAllFromChildAndParentWhenBoundBeforeParentBindings()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            // Subcontainer registered BEFORE parent IFoo bindings
            b.BindSubContainer<FooConsumer>(sub =>
            {
                // Consumer registered BEFORE child IFoo bindings
                sub.Bind<FooConsumer>().Default().FromConstructor();
                sub.Bind<IFoo, Foo1>().Default().FromConstructor();
                sub.Bind<IFoo, Foo2>().Default().FromConstructor();
            });

            b.Bind<IFoo, Foo3>().Default().FromConstructor();
            b.Bind<IFoo, Foo1>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<FooConsumer>();

        Assert.That(consumer.Foos, Has.Count.EqualTo(4));
        Assert.That(consumer.Foos, Has.None.Null);
        Assert.That(consumer.Foos[0], Is.InstanceOf<Foo1>());
        Assert.That(consumer.Foos[1], Is.InstanceOf<Foo2>());
        Assert.That(consumer.Foos[2], Is.InstanceOf<Foo3>());
        Assert.That(consumer.Foos[3], Is.InstanceOf<Foo1>());
    }

    [Test]
    public void TestDependencyExtractorAlwaysPropagatesAllConstructorDependencyToParent()
    {
        var dependencies = new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<IFoo, Foo1>().Default().FromConstructor();
                b.Bind<FooConsumer>().Default().FromConstructor();
            })
            .GatherDependencies();

        var dependencyResolver = Substitute.For<IDependencyResolver>();
        dependencies.Invoke(dependencyResolver);

        dependencyResolver.Received(1).AllConstructorDependency<IFoo>();
    }

    [Test]
    public void TestCyclicEnumerableInjectEmitsNullableInjectionDependency()
    {
        var dependencies = new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<CyclicFooConsumer>().Default().FromConstructor();
            })
            .GatherDependencies();

        var dependencyResolver = Substitute.For<IDependencyResolver>();
        dependencies.Invoke(dependencyResolver);

        dependencyResolver.Received(1).NullableInjectionDependency<IFoo>();
        dependencyResolver.DidNotReceive().AllConstructorDependency<IFoo>();
    }

    [Test]
    public async Task TestCyclicEnumerableInjectBreaksCycleAndResolvesAllInstances()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<CyclicFooConsumer>().Default().FromConstructor();
            b.Bind<IFoo, Foo1>().Default().FromConstructor();
            b.Bind<IFoo, FooDependingOnCyclicConsumer>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<CyclicFooConsumer>();

        Assert.That(consumer.Foos, Has.Count.EqualTo(2));
        Assert.That(consumer.Foos[0], Is.InstanceOf<Foo1>());
        Assert.That(consumer.Foos[1], Is.InstanceOf<FooDependingOnCyclicConsumer>());
        Assert.That(((FooDependingOnCyclicConsumer)consumer.Foos[1]).Consumer, Is.SameAs(consumer));
    }

    [Test]
    public async Task TestCyclicEnumerableInjectWithZeroRegistrationsResolvesEmpty()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<CyclicFooConsumer>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<CyclicFooConsumer>();

        Assert.That(consumer.Foos, Is.Empty);
    }

    [Test]
    public async Task TestAsyncLifecycleOrderingInitializeAsyncBeforeAndDisposeAsyncAfter()
    {
        var log = new LifecycleLog();

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<LifecycleLog>().FromInstance(log);
            // Consumer registered BEFORE the async IFoo implementations
            b.Bind<AsyncFooConsumer>().Default().FromConstructor();
            b.Bind<IAsyncFoo, AsyncFoo1>().Default().FromConstructor();
            b.Bind<IAsyncFoo, AsyncFoo2>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<AsyncFooConsumer>();
        Assert.That(consumer.AllFoosInitializedBeforeConsumerInit, Is.True);

        await container.DisposeAsync();

        Assert.That(log.Events, Is.EqualTo(new[]
        {
            "Foo1.InitStart",
            "Foo1.InitEnd",
            "Foo2.InitStart",
            "Foo2.InitEnd",
            "Consumer.InitStart",
            "Consumer.InitEnd",
            "Consumer.DisposeStart",
            "Consumer.DisposeEnd",
            "Foo2.DisposeStart",
            "Foo2.DisposeEnd",
            "Foo1.DisposeStart",
            "Foo1.DisposeEnd",
        }));
    }

    [Test]
    public async Task TestZeroRegistrationsResolvesEmptyAndNull()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<NullableFoosConsumer>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<NullableFoosConsumer>();

        Assert.That(consumer.Foos, Is.Empty);
        Assert.That(consumer.NullableFoos, Is.Null);
    }

    [Test]
    public async Task TestSubContainerZeroRegistrationsInChildAndParentResolvesEmptyAndNull()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.BindSubContainer<NullableFoosConsumer>(sub =>
            {
                sub.Bind<NullableFoosConsumer>().Default().FromConstructor();
            });
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<NullableFoosConsumer>();

        Assert.That(consumer.Foos, Is.Empty);
        Assert.That(consumer.NullableFoos, Is.Null);
    }

    private sealed class NumberedFoo(int id) : IFoo
    {
        public int Id { get; } = id;
    }

    [Test]
    public async Task TestConsumerWiredBeforeManyBindingsResolvesAllInOrder()
    {
        const int count = 500;
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<FooConsumer>().Default().FromConstructor();
            for (int i = 0; i < count; i++)
            {
                var id = i;
                b.Bind<IFoo, NumberedFoo>().FromMethod(_ => new NumberedFoo(id));
            }
        }).Build(CancellationToken.None);

        var consumer = container.Resolve<FooConsumer>();

        Assert.That(consumer.Foos, Has.Count.EqualTo(count));
        for (int i = 0; i < count; i++)
        {
            Assert.That(((NumberedFoo)consumer.Foos[i]).Id, Is.EqualTo(i));
        }
    }
}
