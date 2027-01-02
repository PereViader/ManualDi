using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerInject
{
    private sealed class CustomInjectException : Exception { }

    [Test]
    public async Task TestInject()
    {
        var instance = new object();
        var injectMethod = Substitute.For<InjectDelegate<object>>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(instance)
                .Inject(injectMethod)
                .Inject(injectMethod);
        }).Build(CancellationToken.None);

        _ = container.Resolve<object>();

        injectMethod.Received(2).Invoke(Arg.Is(instance), Arg.Is(container));
    }

    [Test]
    public async Task TestInjectMultiple_ExecutesInOrderBeforeInitialize()
    {
        var events = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>()
                .FromInstance(new object())
                .Inject((_, _) => events.Add("sync1"))
                .Inject((_, _) => events.Add("sync2"))
                .Initialize(_ => events.Add("initialize"));
        }).Build(CancellationToken.None);

        Assert.That(events, Is.EqualTo(new[] { "sync1", "sync2", "initialize" }));
    }

    [Test]
    public void TestInject_WhenThrows_DoesNotInvokeSubsequentAndDisposes()
    {
        var expected = new CustomInjectException();
        var secondCalled = false;
        var disposed = false;

        var thrown = Assert.ThrowsAsync<CustomInjectException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.QueueDispose(() => disposed = true);
                b.Bind<object>()
                    .FromInstance(new object())
                    .Inject((_, _) => throw expected)
                    .Inject((_, _) => secondCalled = true);
            }).Build(CancellationToken.None);
        });

        Assert.That(thrown, Is.SameAs(expected));
        Assert.That(secondCalled, Is.False);
        Assert.That(disposed, Is.True);
    }
}