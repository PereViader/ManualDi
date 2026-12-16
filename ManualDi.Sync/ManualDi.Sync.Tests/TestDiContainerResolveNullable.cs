using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestDiContainerResolveNullable
{
    private interface IService;
    private sealed class Service : IService;

    [Test]
    public void TestResolveNullable_BoundAndUnboundReferenceType()
    {
        var service = new Service();
        var obj = new object();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<object>().FromInstance(obj);
        }).Build();

        Assert.That(container.ResolveNullable<IService>(), Is.SameAs(service));
        Assert.That(container.ResolveNullable<object>(), Is.SameAs(obj));
        Assert.That(container.ResolveNullable<string>(), Is.Null);
        Assert.That(container.ResolveNullable<Service>(), Is.Null);
    }

    [Test]
    public void TestResolveNullableByType_BoundAndUnbound()
    {
        var service = new Service();
        var obj = new object();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<object>().FromInstance(obj);
        }).Build();

        Assert.That(container.ResolveNullable(typeof(IService)), Is.SameAs(service));
        Assert.That(container.ResolveNullable(typeof(object)), Is.SameAs(obj));
        Assert.That(container.ResolveNullable(typeof(string)), Is.Null);
        Assert.That(container.ResolveNullable(typeof(Service)), Is.Null);
    }

    [Test]
    public void TestResolveNullable_ParentContainer()
    {
        var parentService = new Service();
        var parentObj = new object();

        using var parent = new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(parentService);
            b.Bind<object>().FromInstance(parentObj);
        }).Build();

        using var child = new DiContainerBindings()
            .WithParentContainer(parent)
            .Build();

        Assert.That(child.ResolveNullable<IService>(), Is.SameAs(parentService));
        Assert.That(child.ResolveNullable<object>(), Is.SameAs(parentObj));
        Assert.That(child.ResolveNullable(typeof(IService)), Is.SameAs(parentService));
        Assert.That(child.ResolveNullable(typeof(object)), Is.SameAs(parentObj));
        Assert.That(child.ResolveNullable<string>(), Is.Null);
        Assert.That(child.ResolveNullable(typeof(string)), Is.Null);
    }
}
