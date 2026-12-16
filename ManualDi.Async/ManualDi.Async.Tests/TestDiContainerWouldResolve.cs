using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerWouldResolve
{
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
}