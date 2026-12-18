using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerResolve
{
    private interface IService;
    private sealed class Service : IService;
    private sealed class Consumer(IService service)
    {
        public IService Service { get; } = service;
    }

    [Test]
    public async Task TestResolve_GenericAndByType_BoundInterfaceParentAndAsyncCreated()
    {
        var service = new Service();
        var asyncObj = new object();
        var parentText = "parent-value";

        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance(parentText);
        }).Build(CancellationToken.None);

        await using var container = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<IService, Service>().FromInstance(service);
                b.Bind<object>().FromMethodAsync(async (_, _) =>
                {
                    await Task.Yield();
                    return asyncObj;
                });
            })
            .Build(CancellationToken.None);

        Assert.That(container.Resolve<IService>(), Is.SameAs(service));
        Assert.That(container.Resolve(typeof(IService)), Is.SameAs(service));
        Assert.That(container.Resolve(typeof(object)), Is.SameAs(asyncObj));
        Assert.That(container.Resolve<string>(), Is.EqualTo(parentText));
        Assert.That(container.Resolve(typeof(string)), Is.EqualTo(parentText));
    }

    [Test]
    public async Task TestResolve_ByType_WhenUnboundOrOnlyInterfaceBound_ThrowsWithExpectedMessage()
    {
        var service = new Service();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
        }).Build(CancellationToken.None);

        var exMissing = Assert.Throws<InvalidOperationException>(() => container.Resolve(typeof(string)));
        Assert.That(exMissing!.Message, Is.EqualTo($"Could not resolve element of type {typeof(string).FullName} injected into null"));

        var exConcrete = Assert.Throws<InvalidOperationException>(() => container.Resolve(typeof(Service)));
        Assert.That(exConcrete!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Service).FullName} injected into null"));
    }

    [Test]
    public void TestResolve_ByType_NestedResolutionFailure_IncludesInjectedIntoType()
    {
        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<Consumer>().FromMethod(c => new Consumer((IService)c.Resolve(typeof(IService))));
            }).Build(CancellationToken.None);
        });

        Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(IService).FullName} injected into {typeof(Consumer).FullName}"));
    }

    [Test]
    public async Task TestResolveContainer_BoundUnboundAndParent()
    {
        var service = new Service();
        var parentObj = new object();

        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(parentObj);
        }).Build(CancellationToken.None);

        await using var container = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<IService, Service>().FromInstance(service);
            })
            .Build(CancellationToken.None);

        Assert.That(container.ResolveContainer(typeof(IService)), Is.SameAs(service));
        Assert.That(container.ResolveContainer(typeof(object)), Is.SameAs(parentObj));
        Assert.That(container.ResolveContainer(typeof(string)), Is.Null);
        Assert.That(container.ResolveContainer(typeof(Service)), Is.Null);
    }
}
