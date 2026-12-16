using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using NUnit.Framework.Internal;

namespace ManualDi.Async.Tests;

public class TestDiContainerBindingsDefaultInheritance
{
    [ManualDi]
    public abstract class Base
    {
        public readonly List<string> Order = new();

        public void Inject(object instance)
        {
            Order.Add("Base.Inject");
        }

        public void Initialize()
        {
            Order.Add("Base.Initialize");
        }
    }

    [ManualDi]
    public class Child : Base
    {
        public void Inject(string instance)
        {
            Order.Add("Child.Inject");
        }

        public new void Initialize()
        {
            Order.Add("Child.Initialize");
        }
    }

    [Test]
    public async Task TestDefaultInheritance()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(new object());
            b.Bind<string>().FromInstance("42");
            b.Bind<Child>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<Child>();
        Assert.That(instance.Order, Is.EquivalentTo(new[]
        {
            "Base.Inject",
            "Child.Inject",
            "Base.Initialize",
            "Child.Initialize"
        }));
    }

    public interface ISomething {}
    public class Other : ISomething {}

    [ManualDi]
    public class GenericBase<T> where T : class, ISomething
    {
        public readonly List<string> Order = new();

        public void Inject(T instance)
        {
            Order.Add("GenericBase.Inject");
        }

        public void Initialize()
        {
            Order.Add("GenericBase.Initialize");
        }
    }

    [ManualDi]
    public class GenericChild : GenericBase<Other>
    {
        public void Inject(string instance)
        {
            Order.Add("GenericChild.Inject");
        }

        public new void Initialize()
        {
            Order.Add("GenericChild.Initialize");
        }
    }

    [Test]
    public async Task TestGenericBaseInheritance()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Other>().FromInstance(new Other());
            b.Bind<string>().FromInstance("42");
            b.Bind<GenericChild>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<GenericChild>();
        Assert.That(instance.Order, Is.EquivalentTo(new[]
        {
            "GenericBase.Inject",
            "GenericChild.Inject",
            "GenericBase.Initialize",
            "GenericChild.Initialize"
        }));
    }

    [ManualDi]
    public abstract class NonDisposableBase
    {
    }

    [ManualDi]
    public class DisposableChild : NonDisposableBase, IDisposable
    {
        public int DisposeCount { get; private set; }
        public void Dispose() => DisposeCount++;
    }

    [ManualDi]
    public sealed class SealedDisposableChild : NonDisposableBase, IDisposable
    {
        public int DisposeCount { get; private set; }
        public void Dispose() => DisposeCount++;
    }

    [ManualDi]
    public class AsyncDisposableChild : NonDisposableBase, IAsyncDisposable
    {
        public int DisposeAsyncCount { get; private set; }
        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return ValueTask.CompletedTask;
        }
    }

    [ManualDi]
    public sealed class SealedAsyncDisposableChild : NonDisposableBase, IAsyncDisposable
    {
        public int DisposeAsyncCount { get; private set; }
        public ValueTask DisposeAsync()
        {
            DisposeAsyncCount++;
            return ValueTask.CompletedTask;
        }
    }

    [ManualDi]
    public class NonDisposableMiddleBase : NonDisposableBase
    {
    }

    [ManualDi]
    public class MultiLevelDisposableChild : NonDisposableMiddleBase, IDisposable
    {
        public int DisposeCount { get; private set; }
        public void Dispose() => DisposeCount++;
    }

    [Test]
    public async Task TestNonDisposableBase_DisposableChild_IsDisposed()
    {
        DisposableChild instance;
        await using (var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<DisposableChild>().Default().FromConstructor();
        }).Build(CancellationToken.None))
        {
            instance = diContainer.Resolve<DisposableChild>();
            Assert.That(instance.DisposeCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public async Task TestNonDisposableBase_SealedDisposableChild_IsDisposed()
    {
        SealedDisposableChild instance;
        await using (var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<SealedDisposableChild>().Default().FromConstructor();
        }).Build(CancellationToken.None))
        {
            instance = diContainer.Resolve<SealedDisposableChild>();
            Assert.That(instance.DisposeCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public async Task TestNonDisposableBase_AsyncDisposableChild_IsDisposed()
    {
        AsyncDisposableChild instance;
        await using (var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<AsyncDisposableChild>().Default().FromConstructor();
        }).Build(CancellationToken.None))
        {
            instance = diContainer.Resolve<AsyncDisposableChild>();
            Assert.That(instance.DisposeAsyncCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeAsyncCount, Is.EqualTo(1));
    }

    [Test]
    public async Task TestNonDisposableBase_SealedAsyncDisposableChild_IsDisposed()
    {
        SealedAsyncDisposableChild instance;
        await using (var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<SealedAsyncDisposableChild>().Default().FromConstructor();
        }).Build(CancellationToken.None))
        {
            instance = diContainer.Resolve<SealedAsyncDisposableChild>();
            Assert.That(instance.DisposeAsyncCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeAsyncCount, Is.EqualTo(1));
    }

    [Test]
    public async Task TestMultiLevelNonDisposableBase_DisposableChild_IsDisposed()
    {
        MultiLevelDisposableChild instance;
        await using (var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<MultiLevelDisposableChild>().Default().FromConstructor();
        }).Build(CancellationToken.None))
        {
            instance = diContainer.Resolve<MultiLevelDisposableChild>();
            Assert.That(instance.DisposeCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public async Task TestNonDisposableBase_PolymorphicBinding_IsDisposed()
    {
        var syncInstance = new DisposableChild();
        await using (var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableBase>().Default().FromInstance(syncInstance);
        }).Build(CancellationToken.None))
        {
            Assert.That(diContainer.Resolve<NonDisposableBase>(), Is.SameAs(syncInstance));
            Assert.That(syncInstance.DisposeCount, Is.EqualTo(0));
        }
        Assert.That(syncInstance.DisposeCount, Is.EqualTo(1));

        var asyncInstance = new AsyncDisposableChild();
        await using (var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableBase>().Default().FromInstance(asyncInstance);
        }).Build(CancellationToken.None))
        {
            Assert.That(diContainer.Resolve<NonDisposableBase>(), Is.SameAs(asyncInstance));
            Assert.That(asyncInstance.DisposeAsyncCount, Is.EqualTo(0));
        }
        Assert.That(asyncInstance.DisposeAsyncCount, Is.EqualTo(1));
    }

    [Test]
    public async Task TestNonDisposableBase_DisposableChild_ExplicitSkipDisposable_IsNotDisposed()
    {
        DisposableChild instance1;
        DisposableChild instance2;

        await using (var diContainer1 = await new DiContainerBindings().Install(b =>
        {
            b.Bind<DisposableChild>().Default().FromConstructor().SkipDisposable();
        }).Build(CancellationToken.None))
        {
            instance1 = diContainer1.Resolve<DisposableChild>();
        }

        await using (var diContainer2 = await new DiContainerBindings().Install(b =>
        {
            b.Bind<DisposableChild>().SkipDisposable().Default().FromConstructor();
        }).Build(CancellationToken.None))
        {
            instance2 = diContainer2.Resolve<DisposableChild>();
        }

        Assert.That(instance1.DisposeCount, Is.EqualTo(0));
        Assert.That(instance2.DisposeCount, Is.EqualTo(0));
    }

    [Test]
    public async Task TestNonDisposableBase_DisposableChild_FromConstructorOnly_IsDisposed()
    {
        DisposableChild instance;
        await using (var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<DisposableChild>().FromConstructor();
        }).Build(CancellationToken.None))
        {
            instance = diContainer.Resolve<DisposableChild>();
            Assert.That(instance.DisposeCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeCount, Is.EqualTo(1));
    }

    [ManualDi]
    public abstract class GrandparentBase
    {
        public readonly List<string> Order = new();

        public void Inject(object instance)
        {
            Order.Add("GrandparentBase.Inject");
        }

        public void Initialize()
        {
            Order.Add("GrandparentBase.Initialize");
        }

        public Task InitializeAsync(CancellationToken ct)
        {
            Order.Add("GrandparentBase.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    public class UnmarkedMiddle : GrandparentBase
    {
        public void Inject(string ignored)
        {
            Order.Add("UnmarkedMiddle.Inject");
        }

        public new void Initialize()
        {
            Order.Add("UnmarkedMiddle.Initialize");
        }

        public new Task InitializeAsync(CancellationToken ct)
        {
            Order.Add("UnmarkedMiddle.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    public sealed class DepC { }
    public sealed class DepD { }
    public sealed class DepE { }

    [ManualDi]
    public class GrandparentChild : UnmarkedMiddle
    {
        public void Inject(DepC instance)
        {
            Order.Add("GrandparentChild.Inject");
        }

        public new void Initialize()
        {
            Order.Add("GrandparentChild.Initialize");
        }

        public new Task InitializeAsync(CancellationToken ct)
        {
            Order.Add("GrandparentChild.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class EmptyGrandparentChild : UnmarkedMiddle
    {
    }

    [ManualDi]
    public sealed class SealedGrandparentChild : UnmarkedMiddle
    {
        public void Inject(DepC instance)
        {
            Order.Add("SealedGrandparentChild.Inject");
        }

        public new void Initialize()
        {
            Order.Add("SealedGrandparentChild.Initialize");
        }

        public new Task InitializeAsync(CancellationToken ct)
        {
            Order.Add("SealedGrandparentChild.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task TestGrandparentInheritance_SkipsUnmarkedMiddleClass()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(new object());
            b.Bind<string>().FromInstance("unused");
            b.Bind<DepC>().FromInstance(new DepC());
            b.Bind<GrandparentChild>().Default().FromConstructor();
            b.Bind<EmptyGrandparentChild>().Default().FromConstructor();
            b.Bind<SealedGrandparentChild>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var child = diContainer.Resolve<GrandparentChild>();
        Assert.That(child.Order, Is.EqualTo(new[]
        {
            "GrandparentBase.Inject",
            "GrandparentChild.Inject",
            "GrandparentBase.Initialize",
            "GrandparentBase.InitializeAsync",
            "GrandparentChild.Initialize",
            "GrandparentChild.InitializeAsync"
        }));

        var emptyChild = diContainer.Resolve<EmptyGrandparentChild>();
        Assert.That(emptyChild.Order, Is.EqualTo(new[]
        {
            "GrandparentBase.Inject",
            "GrandparentBase.Initialize",
            "GrandparentBase.InitializeAsync"
        }));

        var sealedChild = diContainer.Resolve<SealedGrandparentChild>();
        Assert.That(sealedChild.Order, Is.EqualTo(new[]
        {
            "GrandparentBase.Inject",
            "SealedGrandparentChild.Inject",
            "GrandparentBase.Initialize",
            "GrandparentBase.InitializeAsync",
            "SealedGrandparentChild.Initialize",
            "SealedGrandparentChild.InitializeAsync"
        }));
    }

    [ManualDi]
    public class InterleavedA
    {
        public readonly List<string> Order = new();
        public void Inject(object _) => Order.Add("A.Inject");
        public void Initialize() => Order.Add("A.Initialize");
        public Task InitializeAsync(CancellationToken ct) { Order.Add("A.InitializeAsync"); return Task.CompletedTask; }
    }

    public class InterleavedB : InterleavedA
    {
        public void Inject(string _) => Order.Add("B.Inject");
        public new void Initialize() => Order.Add("B.Initialize");
        public new Task InitializeAsync(CancellationToken ct) { Order.Add("B.InitializeAsync"); return Task.CompletedTask; }
    }

    [ManualDi]
    public class InterleavedC : InterleavedB
    {
        public void Inject(DepC _) => Order.Add("C.Inject");
        public new void Initialize() => Order.Add("C.Initialize");
        public new Task InitializeAsync(CancellationToken ct) { Order.Add("C.InitializeAsync"); return Task.CompletedTask; }
    }

    public class InterleavedD : InterleavedC
    {
        public void Inject(DepD _) => Order.Add("D.Inject");
        public new void Initialize() => Order.Add("D.Initialize");
        public new Task InitializeAsync(CancellationToken ct) { Order.Add("D.InitializeAsync"); return Task.CompletedTask; }
    }

    [ManualDi]
    public class InterleavedE : InterleavedD
    {
        public void Inject(DepE _) => Order.Add("E.Inject");
        public new void Initialize() => Order.Add("E.Initialize");
        public new Task InitializeAsync(CancellationToken ct) { Order.Add("E.InitializeAsync"); return Task.CompletedTask; }
    }

    [Test]
    public async Task TestFiveLevelInterleavedInheritance()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(new object());
            b.Bind<string>().FromInstance("unused");
            b.Bind<DepC>().FromInstance(new DepC());
            b.Bind<DepD>().FromInstance(new DepD());
            b.Bind<DepE>().FromInstance(new DepE());
            b.Bind<InterleavedA>().Default().FromConstructor();
            b.Bind<InterleavedC>().Default().FromConstructor();
            b.Bind<InterleavedE>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        Assert.That(diContainer.Resolve<InterleavedA>().Order, Is.EqualTo(new[]
        {
            "A.Inject",
            "A.Initialize",
            "A.InitializeAsync"
        }));

        Assert.That(diContainer.Resolve<InterleavedC>().Order, Is.EqualTo(new[]
        {
            "A.Inject",
            "C.Inject",
            "A.Initialize",
            "A.InitializeAsync",
            "C.Initialize",
            "C.InitializeAsync"
        }));

        Assert.That(diContainer.Resolve<InterleavedE>().Order, Is.EqualTo(new[]
        {
            "A.Inject",
            "C.Inject",
            "E.Inject",
            "A.Initialize",
            "A.InitializeAsync",
            "C.Initialize",
            "C.InitializeAsync",
            "E.Initialize",
            "E.InitializeAsync"
        }));
    }

    public class GenericUnmarkedMiddle<T> : GenericBase<T> where T : class, ISomething
    {
    }

    [ManualDi]
    public class GenericGrandChild : GenericUnmarkedMiddle<Other>
    {
        public void Inject(string instance)
        {
            Order.Add("GenericGrandChild.Inject");
        }

        public new void Initialize()
        {
            Order.Add("GenericGrandChild.Initialize");
        }
    }

    [Test]
    public async Task TestGenericGrandparentInheritance()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Other>().FromInstance(new Other());
            b.Bind<string>().FromInstance("42");
            b.Bind<GenericGrandChild>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<GenericGrandChild>();
        Assert.That(instance.Order, Is.EqualTo(new[]
        {
            "GenericBase.Inject",
            "GenericGrandChild.Inject",
            "GenericBase.Initialize",
            "GenericGrandChild.Initialize"
        }));
    }

    [ManualDi]
    public class CyclicGrandparentDep
    {
        public CyclicGrandparentChild Child { get; }
        public CyclicGrandparentDep(CyclicGrandparentChild child) => Child = child;
    }

    [ManualDi]
    public abstract class CyclicGrandparentBase
    {
        public CyclicGrandparentDep? InjectedDep { get; private set; }
        public void Inject([CyclicDependency] CyclicGrandparentDep dep) => InjectedDep = dep;
    }

    public class CyclicUnmarkedMiddle : CyclicGrandparentBase
    {
    }

    [ManualDi]
    public class CyclicGrandparentChild : CyclicUnmarkedMiddle
    {
    }

    [Test]
    public async Task TestGrandparentInheritance_CyclicDependencyInGrandparent()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<CyclicGrandparentDep>().Default().FromConstructor();
            b.Bind<CyclicGrandparentChild>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var child = diContainer.Resolve<CyclicGrandparentChild>();
        var dep = diContainer.Resolve<CyclicGrandparentDep>();
        Assert.That(child.InjectedDep, Is.SameAs(dep));
        Assert.That(dep.Child, Is.SameAs(child));
    }
}