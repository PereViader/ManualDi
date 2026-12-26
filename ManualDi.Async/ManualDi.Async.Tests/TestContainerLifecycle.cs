using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestContainerLifecycle
{
    public interface IChild1 : IDisposable
    {
        void Inject();
        void Initialize();
    }
    
    public interface IChild1Child : IAsyncDisposable
    {
        void Inject();
        Task InitializeAsync();
    }
    
    public interface IChild2 : IAsyncDisposable
    {
        void Inject();
        Task InitializeAsync();
    }
    
    public interface IChild2Child : IDisposable
    {
        void Inject();
        void Initialize();
    }

    public interface IStartup : IAsyncDisposable
    {
        void Inject();
        Task InitializeAsync();
        void Run();
    }

    [Test]
    public async Task TestLifecycle()
    {
        var child1 = Substitute.For<IChild1>();
        var child2 = Substitute.For<IChild2>();
        var child1Child = Substitute.For<IChild1Child>();
        var child2Child = Substitute.For<IChild2Child>();
        var startup = Substitute.For<IStartup>();
        var startupAsyncAction = Substitute.For<Action>();
        
        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IChild1>()
                .FromMethod(_ => child1)
                .DependsOn(d => d.ConstructorDependency<IChild1Child>())
                .Inject((o, c) => ((IChild1)o).Inject())
                .Initialize(o => ((IChild1)o).Initialize());

            b.Bind<IChild2Child>()
                .FromInstance(child2Child)
                .Inject((o, c) => ((IChild2Child)o).Inject())
                .Initialize(o => ((IChild2Child)o).Initialize());

            b.Bind<IChild1Child>()
                .FromInstance(child1Child)
                .Inject((o, c) => ((IChild1Child)o).Inject())
                .InitializeAsync((o, _) => ((IChild1Child)o).InitializeAsync());

            b.Bind<IChild2>()
                .FromInstance(child2)
                .DependsOn(d => d.ConstructorDependency<IChild2Child>())
                .Inject((o, c) => ((IChild2)o).Inject())
                .InitializeAsync((o, _) => ((IChild2)o).InitializeAsync());

            b.Bind<IStartup>()
                .FromInstance(startup)
                .DependsOn(d =>
                {
                    d.ConstructorDependency<IChild1>();
                    d.ConstructorDependency<IChild2>();
                })
                .Inject((o, c) => ((IStartup)o).Inject())
                .InitializeAsync((o, _) => ((IStartup)o).InitializeAsync());

            
            b.QueueStartup<IStartup>(e => e.Run());
            b.QueueStartupAsync<IStartup>((e, ct) =>
            {
                startupAsyncAction.Invoke();
                return Task.CompletedTask;
            });
        }).Build(CancellationToken.None);
        
        await container.DisposeAsync();
        
        Received.InOrder(() =>
        {
            child1Child.Inject();
            child1.Inject();
            child2Child.Inject();
            child2.Inject();
            startup.Inject();
            
            child1Child.InitializeAsync();
            child1.Initialize();
            child2Child.Initialize();
            child2.InitializeAsync();
            startup.InitializeAsync();

            startup.Run();
            startupAsyncAction.Invoke();

            startup.DisposeAsync();
            child2.DisposeAsync();
            child2Child.Dispose();
            child1.Dispose();
            child1Child.DisposeAsync();
        });
    }

    private sealed class CaptureTarget
    {
        public int Hits;
    }

    private sealed class SubRoot
    {
    }

    private sealed class AsyncCreated
    {
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<(
        IDiContainer Container,
        WeakReference DependsRef,
        WeakReference FromRef,
        WeakReference FromAsyncRef,
        WeakReference InjectRef,
        WeakReference InitRef,
        WeakReference InitAsyncRef,
        WeakReference SubBindingsRef,
        WeakReference SubDependsRef,
        WeakReference SubFromAsyncRef,
        WeakReference SubInjectRef,
        WeakReference SubInitAsyncRef)> BuildContainerWithCapturedReferencesAsync()
    {
        var dependsCapture = new CaptureTarget();
        var fromCapture = new CaptureTarget();
        var fromAsyncCapture = new CaptureTarget();
        var injectCapture = new CaptureTarget();
        var initCapture = new CaptureTarget();
        var initAsyncCapture = new CaptureTarget();
        var subDependsCapture = new CaptureTarget();
        var subFromAsyncCapture = new CaptureTarget();
        var subInjectCapture = new CaptureTarget();
        var subInitAsyncCapture = new CaptureTarget();
        WeakReference? subBindingsRef = null;

        var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("from-instance");
            b.Bind<object>()
                .DependsOn(d =>
                {
                    dependsCapture.Hits++;
                    d.ConstructorDependency<string>();
                })
                .FromMethod(_ =>
                {
                    fromCapture.Hits++;
                    return new object();
                })
                .Inject((_, _) => injectCapture.Hits++)
                .Initialize(_ => initCapture.Hits++);

            b.Bind<AsyncCreated>()
                .FromMethodAsync(async (_, _) =>
                {
                    await Task.Yield();
                    fromAsyncCapture.Hits++;
                    return new AsyncCreated();
                })
                .InitializeAsync(async (_, _) =>
                {
                    await Task.Yield();
                    initAsyncCapture.Hits++;
                });

            b.Bind<object>()
                .FromInstance("multi-second");

            b.BindSubContainer<SubRoot>(sub =>
            {
                subBindingsRef = new WeakReference(sub);
                sub.Bind<SubRoot>()
                    .DependsOn(d =>
                    {
                        subDependsCapture.Hits++;
                        d.ConstructorDependency<string>();
                    })
                    .FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        subFromAsyncCapture.Hits++;
                        return new SubRoot();
                    })
                    .Inject((_, _) => subInjectCapture.Hits++)
                    .InitializeAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        subInitAsyncCapture.Hits++;
                    });
            });
        }).Build(CancellationToken.None);

        return (
            container,
            new WeakReference(dependsCapture),
            new WeakReference(fromCapture),
            new WeakReference(fromAsyncCapture),
            new WeakReference(injectCapture),
            new WeakReference(initCapture),
            new WeakReference(initAsyncCapture),
            subBindingsRef!,
            new WeakReference(subDependsCapture),
            new WeakReference(subFromAsyncCapture),
            new WeakReference(subInjectCapture),
            new WeakReference(subInitAsyncCapture));
    }

    [Test]
    public async Task TestBuildReleasesBuildTimeReferences()
    {
        var (
            container,
            dependsRef,
            fromRef,
            fromAsyncRef,
            injectRef,
            initRef,
            initAsyncRef,
            subBindingsRef,
            subDependsRef,
            subFromAsyncRef,
            subInjectRef,
            subInitAsyncRef) = await BuildContainerWithCapturedReferencesAsync();

        // Yield so any synchronous continuation chain from Task.Yield() inside Build() unwinds
        // its completed AsyncStateMachineBox frames off the thread pool stack before collecting.
        await Task.Yield();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.Multiple(() =>
        {
            Assert.That(dependsRef.IsAlive, Is.False, "dependsRef");
            Assert.That(fromRef.IsAlive, Is.False, "fromRef");
            Assert.That(fromAsyncRef.IsAlive, Is.False, "fromAsyncRef");
            Assert.That(injectRef.IsAlive, Is.False, "injectRef");
            Assert.That(initRef.IsAlive, Is.False, "initRef");
            Assert.That(initAsyncRef.IsAlive, Is.False, "initAsyncRef");
            Assert.That(subBindingsRef.IsAlive, Is.False, "subBindingsRef");
            Assert.That(subDependsRef.IsAlive, Is.False, "subDependsRef");
            Assert.That(subFromAsyncRef.IsAlive, Is.False, "subFromAsyncRef");
            Assert.That(subInjectRef.IsAlive, Is.False, "subInjectRef");
            Assert.That(subInitAsyncRef.IsAlive, Is.False, "subInitAsyncRef");
        });

        Assert.That(container.Resolve<string>(), Is.EqualTo("from-instance"));
        Assert.That(container.ResolveAll<object>().Count, Is.EqualTo(2));
        Assert.That(container.Resolve<AsyncCreated>(), Is.Not.Null);
        Assert.That(container.Resolve<SubRoot>(), Is.Not.Null);
        Assert.That(((DiContainer)container).GetFailureDebugReport(), Is.Empty);

        GC.KeepAlive(container);
        await container.DisposeAsync();
    }
}