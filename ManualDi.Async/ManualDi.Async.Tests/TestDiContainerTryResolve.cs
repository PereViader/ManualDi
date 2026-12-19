using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerTryResolve
{
    private interface IService;
    private sealed class Service : IService;

    [Test]
    public async Task TestTryResolveSuccess()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
        }).Build(CancellationToken.None);

        var success = container.TryResolve<string>(out var resolution);
        Assert.That(success, Is.True);
        Assert.That(resolution, Is.EqualTo("1"));
    }

    [Test]
    public async Task TestTryResolveFailure()
    {
        await using var container = await new DiContainerBindings().Build(CancellationToken.None);

        var success = container.TryResolve<string>(out _);
        Assert.That(success, Is.False);
    }

    [Test]
    public async Task TestTryResolveByType_SuccessAndFailure()
    {
        var service = new Service();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
            b.Bind<IService, Service>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return service;
            });
        }).Build(CancellationToken.None);

        Assert.That(container.TryResolve(typeof(string), out var strResolution), Is.True);
        Assert.That(strResolution, Is.EqualTo("1"));

        Assert.That(container.TryResolve(typeof(IService), out var serviceResolution), Is.True);
        Assert.That(serviceResolution, Is.SameAs(service));

        Assert.That(container.TryResolve(typeof(Service), out var concreteResolution), Is.False);
        Assert.That(concreteResolution, Is.Null);

        Assert.That(container.TryResolve(typeof(object), out var unboundResolution), Is.False);
        Assert.That(unboundResolution, Is.Null);
    }

    [Test]
    public async Task TestTryResolve_ParentContainer_GenericAndByType()
    {
        var service = new Service();

        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
        }).Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Build(CancellationToken.None);

        Assert.That(child.TryResolve<IService>(out var genericResolved), Is.True);
        Assert.That(genericResolved, Is.SameAs(service));

        Assert.That(child.TryResolve(typeof(IService), out var typeResolved), Is.True);
        Assert.That(typeResolved, Is.SameAs(service));

        Assert.That(child.TryResolve(typeof(string), out var missing), Is.False);
        Assert.That(missing, Is.Null);
    }
}