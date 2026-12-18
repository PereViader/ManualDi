using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestDiContainerWouldResolve
{
    private interface IService;
    private sealed class Service : IService;

    [Test]
    public void TestWouldResolveWithoutCondition()
    {
        var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
        }).Build();

        Assert.That(container.WouldResolve<string>(), Is.True);
        Assert.That(container.WouldResolve<object>(), Is.False);
    }

    [Test]
    public void TestWouldResolveByTypeAndContainerDirect()
    {
        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
            b.Bind<IService, Service>().FromInstance(new Service());
            b.Bind<object>().FromInstance(new object());
            b.Unbind<object>();
        }).Build();

        Assert.That(container.WouldResolve(typeof(string)), Is.True);
        Assert.That(container.WouldResolve(typeof(IService)), Is.True);
        Assert.That(container.WouldResolve(typeof(Service)), Is.False);
        Assert.That(container.WouldResolve(typeof(object)), Is.False);

        Assert.That(container.WouldResolveContainer(typeof(string)), Is.True);
        Assert.That(container.WouldResolveContainer(typeof(object)), Is.False);
    }

    [Test]
    public void TestWouldResolve_ParentContainer_GenericAndByType()
    {
        using var parent = new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(new Service());
        }).Build();

        using var child = new DiContainerBindings()
            .WithParentContainer(parent)
            .Build();

        Assert.That(child.WouldResolve<IService>(), Is.True);
        Assert.That(child.WouldResolve(typeof(IService)), Is.True);
        Assert.That(child.WouldResolveContainer(typeof(IService)), Is.True);
        Assert.That(child.WouldResolve<string>(), Is.False);
        Assert.That(child.WouldResolve(typeof(string)), Is.False);
    }
}