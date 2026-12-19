using System.Reflection;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestDiContainerInitialize
{
    [Test]
    public void TestInitialize()
    {
        var instance = new object();
        var initializationDelegate = Substitute.For<InstanceContainerDelegate>();

        var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .Initialize(initializationDelegate);
        }).Build();

        _ = container.Resolve<object>();

        initializationDelegate.Received(1).Invoke(Arg.Is(instance), Arg.Is(container));
    }

    [Test]
    public void TestDiContainerInitializeIsInternal()
    {
        var publicInitialize = typeof(DiContainer).GetMethod(
            "Initialize",
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
        Assert.That(publicInitialize, Is.Null);

        var internalInitialize = typeof(DiContainer).GetMethod(
            "Initialize",
            BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(internalInitialize, Is.Not.Null);
        Assert.That(internalInitialize!.IsAssembly, Is.True);
    }
}