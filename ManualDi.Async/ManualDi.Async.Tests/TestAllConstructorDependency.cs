using System;
using System.Collections.Generic;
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
}
