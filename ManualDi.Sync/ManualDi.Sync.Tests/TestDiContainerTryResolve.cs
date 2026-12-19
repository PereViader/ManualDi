using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestDiContainerTryResolve
{
    private interface IService;
    private sealed class Service : IService;

    [Test]
    public void TestTryResolveSuccess()
    {
        var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
        }).Build();

        var success = container.TryResolve<string>(out string? resolution);
        Assert.That(success, Is.True);
        Assert.That(resolution, Is.EqualTo("1"));
    }

    [Test]
    public void TestTryResolveFailure()
    {
        var container = new DiContainerBindings().Build();

        var success = container.TryResolve<string>(out _);
        Assert.That(success, Is.False);
    }

    [Test]
    public void TestTryResolveByType_SuccessAndFailure()
    {
        var service = new Service();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
            b.Bind<IService, Service>().FromInstance(service);
        }).Build();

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
    public void TestTryResolve_ParentContainer_GenericAndByType()
    {
        var service = new Service();

        using var parent = new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
        }).Build();

        using var child = new DiContainerBindings()
            .WithParentContainer(parent)
            .Build();

        Assert.That(child.TryResolve<IService>(out var genericResolved), Is.True);
        Assert.That(genericResolved, Is.SameAs(service));

        Assert.That(child.TryResolve(typeof(IService), out var typeResolved), Is.True);
        Assert.That(typeResolved, Is.SameAs(service));

        Assert.That(child.TryResolve(typeof(string), out var missing), Is.False);
        Assert.That(missing, Is.Null);
    }
}