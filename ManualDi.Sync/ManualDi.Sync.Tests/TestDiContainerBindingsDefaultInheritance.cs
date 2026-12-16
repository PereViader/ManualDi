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
}