using System;
using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Internal;

namespace ManualDi.Sync.Tests;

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
    public void TestDefaultInheritance()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(new object());
            b.Bind<string>().FromInstance("42");
            b.Bind<Child>().Default().FromConstructor();
        }).Build();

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
    public abstract class GenericBase<T> where T : class, ISomething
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
    public void TestGenericBaseInheritance()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<Other>().FromInstance(new Other());
            b.Bind<string>().FromInstance("42");
            b.Bind<GenericChild>().Default().FromConstructor();
        }).Build();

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
    public void TestNonDisposableBase_DisposableChild_IsDisposed()
    {
        DisposableChild instance;
        using (var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<DisposableChild>().Default().FromConstructor();
        }).Build())
        {
            instance = diContainer.Resolve<DisposableChild>();
            Assert.That(instance.DisposeCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public void TestNonDisposableBase_SealedDisposableChild_IsDisposed()
    {
        SealedDisposableChild instance;
        using (var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<SealedDisposableChild>().Default().FromConstructor();
        }).Build())
        {
            instance = diContainer.Resolve<SealedDisposableChild>();
            Assert.That(instance.DisposeCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public void TestMultiLevelNonDisposableBase_DisposableChild_IsDisposed()
    {
        MultiLevelDisposableChild instance;
        using (var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<MultiLevelDisposableChild>().Default().FromConstructor();
        }).Build())
        {
            instance = diContainer.Resolve<MultiLevelDisposableChild>();
            Assert.That(instance.DisposeCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public void TestNonDisposableBase_PolymorphicBinding_IsDisposed()
    {
        var instance = new DisposableChild();
        using (var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<NonDisposableBase>().Default().FromInstance(instance);
        }).Build())
        {
            var resolved = diContainer.Resolve<NonDisposableBase>();
            Assert.That(resolved, Is.SameAs(instance));
            Assert.That(instance.DisposeCount, Is.EqualTo(0));
        }

        Assert.That(instance.DisposeCount, Is.EqualTo(1));
    }

    [Test]
    public void TestNonDisposableBase_DisposableChild_ExplicitSkipDisposable_IsNotDisposed()
    {
        DisposableChild instance1;
        DisposableChild instance2;

        using (var diContainer1 = new DiContainerBindings().Install(b =>
        {
            b.Bind<DisposableChild>().Default().FromConstructor().SkipDisposable();
        }).Build())
        {
            instance1 = diContainer1.Resolve<DisposableChild>();
        }

        using (var diContainer2 = new DiContainerBindings().Install(b =>
        {
            b.Bind<DisposableChild>().SkipDisposable().Default().FromConstructor();
        }).Build())
        {
            instance2 = diContainer2.Resolve<DisposableChild>();
        }

        Assert.That(instance1.DisposeCount, Is.EqualTo(0));
        Assert.That(instance2.DisposeCount, Is.EqualTo(0));
    }

    [Test]
    public void TestNonDisposableBase_DisposableChild_FromConstructorOnly_IsDisposed()
    {
        DisposableChild instance;
        using (var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<DisposableChild>().FromConstructor();
        }).Build())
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
    }

    [Test]
    public void TestGrandparentInheritance_SkipsUnmarkedMiddleClass()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(new object());
            b.Bind<string>().FromInstance("unused");
            b.Bind<DepC>().FromInstance(new DepC());
            b.Bind<GrandparentChild>().Default().FromConstructor();
            b.Bind<EmptyGrandparentChild>().Default().FromConstructor();
            b.Bind<SealedGrandparentChild>().Default().FromConstructor();
        }).Build();

        var child = diContainer.Resolve<GrandparentChild>();
        Assert.That(child.Order, Is.EqualTo(new[]
        {
            "GrandparentBase.Inject",
            "GrandparentChild.Inject",
            "GrandparentBase.Initialize",
            "GrandparentChild.Initialize"
        }));

        var emptyChild = diContainer.Resolve<EmptyGrandparentChild>();
        Assert.That(emptyChild.Order, Is.EqualTo(new[]
        {
            "GrandparentBase.Inject",
            "GrandparentBase.Initialize"
        }));

        var sealedChild = diContainer.Resolve<SealedGrandparentChild>();
        Assert.That(sealedChild.Order, Is.EqualTo(new[]
        {
            "GrandparentBase.Inject",
            "SealedGrandparentChild.Inject",
            "GrandparentBase.Initialize",
            "SealedGrandparentChild.Initialize"
        }));
    }

    [ManualDi]
    public class InterleavedA
    {
        public readonly List<string> Order = new();
        public void Inject(object _) => Order.Add("A.Inject");
        public void Initialize() => Order.Add("A.Initialize");
    }

    public class InterleavedB : InterleavedA
    {
        public void Inject(string _) => Order.Add("B.Inject");
        public new void Initialize() => Order.Add("B.Initialize");
    }

    [ManualDi]
    public class InterleavedC : InterleavedB
    {
        public void Inject(DepC _) => Order.Add("C.Inject");
        public new void Initialize() => Order.Add("C.Initialize");
    }

    public class InterleavedD : InterleavedC
    {
        public void Inject(DepD _) => Order.Add("D.Inject");
        public new void Initialize() => Order.Add("D.Initialize");
    }

    [ManualDi]
    public class InterleavedE : InterleavedD
    {
        public void Inject(DepE _) => Order.Add("E.Inject");
        public new void Initialize() => Order.Add("E.Initialize");
    }

    [Test]
    public void TestFiveLevelInterleavedInheritance()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(new object());
            b.Bind<string>().FromInstance("unused");
            b.Bind<DepC>().FromInstance(new DepC());
            b.Bind<DepD>().FromInstance(new DepD());
            b.Bind<DepE>().FromInstance(new DepE());
            b.Bind<InterleavedA>().Default().FromConstructor();
            b.Bind<InterleavedC>().Default().FromConstructor();
            b.Bind<InterleavedE>().Default().FromConstructor();
        }).Build();

        Assert.That(diContainer.Resolve<InterleavedA>().Order, Is.EqualTo(new[]
        {
            "A.Inject",
            "A.Initialize"
        }));

        Assert.That(diContainer.Resolve<InterleavedC>().Order, Is.EqualTo(new[]
        {
            "A.Inject",
            "C.Inject",
            "A.Initialize",
            "C.Initialize"
        }));

        Assert.That(diContainer.Resolve<InterleavedE>().Order, Is.EqualTo(new[]
        {
            "A.Inject",
            "C.Inject",
            "E.Inject",
            "A.Initialize",
            "C.Initialize",
            "E.Initialize"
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
    public void TestGenericGrandparentInheritance()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<Other>().FromInstance(new Other());
            b.Bind<string>().FromInstance("42");
            b.Bind<GenericGrandChild>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<GenericGrandChild>();
        Assert.That(instance.Order, Is.EqualTo(new[]
        {
            "GenericBase.Inject",
            "GenericGrandChild.Inject",
            "GenericBase.Initialize",
            "GenericGrandChild.Initialize"
        }));
    }
}