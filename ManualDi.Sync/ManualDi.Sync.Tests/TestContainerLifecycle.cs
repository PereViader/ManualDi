using System;
using System.Runtime.CompilerServices;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestContainerLifecycle
{
    public interface INonLazy
    {
        void Inject(IInjectChild injectChild);
        void Initialize(IInitChild initChild);
        void Dispose();
    }

    public interface IInjectChild
    {
        void Inject();
        void Initialize();
        void Dispose();
    }

    public interface IInitChild
    {
        void Inject();
        void Initialize();
        void Dispose();
    }

    public interface IStartup
    {
        void Run();
        void Dispose();
    }
    
    public interface IResolveAfter
    {
        void Run();
        void Dispose();
    }

    [Test]
    public void TestLifecycle()
    {
        var injectChild = Substitute.For<IInjectChild>();
        var initChild = Substitute.For<IInitChild>();
        var startup = Substitute.For<IStartup>();
        var resolveAfter = Substitute.For<IResolveAfter>();

        var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IInjectChild>()
                .FromInstance(injectChild)
                .Inject((o, c) => ((IInjectChild)o).Inject())
                .Initialize((o, c) => ((IInjectChild)o).Initialize())
                .Dispose((o, c) => ((IInjectChild)o).Dispose());

            b.Bind<IInitChild>()
                .FromInstance(initChild)
                .Inject((o, c) => ((IInitChild)o).Inject())
                .Initialize((o, c) => ((IInitChild)o).Initialize())
                .Dispose((o, c) => ((IInitChild)o).Dispose());

            b.Bind<IStartup>()
                .FromInstance(startup)
                .Dispose((o, c) => ((IStartup)o).Dispose());

            b.Bind<IResolveAfter>()
                .FromInstance(resolveAfter)
                .Dispose((o, c) => ((IResolveAfter)o).Dispose());
            
            b.QueueStartup<IStartup>(e => e.Run());
        }).Build();

        container.Resolve<IResolveAfter>().Run();
        
        container.Dispose();
        
        Received.InOrder(() =>
        {
            injectChild.Inject();
            injectChild.Initialize();
            initChild.Inject();
            initChild.Initialize();
            
            startup.Run();
            
            resolveAfter.Run();
            
            resolveAfter.Dispose();
            startup.Dispose();
            initChild.Dispose();
            injectChild.Dispose();
        });
    }

    private sealed class CaptureTarget
    {
        public int Hits;
    }

    private sealed class SubRoot
    {
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (
        IDiContainer Container,
        WeakReference FromRef,
        WeakReference InjectRef,
        WeakReference InitRef,
        WeakReference SubBindingsRef,
        WeakReference SubFromRef,
        WeakReference SubInjectRef,
        WeakReference SubInitRef) BuildContainerWithCapturedReferences()
    {
        var fromCapture = new CaptureTarget();
        var injectCapture = new CaptureTarget();
        var initCapture = new CaptureTarget();
        var subFromCapture = new CaptureTarget();
        var subInjectCapture = new CaptureTarget();
        var subInitCapture = new CaptureTarget();
        WeakReference? subBindingsRef = null;

        var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("from-instance");
            b.Bind<object>()
                .FromMethod(_ =>
                {
                    fromCapture.Hits++;
                    return new object();
                })
                .Inject((_, _) => injectCapture.Hits++)
                .Initialize((_, _) => initCapture.Hits++);

            b.Bind<object>()
                .FromInstance("multi-second");

            b.BindSubContainer<SubRoot>(sub =>
            {
                subBindingsRef = new WeakReference(sub);
                sub.Bind<SubRoot>()
                    .FromMethod(_ =>
                    {
                        subFromCapture.Hits++;
                        return new SubRoot();
                    })
                    .Inject((_, _) => subInjectCapture.Hits++)
                    .Initialize((_, _) => subInitCapture.Hits++);
            });
        }).Build();

        return (
            container,
            new WeakReference(fromCapture),
            new WeakReference(injectCapture),
            new WeakReference(initCapture),
            subBindingsRef!,
            new WeakReference(subFromCapture),
            new WeakReference(subInjectCapture),
            new WeakReference(subInitCapture));
    }

    [Test]
    public void TestBuildReleasesBuildTimeReferences()
    {
        var (container, fromRef, injectRef, initRef, subBindingsRef, subFromRef, subInjectRef, subInitRef) =
            BuildContainerWithCapturedReferences();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.That(fromRef.IsAlive, Is.False);
        Assert.That(injectRef.IsAlive, Is.False);
        Assert.That(initRef.IsAlive, Is.False);
        Assert.That(subBindingsRef.IsAlive, Is.False);
        Assert.That(subFromRef.IsAlive, Is.False);
        Assert.That(subInjectRef.IsAlive, Is.False);
        Assert.That(subInitRef.IsAlive, Is.False);

        Assert.That(container.Resolve<string>(), Is.EqualTo("from-instance"));
        Assert.That(container.ResolveAll<object>().Count, Is.EqualTo(2));
        Assert.That(container.Resolve<SubRoot>(), Is.Not.Null);

        GC.KeepAlive(container);
        container.Dispose();
    }
}