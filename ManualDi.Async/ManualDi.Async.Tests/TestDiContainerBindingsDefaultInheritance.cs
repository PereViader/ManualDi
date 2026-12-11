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
    public async Task TestDefaultInheritance()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<object>().FromInstance(new object());
            b.Bind<int>().FromInstance(42);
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
    public class GenericBase<T> where T : ISomething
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
    public async Task TestGenericBaseInheritance()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Other>().FromInstance(new Other());
            b.Bind<int>().FromInstance(42);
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

        public virtual Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Base.InitializeAsync");
            return Task.CompletedTask;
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

        public override async Task InitializeAsync(CancellationToken ct)
        {
            await base.InitializeAsync(ct);
            Calls.Add("Derived.InitializeAsync");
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

        public override async Task InitializeAsync(CancellationToken ct)
        {
            await base.InitializeAsync(ct);
            Calls.Add("Sealed.InitializeAsync");
        }
    }

    [Test]
    public async Task TestVirtualOverride_InjectInitializeAndInitializeAsync_InvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("hello");
            b.Bind<OverrideDerived>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<OverrideDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Base.Inject:hello",
            "Derived.Inject:hello",
            "Base.Initialize",
            "Derived.Initialize",
            "Base.InitializeAsync",
            "Derived.InitializeAsync"
        }));
    }

    [Test]
    public async Task TestVirtualOverride_MultiLevelAndSealed_InvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("multi");
            b.Bind<SealedOverrideDerived>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<SealedOverrideDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Base.Inject:multi",
            "Derived.Inject:multi",
            "Sealed.Inject:multi",
            "Base.Initialize",
            "Derived.Initialize",
            "Sealed.Initialize",
            "Base.InitializeAsync",
            "Derived.InitializeAsync",
            "Sealed.InitializeAsync"
        }));
    }

    [ManualDi]
    public abstract class AbstractVirtualBase
    {
        public readonly List<string> Calls = new();

        public abstract void Inject(string value);
        public abstract void Initialize();
        public abstract Task InitializeAsync(CancellationToken ct);
    }

    [ManualDi]
    public class ConcreteFromAbstractVirtual : AbstractVirtualBase
    {
        public override void Inject(string value) => Calls.Add($"Concrete.Inject:{value}");
        public override void Initialize() => Calls.Add("Concrete.Initialize");
        public override Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Concrete.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task TestAbstractOverride_InjectInitializeAndInitializeAsync_InvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("abs");
            b.Bind<ConcreteFromAbstractVirtual>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<ConcreteFromAbstractVirtual>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Concrete.Inject:abs",
            "Concrete.Initialize",
            "Concrete.InitializeAsync"
        }));
    }

    [ManualDi]
    public class SkipMiddleBase
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value) => Calls.Add($"Base.Inject:{value}");
        public virtual void Initialize() => Calls.Add("Base.Initialize");
        public virtual Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Base.InitializeAsync");
            return Task.CompletedTask;
        }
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
        public override Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Derived.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task TestVirtualOverride_MiddleDoesNotOverride_InvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("skip");
            b.Bind<SkipMiddleDerived>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<SkipMiddleDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Derived.Inject:skip",
            "Derived.Initialize",
            "Derived.InitializeAsync"
        }));
    }

    public class NonDiVirtualBase
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value) => Calls.Add($"NonDiBase.Inject:{value}");
        public virtual void Initialize() => Calls.Add("NonDiBase.Initialize");
        public virtual Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("NonDiBase.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class DiMiddleOverNonDiBase : NonDiVirtualBase
    {
        public override void Inject(string value) => Calls.Add($"DiMiddle.Inject:{value}");
        public override void Initialize() => Calls.Add("DiMiddle.Initialize");
        public override Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("DiMiddle.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class DiDerivedOverDiMiddle : DiMiddleOverNonDiBase
    {
        public override void Inject(string value) => Calls.Add($"DiDerived.Inject:{value}");
        public override void Initialize() => Calls.Add("DiDerived.Initialize");
        public override Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("DiDerived.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task TestVirtualOverride_NonDiRootBase_InvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("root");
            b.Bind<DiDerivedOverDiMiddle>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<DiDerivedOverDiMiddle>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "DiDerived.Inject:root",
            "DiDerived.Initialize",
            "DiDerived.InitializeAsync"
        }));
    }

    [ManualDi]
    public class DiRootWithUnmarkedMiddle
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value) => Calls.Add($"Root.Inject:{value}");
        public virtual void Initialize() => Calls.Add("Root.Initialize");
        public virtual Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Root.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    public class UnmarkedMiddle : DiRootWithUnmarkedMiddle
    {
        public override void Inject(string value) => Calls.Add($"Unmarked.Inject:{value}");
        public override void Initialize() => Calls.Add("Unmarked.Initialize");
        public override Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Unmarked.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class DiLeafOverUnmarkedMiddle : UnmarkedMiddle
    {
        public override void Inject(string value) => Calls.Add($"Leaf.Inject:{value}");
        public override void Initialize() => Calls.Add("Leaf.Initialize");
        public override Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Leaf.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task TestVirtualOverride_UnmarkedIntermediateBreaksChain_StillInvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("leaf");
            b.Bind<DiLeafOverUnmarkedMiddle>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<DiLeafOverUnmarkedMiddle>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Leaf.Inject:leaf",
            "Leaf.Initialize",
            "Leaf.InitializeAsync"
        }));
    }

    [ManualDi]
    public class NewVirtualRoot
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(string value) => Calls.Add($"Root.Inject:{value}");
        public virtual void Initialize() => Calls.Add("Root.Initialize");
        public virtual Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Root.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class NewVirtualMiddle : NewVirtualRoot
    {
        public new virtual void Inject(string value) => Calls.Add($"Middle.Inject:{value}");
        public new virtual void Initialize() => Calls.Add("Middle.Initialize");
        public new virtual Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Middle.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class NewVirtualDerived : NewVirtualMiddle
    {
        public override void Inject(string value) => Calls.Add($"Derived.Inject:{value}");
        public override void Initialize() => Calls.Add("Derived.Initialize");
        public override Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("Derived.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task TestNewVirtualPlusOverride_BothSlotsInvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("nv");
            b.Bind<NewVirtualDerived>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<NewVirtualDerived>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "Root.Inject:nv",
            "Derived.Inject:nv",
            "Root.Initialize",
            "Root.InitializeAsync",
            "Derived.Initialize",
            "Derived.InitializeAsync"
        }));
    }

    [ManualDi]
    public class GenericVirtualBase<T>
    {
        public readonly List<string> Calls = new();

        public virtual void Inject(T dep) => Calls.Add($"GenericBase.Inject:{dep}");
        public virtual void Initialize() => Calls.Add("GenericBase.Initialize");
        public virtual Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("GenericBase.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class GenericVirtualMiddle<T> : GenericVirtualBase<T>
    {
        public override void Inject(T dep) => Calls.Add($"GenericMiddle.Inject:{dep}");
        public override void Initialize() => Calls.Add("GenericMiddle.Initialize");
        public override Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("GenericMiddle.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class GenericOverrideConcrete : GenericVirtualMiddle<string>
    {
        public override void Inject(string dep) => Calls.Add($"GenericConcrete.Inject:{dep}");
        public override void Initialize() => Calls.Add("GenericConcrete.Initialize");
        public override Task InitializeAsync(CancellationToken ct)
        {
            Calls.Add("GenericConcrete.InitializeAsync");
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task TestGenericVirtualOverride_InvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("gen");
            b.Bind<GenericOverrideConcrete>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<GenericOverrideConcrete>();
        Assert.That(instance.Calls, Is.EqualTo(new[]
        {
            "GenericConcrete.Inject:gen",
            "GenericConcrete.Initialize",
            "GenericConcrete.InitializeAsync"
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
    public async Task TestOverridePlusAdditionalInjectOverload_BothInvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("s");
            b.Bind<int>().FromInstance(7);
            b.Bind<OverloadOverrideDerived>().Default().FromConstructor();
        }).Build(CancellationToken.None);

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
    public async Task TestOverrideOfNonSelectedBaseOverload_BothInvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<int>().FromInstance(9);
            b.Bind<string>().FromInstance("val");
            b.Bind<NonSelectedOverrideDerived>().Default().FromConstructor();
        }).Build(CancellationToken.None);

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
        public int InitAsyncCount { get; private set; }

        internal virtual void Inject() => InjectCount++;
        internal virtual void Initialize() => InitCount++;
        internal virtual Task InitializeAsync(CancellationToken ct)
        {
            InitAsyncCount++;
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class ParameterlessInternalOverrideDerived : ParameterlessInternalVirtualBase
    {
        internal override void Inject() => base.Inject();
        internal override void Initialize() => base.Initialize();
        internal override Task InitializeAsync(CancellationToken ct) => base.InitializeAsync(ct);
    }

    [Test]
    public async Task TestParameterlessInternalVirtualOverride_InvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<ParameterlessInternalOverrideDerived>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<ParameterlessInternalOverrideDerived>();
        Assert.That(instance.InjectCount, Is.EqualTo(1));
        Assert.That(instance.InitCount, Is.EqualTo(1));
        Assert.That(instance.InitAsyncCount, Is.EqualTo(1));
    }

    [ManualDi]
    public class OrderedAsyncDep
    {
        public bool Injected { get; private set; }
        public bool Initialized { get; private set; }

        public void Inject() => Injected = true;

        public async Task InitializeAsync(CancellationToken ct)
        {
            await Task.Yield();
            Initialized = true;
        }
    }

    [ManualDi]
    public class VirtualDependsOnBase
    {
        private OrderedAsyncDep? _dep;
        public bool DepWasInjectedOnInject { get; private set; }
        public bool DepWasInitializedOnInitializeAsync { get; private set; }
        public int InjectCount { get; private set; }

        public virtual void Inject(OrderedAsyncDep dep)
        {
            InjectCount++;
            _dep = dep;
            DepWasInjectedOnInject = dep.Injected;
        }

        public virtual Task InitializeAsync(CancellationToken ct)
        {
            DepWasInitializedOnInitializeAsync = _dep?.Initialized ?? false;
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class VirtualDependsOnDerived : VirtualDependsOnBase
    {
        public override void Inject(OrderedAsyncDep dep)
        {
            base.Inject(dep);
        }

        public override Task InitializeAsync(CancellationToken ct)
        {
            return base.InitializeAsync(ct);
        }
    }

    [Test]
    public async Task TestVirtualOverride_PreservesBaseDependsOnOrdering()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            // Bind consumer before dependency to verify DependsOn from Base still orders injection & initialization
            b.Bind<VirtualDependsOnDerived>().Default().FromConstructor();
            b.Bind<OrderedAsyncDep>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<VirtualDependsOnDerived>();
        Assert.That(instance.InjectCount, Is.EqualTo(1));
        Assert.That(instance.DepWasInjectedOnInject, Is.True);
        Assert.That(instance.DepWasInitializedOnInitializeAsync, Is.True);
    }

    [ManualDi]
    public class CovariantInitAsyncBase
    {
        public int InitAsyncCount { get; private set; }

        public virtual object InitializeAsync(CancellationToken ct)
        {
            InitAsyncCount++;
            return Task.CompletedTask;
        }
    }

    [ManualDi]
    public class CovariantInitAsyncDerived : CovariantInitAsyncBase
    {
        public override Task InitializeAsync(CancellationToken ct)
        {
            base.InitializeAsync(ct);
            return Task.CompletedTask;
        }
    }

    [Test]
    public async Task TestCovariantReturnInitializeAsync_BaseNotTask_DerivedStillInvokedOnce()
    {
        await using var diContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<CovariantInitAsyncDerived>().Default().FromConstructor();
        }).Build(CancellationToken.None);

        var instance = diContainer.Resolve<CovariantInitAsyncDerived>();
        Assert.That(instance.InitAsyncCount, Is.EqualTo(1));
    }
}