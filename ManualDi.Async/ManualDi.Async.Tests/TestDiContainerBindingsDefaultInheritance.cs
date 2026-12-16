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
}