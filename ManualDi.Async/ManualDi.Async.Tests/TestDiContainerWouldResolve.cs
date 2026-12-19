using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerWouldResolve
{
    private interface IService;
    private sealed class Service : IService;

    [Test]
    public async Task TestWouldResolveWithoutCondition()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
        }).Build(CancellationToken.None);

        Assert.That(container.WouldResolve<string>(), Is.True);
        Assert.That(container.WouldResolve<object>(), Is.False);
    }

    [Test]
    public async Task TestWouldResolveAsyncWithoutCondition()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<string>>().FromInstance(Task.FromResult("1"));
        }).Build(CancellationToken.None);

        Assert.That(container.WouldResolveAsync<string>(), Is.True);
        Assert.That(container.WouldResolveAsync<object>(), Is.False);
        Assert.That(container.WouldResolveAsync(typeof(string)), Is.True);
        Assert.That(container.WouldResolveAsync(typeof(object)), Is.False);
    }

    [Test]
    public async Task TestWouldResolveByTypeAndContainerDirect()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("1");
            b.Bind<IService, Service>().FromInstance(new Service());
            b.Bind<object>().FromInstance(new object());
            b.Unbind<object>();
        }).Build(CancellationToken.None);

        Assert.That(container.WouldResolve(typeof(string)), Is.True);
        Assert.That(container.WouldResolve(typeof(IService)), Is.True);
        Assert.That(container.WouldResolve(typeof(Service)), Is.False);
        Assert.That(container.WouldResolve(typeof(object)), Is.False);

        Assert.That(container.WouldResolveContainer(typeof(string)), Is.True);
        Assert.That(container.WouldResolveContainer(typeof(object)), Is.False);
    }

    [Test]
    public async Task TestWouldResolve_ParentContainer_GenericAndByType()
    {
        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(new Service());
            b.Bind<Task<string>>().FromInstance(Task.FromResult("1"));
        }).Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Build(CancellationToken.None);

        Assert.That(child.WouldResolve<IService>(), Is.True);
        Assert.That(child.WouldResolve(typeof(IService)), Is.True);
        Assert.That(child.WouldResolveContainer(typeof(IService)), Is.True);
        Assert.That(child.WouldResolveAsync<string>(), Is.True);
        Assert.That(child.WouldResolveAsync(typeof(string)), Is.True);
        Assert.That(child.WouldResolve<string>(), Is.False);
        Assert.That(child.WouldResolve(typeof(string)), Is.False);
    }
}