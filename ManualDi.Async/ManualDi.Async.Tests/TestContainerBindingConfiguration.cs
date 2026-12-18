using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestContainerBindingConfiguration
{
    [ManualDi]
    public class TestConfig;

    private sealed class OtherConfig;

    [Test]
    public async Task ResolveInstance_ProperlyResolveAfterInstanceIsAvailable()
    {
        var instance = new TestConfig();

        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                //Configs can't be resolved before they have been bound to the container
                var notFound = b.ResolveInstanceNullable<TestConfig>();
                var isNotFound = b.TryResolveInstance<TestConfig>(out _);
                Assert.That(notFound, Is.Null);
                Assert.That(isNotFound, Is.False);

                //Bind the config to the container
                b.Bind<TestConfig>().Default().FromInstance(instance);

                //Configs can be resolved at any time after they have been bound to the container
                var found = b.ResolveInstance<TestConfig>();
                Assert.That(found, Is.SameAs(instance));
            }).Build(CancellationToken.None);

        var resolvedInstance = container.Resolve<TestConfig>();
        Assert.That(resolvedInstance, Is.SameAs(instance));
    }

    [Test]
    public async Task ResolveInstance_UsingWithParentContainer_CanResolveInstanceOnSubContainer()
    {
        var instance = new TestConfig();

        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                //Bind the config to the container
                b.Bind<TestConfig>().Default().FromInstance(instance);
            }).Build(CancellationToken.None);

        await using var subContainer = await new DiContainerBindings()
            .WithParentContainer(container)
            .Install(b =>
            {
                //Sub container can resolve the instance from the parent container during installation
                var found = b.ResolveInstance<TestConfig>();
                Assert.That(found, Is.SameAs(instance));
            }).Build(CancellationToken.None);
    }

    [Test]
    public async Task ResolveInstance_UsingFromSubContainer_CanResolveInstanceOnSubContainer()
    {
        var instance = new TestConfig();

        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                //Bind the config to the container
                b.Bind<TestConfig>().Default().FromInstance(instance);

                //We are testing a sub container 
                b.BindSubContainer<string>(b =>
                {
                    b.Bind<string>().FromInstance("3");

                    //Assert that we can resolve the instance from the parent container
                    var resolved = b.ResolveInstanceNullable<TestConfig>();
                    Assert.That(resolved, Is.SameAs(instance));
                });
            }).Build(CancellationToken.None);
    }

    [Test]
    public async Task ResolveInstance_OnASubSubContainer_CanResolveInstance()
    {
        var instance = new TestConfig();

        await using var container = await new DiContainerBindings()
            .Install(b =>
            {
                //Bind the config to the container
                b.Bind<TestConfig>().Default().FromInstance(instance);
            }).Build(CancellationToken.None);

        await using var subContainer = await new DiContainerBindings()
            .WithParentContainer(container)
            .Install(b =>
            {
                //We are testing a sub sub container 
                b.BindSubContainer<string>(b =>
                {
                    b.Bind<string>().FromInstance("3");

                    //Assert that we can resolve the instance from the parent container
                    var resolved = b.ResolveInstanceNullable<TestConfig>();
                    Assert.That(resolved, Is.SameAs(instance));
                });
            }).Build(CancellationToken.None);
    }

    [Test]
    public void WithParentBindings_CanResolveInstanceFromParentBindings()
    {
        var instance = new TestConfig();
        var parentBindings = new DiContainerBindings()
            .Install(b => b.Bind<TestConfig>().FromInstance(instance));

        var childBindings = new DiContainerBindings();
        var returned = childBindings.WithParentBindings(parentBindings);

        Assert.That(returned, Is.SameAs(childBindings));
        Assert.That(childBindings.TryResolveInstance<TestConfig>(out var tryResolved), Is.True);
        Assert.That(tryResolved, Is.SameAs(instance));
        Assert.That(childBindings.ResolveInstanceNullable<TestConfig>(), Is.SameAs(instance));
        Assert.That(childBindings.ResolveInstance<TestConfig>(), Is.SameAs(instance));
    }

    [Test]
    public void WithParentBindings_MultiLevelAndShadowing_ResolvesNearestInstance()
    {
        var grandParentConfig = new TestConfig();
        var grandParentOther = new OtherConfig();
        var parentConfig = new TestConfig();
        var childConfig = new TestConfig();

        var grandParentBindings = new DiContainerBindings().Install(b =>
        {
            b.Bind<TestConfig>().FromInstance(grandParentConfig);
            b.Bind<OtherConfig>().FromInstance(grandParentOther);
        });

        var parentBindings = new DiContainerBindings()
            .WithParentBindings(grandParentBindings)
            .Install(b => b.Bind<TestConfig>().FromInstance(parentConfig));

        Assert.That(parentBindings.ResolveInstance<TestConfig>(), Is.SameAs(parentConfig));
        Assert.That(parentBindings.ResolveInstance<OtherConfig>(), Is.SameAs(grandParentOther));

        var childBindings = new DiContainerBindings()
            .WithParentBindings(parentBindings)
            .Install(b => b.Bind<TestConfig>().FromInstance(childConfig));

        Assert.That(childBindings.ResolveInstance<TestConfig>(), Is.SameAs(childConfig));
        Assert.That(childBindings.ResolveInstance<OtherConfig>(), Is.SameAs(grandParentOther));
    }

    [Test]
    public async Task WithParentBindings_ChainedToParentContainer_ResolvesFromGrandParentContainer()
    {
        var instance = new TestConfig();
        await using var rootContainer = await new DiContainerBindings()
            .Install(b => b.Bind<TestConfig>().FromInstance(instance))
            .Build(CancellationToken.None);

        var parentBindings = new DiContainerBindings().WithParentContainer(rootContainer);
        var childBindings = new DiContainerBindings().WithParentBindings(parentBindings);

        Assert.That(childBindings.TryResolveInstance<TestConfig>(out var tryResolved), Is.True);
        Assert.That(tryResolved, Is.SameAs(instance));
        Assert.That(childBindings.ResolveInstanceNullable<TestConfig>(), Is.SameAs(instance));
        Assert.That(childBindings.ResolveInstance<TestConfig>(), Is.SameAs(instance));
    }

    [Test]
    public async Task WithParentBindings_DoesNotInheritRuntimeBindingsOnBuild()
    {
        var parentBindings = new DiContainerBindings()
            .Install(b => b.Bind<string>().FromInstance("parent"));

        await using var childContainer = await new DiContainerBindings()
            .WithParentBindings(parentBindings)
            .Build(CancellationToken.None);

        Assert.That(childContainer.WouldResolve<string>(), Is.False);
        Assert.That(childContainer.ResolveNullable<string>(), Is.Null);
    }

    [Test]
    public async Task WithParentBindings_And_WithParentContainer_AreMutuallyExclusive()
    {
        await using var parentContainer = await new DiContainerBindings().Build(CancellationToken.None);
        var parentBindings = new DiContainerBindings();

        var containerFirst = new DiContainerBindings().WithParentContainer(parentContainer);
        Assert.Throws<InvalidOperationException>(() => containerFirst.WithParentBindings(parentBindings));
        Assert.Throws<InvalidOperationException>(() => containerFirst.WithParentBindings(null));

        var bindingsFirst = new DiContainerBindings().WithParentBindings(parentBindings);
        Assert.Throws<InvalidOperationException>(() => bindingsFirst.WithParentContainer(parentContainer));
        Assert.Throws<InvalidOperationException>(() => bindingsFirst.WithParentContainer(null));

        // Clearing one with null allows setting the other
        bindingsFirst.WithParentBindings(null).WithParentContainer(parentContainer);
        containerFirst.WithParentContainer(null).WithParentBindings(parentBindings);
    }

    [Test]
    public void ResolveInstance_WhenNotBound_ThrowsInvalidOperationException()
    {
        var bindings = new DiContainerBindings();
        var ex = Assert.Throws<InvalidOperationException>(() => bindings.ResolveInstance<TestConfig>());
        Assert.That(ex!.Message, Is.EqualTo($"Could not resolve instance for binding of type {typeof(TestConfig).FullName} injected into null"));
    }

    [Test]
    public void ResolveInstance_WhenBoundWithFromMethod_IsNotResolvedAsInstance()
    {
        var parentBindings = new DiContainerBindings()
            .Install(b => b.Bind<TestConfig>().FromMethod(_ => new TestConfig()));

        Assert.That(parentBindings.TryResolveInstance<TestConfig>(out _), Is.False);
        Assert.That(parentBindings.ResolveInstanceNullable<TestConfig>(), Is.Null);
        Assert.Throws<InvalidOperationException>(() => parentBindings.ResolveInstance<TestConfig>());

        var childBindings = new DiContainerBindings().WithParentBindings(parentBindings);
        Assert.That(childBindings.TryResolveInstance<TestConfig>(out _), Is.False);
        Assert.That(childBindings.ResolveInstanceNullable<TestConfig>(), Is.Null);
        Assert.Throws<InvalidOperationException>(() => childBindings.ResolveInstance<TestConfig>());
    }
}