using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerLazy
{
    [Test]
    public async Task TestNonLazy_FromMethod()
    {
        var builderFunc = Substitute.For<FromDelegate<object>>();
        builderFunc.Invoke(Arg.Any<IDiContainer>()).Returns(new object());

        await using var _ = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromMethod(builderFunc);
        }).Build(CancellationToken.None);

        builderFunc.Received(1).Invoke(Arg.Any<IDiContainer>());
    }

    [Test]
    public async Task TestNonLazy_FromMethodAsync()
    {
        var builderFunc = Substitute.For<FromAsyncDelegate<object>>();
        builderFunc
            .Invoke(Arg.Any<IDiContainer>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new object()));

        await using var _ = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromMethodAsync(builderFunc);
        }).Build(CancellationToken.None);

        await builderFunc.Received(1).Invoke(Arg.Any<IDiContainer>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task TestNonLazy_MultipleBindingsForSameApparentType_AllInstantiatedOnBuild()
    {
        int count = 0;

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromMethod(_ =>
            {
                count++;
                return "a";
            });
            b.Bind<string>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                count++;
                return "b";
            });
        }).Build(CancellationToken.None);

        Assert.That(count, Is.EqualTo(2));
        Assert.That(container.ResolveAll<string>(), Is.EqualTo(new[] { "a", "b" }));
    }
}
