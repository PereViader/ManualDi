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
        public void Inject(int instance)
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
            b.Bind<int>().FromInstance(42);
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
    public abstract class GenericBase<T> where T : ISomething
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
        public void Inject(int instance)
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
            b.Bind<int>().FromInstance(42);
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
    public class VirtualBase
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value)
        {
            Calls.Add($"Base.Inject:{value}");
        }

        public virtual void Initialize()
        {
            Calls.Add("Base.Initialize");
        }
    }

    [ManualDi]
    public class OverrideDerived : VirtualBase
    {
        public override void Inject(string value)
        {
            base.Inject(value);
            Calls.Add($"Derived.Inject:{value}");
        }

        public override void Initialize()
        {
            base.Initialize();
            Calls.Add("Derived.Initialize");
        }
    }

    [ManualDi]
    public sealed class SealedOverrideDerived : OverrideDerived
    {
        public override void Inject(string value)
        {
            base.Inject(value);
            Calls.Add($"Sealed.Inject:{value}");
        }

        public override void Initialize()
        {
            base.Initialize();
            Calls.Add("Sealed.Initialize");
        }
    }

    [Test]
    public void TestVirtualOverride_InjectAndInitialize_InvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("hello");
            b.Bind<OverrideDerived>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<OverrideDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Base.Inject:hello",
            "Derived.Inject:hello",
            "Base.Initialize",
            "Derived.Initialize"
        }));
    }

    [Test]
    public void TestVirtualOverride_MultiLevelAndSealed_InvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("multi");
            b.Bind<SealedOverrideDerived>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<SealedOverrideDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Base.Inject:multi",
            "Derived.Inject:multi",
            "Sealed.Inject:multi",
            "Base.Initialize",
            "Derived.Initialize",
            "Sealed.Initialize"
        }));
    }

    [ManualDi]
    public abstract class AbstractVirtualBase
    {
        public readonly List<string> Calls = new();

        public abstract void Inject(string value);
        public abstract void Initialize();
    }

    [ManualDi]
    public class ConcreteFromAbstractVirtual : AbstractVirtualBase
    {
        public override void Inject(string value)
        {
            Calls.Add($"Concrete.Inject:{value}");
        }

        public override void Initialize()
        {
            Calls.Add("Concrete.Initialize");
        }
    }

    [Test]
    public void TestAbstractOverride_InjectAndInitialize_InvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("abs");
            b.Bind<ConcreteFromAbstractVirtual>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<ConcreteFromAbstractVirtual>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Concrete.Inject:abs",
            "Concrete.Initialize"
        }));
    }

    [ManualDi]
    public class SkipMiddleBase
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value) => Calls.Add($"Base.Inject:{value}");
        public virtual void Initialize() => Calls.Add("Base.Initialize");
    }

    [ManualDi]
    public class SkipMiddle : SkipMiddleBase
    {
    }

    [ManualDi]
    public class SkipMiddleDerived : SkipMiddle
    {
        public override void Inject(string value) => Calls.Add($"Derived.Inject:{value}");
        public override void Initialize() => Calls.Add("Derived.Initialize");
    }

    [Test]
    public void TestVirtualOverride_MiddleDoesNotOverride_InvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("skip");
            b.Bind<SkipMiddleDerived>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<SkipMiddleDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Derived.Inject:skip",
            "Derived.Initialize"
        }));
    }

    public class NonDiVirtualBase
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value) => Calls.Add($"NonDiBase.Inject:{value}");
        public virtual void Initialize() => Calls.Add("NonDiBase.Initialize");
    }

    [ManualDi]
    public class DiMiddleOverNonDiBase : NonDiVirtualBase
    {
        public override void Inject(string value) => Calls.Add($"DiMiddle.Inject:{value}");
        public override void Initialize() => Calls.Add("DiMiddle.Initialize");
    }

    [ManualDi]
    public class DiDerivedOverDiMiddle : DiMiddleOverNonDiBase
    {
        public override void Inject(string value) => Calls.Add($"DiDerived.Inject:{value}");
        public override void Initialize() => Calls.Add("DiDerived.Initialize");
    }

    [Test]
    public void TestVirtualOverride_NonDiRootBase_InvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("root");
            b.Bind<DiDerivedOverDiMiddle>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<DiDerivedOverDiMiddle>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "DiDerived.Inject:root",
            "DiDerived.Initialize"
        }));
    }

    [ManualDi]
    public class DiRootWithUnmarkedMiddle
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value) => Calls.Add($"Root.Inject:{value}");
        public virtual void Initialize() => Calls.Add("Root.Initialize");
    }

    public class UnmarkedMiddle : DiRootWithUnmarkedMiddle
    {
        public override void Inject(string value) => Calls.Add($"Unmarked.Inject:{value}");
        public override void Initialize() => Calls.Add("Unmarked.Initialize");
    }

    [ManualDi]
    public class DiLeafOverUnmarkedMiddle : UnmarkedMiddle
    {
        public override void Inject(string value) => Calls.Add($"Leaf.Inject:{value}");
        public override void Initialize() => Calls.Add("Leaf.Initialize");
    }

    [Test]
    public void TestVirtualOverride_UnmarkedIntermediateBreaksChain_StillInvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("leaf");
            b.Bind<DiLeafOverUnmarkedMiddle>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<DiLeafOverUnmarkedMiddle>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Leaf.Inject:leaf",
            "Leaf.Initialize"
        }));
    }

    [ManualDi]
    public class NewVirtualRoot
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value) => Calls.Add($"Root.Inject:{value}");
        public virtual void Initialize() => Calls.Add("Root.Initialize");
    }

    [ManualDi]
    public class NewVirtualMiddle : NewVirtualRoot
    {
        public new virtual void Inject(string value) => Calls.Add($"Middle.Inject:{value}");
        public new virtual void Initialize() => Calls.Add("Middle.Initialize");
    }

    [ManualDi]
    public class NewVirtualDerived : NewVirtualMiddle
    {
        public override void Inject(string value) => Calls.Add($"Derived.Inject:{value}");
        public override void Initialize() => Calls.Add("Derived.Initialize");
    }

    [Test]
    public void TestNewVirtualPlusOverride_BothSlotsInvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("nv");
            b.Bind<NewVirtualDerived>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<NewVirtualDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Root.Inject:nv",
            "Derived.Inject:nv",
            "Root.Initialize",
            "Derived.Initialize"
        }));
    }

    [ManualDi]
    public class GenericVirtualBase<T>
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(T dep) => Calls.Add($"GenericBase.Inject:{dep}");
        public virtual void Initialize() => Calls.Add("GenericBase.Initialize");
    }

    [ManualDi]
    public class GenericVirtualMiddle<T> : GenericVirtualBase<T>
    {
        public override void Inject(T dep) => Calls.Add($"GenericMiddle.Inject:{dep}");
        public override void Initialize() => Calls.Add("GenericMiddle.Initialize");
    }

    [ManualDi]
    public class GenericOverrideConcrete : GenericVirtualMiddle<string>
    {
        public override void Inject(string dep) => Calls.Add($"GenericConcrete.Inject:{dep}");
        public override void Initialize() => Calls.Add("GenericConcrete.Initialize");
    }

    [Test]
    public void TestGenericVirtualOverride_InvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("gen");
            b.Bind<GenericOverrideConcrete>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<GenericOverrideConcrete>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "GenericConcrete.Inject:gen",
            "GenericConcrete.Initialize"
        }));
    }

    [ManualDi]
    public class OverloadVirtualBase
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value) => Calls.Add($"Base.Inject(string):{value}");
    }

    [ManualDi]
    public class OverloadOverrideDerived : OverloadVirtualBase
    {
        public override void Inject(string value) => Calls.Add($"Derived.Inject(string):{value}");
        public void Inject(int number) => Calls.Add($"Derived.Inject(int):{number}");
    }

    [Test]
    public void TestOverridePlusAdditionalInjectOverload_BothInvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("s");
            b.Bind<int>().FromInstance(7);
            b.Bind<OverloadOverrideDerived>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<OverloadOverrideDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Derived.Inject(string):s",
            "Derived.Inject(int):7"
        }));
    }

    [ManualDi]
    public class NonSelectedVirtualBase
    {
        public readonly List<string> Calls = new();

        public void Inject(int number) => Calls.Add($"Base.Inject(int):{number}");
        public virtual void Inject(string value) => Calls.Add($"Base.Inject(string):{value}");
    }

    [ManualDi]
    public class NonSelectedOverrideDerived : NonSelectedVirtualBase
    {
        public override void Inject(string value) => Calls.Add($"Derived.Inject(string):{value}");
    }

    [Test]
    public void TestOverrideOfNonSelectedBaseOverload_BothInvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<int>().FromInstance(9);
            b.Bind<string>().FromInstance("val");
            b.Bind<NonSelectedOverrideDerived>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<NonSelectedOverrideDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Base.Inject(int):9",
            "Derived.Inject(string):val"
        }));
    }

    [ManualDi]
    public class ParameterlessInternalVirtualBase
    {
        public int InjectCount { get; private set; }
        public int InitCount { get; private set; }

        internal virtual void Inject() => InjectCount++;
        internal virtual void Initialize() => InitCount++;
    }

    [ManualDi]
    public class ParameterlessInternalOverrideDerived : ParameterlessInternalVirtualBase
    {
        internal override void Inject() => base.Inject();
        internal override void Initialize() => base.Initialize();
    }

    [Test]
    public void TestParameterlessInternalVirtualOverride_InvokedOnce()
    {
        using var diContainer = new DiContainerBindings().Install(b =>
        {
            b.Bind<ParameterlessInternalOverrideDerived>().Default().FromConstructor();
        }).Build();

        var instance = diContainer.Resolve<ParameterlessInternalOverrideDerived>();
        Assert.That(instance.InjectCount, Is.EqualTo(1));
        Assert.That(instance.InitCount, Is.EqualTo(1));
    }
}