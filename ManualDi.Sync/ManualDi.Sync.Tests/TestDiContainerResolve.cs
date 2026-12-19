using System;
using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestDiContainerResolve
{
    private interface IService;
    private sealed class Service : IService;
    private sealed class Consumer(IService service)
    {
        public IService Service { get; } = service;
    }

    [Test]
    public void TestResolve_GenericAndByType_BoundAndInterfaceAndParent()
    {
        var service = new Service();
        var parentText = "parent-value";

        using var parent = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance(parentText);
        }).Build();

        using var container = new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<IService, Service>().FromInstance(service);
            })
            .Build();

        Assert.That(container.Resolve<IService>(), Is.SameAs(service));
        Assert.That(container.Resolve(typeof(IService)), Is.SameAs(service));
        Assert.That(container.Resolve<string>(), Is.EqualTo(parentText));
        Assert.That(container.Resolve(typeof(string)), Is.EqualTo(parentText));
    }

    [Test]
    public void TestResolve_ByType_WhenUnboundOrOnlyInterfaceBound_ThrowsWithExpectedMessage()
    {
        var service = new Service();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
        }).Build();

        var exMissing = Assert.Throws<InvalidOperationException>(() => container.Resolve(typeof(string)));
        Assert.That(exMissing!.Message, Is.EqualTo($"Could not resolve element of type {typeof(string).FullName} injected into null"));

        var exConcrete = Assert.Throws<InvalidOperationException>(() => container.Resolve(typeof(Service)));
        Assert.That(exConcrete!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Service).FullName} injected into null"));
    }

    [Test]
    public void TestResolve_ByType_NestedResolutionFailure_IncludesInjectedIntoType()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
        {
            new DiContainerBindings().Install(b =>
            {
                b.Bind<Consumer>().FromMethod(c => new Consumer((IService)c.Resolve(typeof(IService))));
            }).Build();
        });

        Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(IService).FullName} injected into {typeof(Consumer).FullName}"));
    }

    [Test]
    public void TestResolveContainer_BoundUnboundAndParent()
    {
        var service = new Service();
        var parentObj = new object();

        using var parent = new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(parentObj);
        }).Build();

        using var container = new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<IService, Service>().FromInstance(service);
            })
            .Build();

        Assert.That(container.ResolveContainer(typeof(IService)), Is.SameAs(service));
        Assert.That(container.ResolveContainer(typeof(object)), Is.SameAs(parentObj));
        Assert.That(container.ResolveContainer(typeof(string)), Is.Null);
        Assert.That(container.ResolveContainer(typeof(Service)), Is.Null);
    }
}
