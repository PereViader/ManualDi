using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestDiContainerTryResolve
{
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
}