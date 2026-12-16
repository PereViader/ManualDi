using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerResolveNullable
{
    private interface IService;
    private sealed class Service : IService;

    [Test]
    public async Task TestResolveNullable_BoundAndUnboundReferenceType()
    {
        var service = new Service();
        var obj = new object();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<object>().FromInstance(obj);
        }).Build(CancellationToken.None);

        Assert.That(container.ResolveNullable<IService>(), Is.SameAs(service));
        Assert.That(container.ResolveNullable<object>(), Is.SameAs(obj));
        Assert.That(container.ResolveNullable<string>(), Is.Null);
        Assert.That(container.ResolveNullable<Service>(), Is.Null);
    }

    [Test]
    public async Task TestResolveNullableByType_BoundAndUnbound()
    {
        var service = new Service();
        var obj = new object();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<object>().FromInstance(obj);
        }).Build(CancellationToken.None);

        Assert.That(container.ResolveNullable(typeof(IService)), Is.SameAs(service));
        Assert.That(container.ResolveNullable(typeof(object)), Is.SameAs(obj));
        Assert.That(container.ResolveNullable(typeof(string)), Is.Null);
        Assert.That(container.ResolveNullable(typeof(Service)), Is.Null);
    }

    [Test]
    public async Task TestResolveNullable_ParentContainer()
    {
        var parentService = new Service();
        var parentObj = new object();

        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(parentService);
            b.Bind<object>().FromInstance(parentObj);
        }).Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Build(CancellationToken.None);

        Assert.That(child.ResolveNullable<IService>(), Is.SameAs(parentService));
        Assert.That(child.ResolveNullable<object>(), Is.SameAs(parentObj));
        Assert.That(child.ResolveNullable(typeof(IService)), Is.SameAs(parentService));
        Assert.That(child.ResolveNullable(typeof(object)), Is.SameAs(parentObj));
        Assert.That(child.ResolveNullable<string>(), Is.Null);
        Assert.That(child.ResolveNullable(typeof(string)), Is.Null);
    }

    [Test]
    public async Task TestResolveNullable_AsyncCreatedBinding_ResolvesSynchronously()
    {
        var service = new Service();
        var obj = new object();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return service;
            });
            b.Bind<object>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return obj;
            });
        }).Build(CancellationToken.None);

        Assert.That(container.ResolveNullable<IService>(), Is.SameAs(service));
        Assert.That(container.ResolveNullable<object>(), Is.SameAs(obj));
        Assert.That(container.ResolveNullable(typeof(IService)), Is.SameAs(service));
        Assert.That(container.ResolveNullable(typeof(object)), Is.SameAs(obj));
    }
}
