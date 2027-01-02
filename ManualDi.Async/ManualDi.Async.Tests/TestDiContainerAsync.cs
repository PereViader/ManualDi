using System;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerAsync
{
    [Test]
    public async Task TestAsyncCreate()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromMethodAsync((_, _) => Task.FromResult("1"));
        }).Build(CancellationToken.None);

        var value = container.Resolve<string>();
        Assert.That(value, Is.EqualTo("1")); 
    }
    
    [Test]
    public async Task TestAsyncSingleCalledOnce()
    {
        var createDelegate = Substitute.For<FromAsyncDelegate<string>>();
        createDelegate
            .Invoke(Arg.Any<IDiContainer>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("1"));
        
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromMethodAsync(createDelegate);
        }).Build(CancellationToken.None);
        
        await createDelegate.Received(1).Invoke(Arg.Any<IDiContainer>(), Arg.Any<CancellationToken>())!;
    }
    
    [Test]
    public async Task TestAsyncDifferentApparentAndConcrete()
    {
        var createDelegate = Substitute.For<FromAsyncDelegate<string>>();
        createDelegate
            .Invoke(Arg.Any<IDiContainer>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("1"));
        
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object, string>().FromMethodAsync(createDelegate);
        }).Build(CancellationToken.None);

        var resolution = container.Resolve<object>();
        Assert.That(resolution, Is.EqualTo("1"));
    }
    
    [Test]
    public async Task TestAsyncBindingOrder()
    {
        var createDelegate = Substitute.For<FromAsyncDelegate<string>>();
        createDelegate
            .Invoke(Arg.Any<IDiContainer>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("1"));
        var injectDelegate1 = Substitute.For<InjectDelegate<string>>();
        var injectDelegate2 = Substitute.For<InjectDelegate<string>>();
        var initializeDelegate1 = Substitute.For<InitializeDelegate<string>>();
        var initializeDelegate2 = Substitute.For<InitializeDelegate<string>>();
        var initializeAsyncDelegate = Substitute.For<InitializeAsyncDelegate<string>>();
        var disposeDelegate = Substitute.For<DisposeDelegate<string>>();
        var disposeAsyncDelegate = Substitute.For<DisposeAsyncDelegate<string>>();
        
        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>()
                .FromMethodAsync(createDelegate)
                .Inject(injectDelegate1)
                .Inject(injectDelegate2)
                .Initialize(initializeDelegate1)
                .InitializeAsync(initializeAsyncDelegate)
                .Initialize(initializeDelegate2)
                .DisposeAsync(disposeAsyncDelegate)
                .Dispose(disposeDelegate);
        }).Build(CancellationToken.None);

        await container.DisposeAsync();

        Received.InOrder(() =>
        {
            createDelegate.Invoke(Arg.Any<IDiContainer>(), Arg.Any<CancellationToken>());
            injectDelegate1.Invoke(Arg.Any<string>(), Arg.Any<IDiContainer>());
            injectDelegate2.Invoke(Arg.Any<string>(), Arg.Any<IDiContainer>());
            initializeDelegate1.Invoke(Arg.Any<string>());
            initializeAsyncDelegate.Invoke(Arg.Any<string>(), Arg.Any<CancellationToken>());
            initializeDelegate2.Invoke(Arg.Any<string>());
            disposeDelegate.Invoke(Arg.Any<string>());
            disposeAsyncDelegate.Invoke(Arg.Any<string>());
        });
    }
}