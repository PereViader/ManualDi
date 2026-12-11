using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestTypeHandleCache
{
    private interface IService
    {
        string Id { get; }
    }

    private sealed class ServiceImpl : IService
    {
        public string Id { get; }

        public ServiceImpl(string id)
        {
            Id = id;
        }
    }

    private readonly struct ValuePayload
    {
        public int Number { get; }

        public ValuePayload(int number)
        {
            Number = number;
        }
    }

    private struct PrimaryKey { }
    private struct SecondaryKey { }

    private sealed class ConfigOption
    {
        public bool Enabled { get; init; }
    }

    private sealed class SubDep
    {
        public string Value { get; }

        public SubDep(string value)
        {
            Value = value;
        }
    }

    private sealed class SubRoot
    {
        public SubDep Dep { get; }
        public string ParentValue { get; }
        public IReadOnlyList<IService> AllServices { get; }

        public SubRoot(SubDep dep, string parentValue, IReadOnlyList<IService> allServices)
        {
            Dep = dep;
            ParentValue = parentValue;
            AllServices = allServices;
        }
    }

    [Test]
    public async Task TestGenericAndNonGenericParityAcrossTypeShapes()
    {
        var service = new ServiceImpl("svc");
        var intList = new List<int> { 1, 2 };
        var stringList = new List<string> { "a", "b" };
        var array = new[] { 10, 20 };

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, ServiceImpl>().FromInstance(service);
            b.Bind<int>().FromInstance(42);
            b.Bind<int?>().FromInstance(99);
            b.Bind<ValuePayload>().FromInstance(new ValuePayload(7));
            b.Bind<List<int>>().FromInstance(intList);
            b.Bind<List<string>>().FromInstance(stringList);
            b.Bind<int[]>().FromInstance(array);
            b.BindKeyed<IService, ServiceImpl, PrimaryKey>().FromMethod(_ => new ServiceImpl("primary"));
            b.Bind<Task<IService>>().FromMethod(_ => Task.FromResult<object?>(service));
            b.Bind<Task<string>>().FromMethod(_ => Task.FromResult<object?>(null));
            b.Bind<Task<int>>().FromMethod(_ => Task.FromResult<object?>(77));
            b.Bind<Task<double>>().FromMethod(_ => Task.FromResult<object?>(null));
        }).Build(CancellationToken.None);

        Assert.That(container.Resolve<IService>(), Is.SameAs(service));
        Assert.That(container.Resolve(typeof(IService)), Is.SameAs(service));
        Assert.That(container.Resolve<int>(), Is.EqualTo(42));
        Assert.That(container.Resolve<int?>(), Is.EqualTo(99));
        Assert.That(container.ResolveNullableValue<int>(), Is.EqualTo(42));
        Assert.That(container.ResolveNullableValue<ValuePayload>(), Is.EqualTo(new ValuePayload(7)));
        Assert.That(container.ResolveNullableValue<double>(), Is.Null);
        Assert.That(container.ResolveNullable<IService>(), Is.SameAs(service));
        Assert.That(container.ResolveNullable<string>(), Is.Null);

        Assert.That(await container.ResolveNullableAsync<IService>(), Is.SameAs(service));
        Assert.That(await container.ResolveNullableAsync<string>(), Is.Null);
        Assert.That(await container.ResolveNullableValueAsync<int>(), Is.EqualTo(77));
        Assert.That(await container.ResolveNullableValueAsync<double>(), Is.Null);
        Assert.ThrowsAsync<InvalidOperationException>(async () => await container.ResolveNullableAsync<ServiceImpl>());
        Assert.ThrowsAsync<InvalidOperationException>(async () => await container.ResolveNullableValueAsync<long>());

        Assert.That(container.Resolve<List<int>>(), Is.SameAs(intList));
        Assert.That(container.Resolve<List<string>>(), Is.SameAs(stringList));
        Assert.That(container.Resolve<int[]>(), Is.SameAs(array));

        Assert.That(container.TryResolve<IService>(out var trySvc), Is.True);
        Assert.That(trySvc, Is.SameAs(service));
        Assert.That(container.TryResolve(typeof(IService), out var trySvcObj), Is.True);
        Assert.That(trySvcObj, Is.SameAs(service));
        Assert.That(container.TryResolve<string>(out var missingStr), Is.False);
        Assert.That(missingStr, Is.Null);

        var keyedPrimary = container.ResolveKeyed<IService, PrimaryKey>();
        Assert.That(keyedPrimary.Id, Is.EqualTo("primary"));
        Assert.That(container.ResolveKeyedNullable<IService, SecondaryKey>(), Is.Null);

        Assert.That(container.WouldResolve<IService>(), Is.True);
        Assert.That(container.WouldResolve(typeof(IService)), Is.True);
        Assert.That(container.WouldResolve<string>(), Is.False);
        Assert.That(container.WouldResolveAsync<IService>(), Is.True);
        Assert.That(container.WouldResolveAsync<ServiceImpl>(), Is.False);

        var allServices = container.ResolveAll<IService>();
        Assert.That(allServices, Has.Count.EqualTo(2));
        Assert.That(container.ResolveAll(typeof(IService)), Has.Count.EqualTo(2));
    }

    [Test]
    public async Task TestBindingsIntPtrAddGetRemoveAndResolveInstance()
    {
        var config = new ConfigOption { Enabled = true };
        var bindings = new DiContainerBindings();
        bindings.Bind<ConfigOption>().FromInstance(config);
        bindings.Bind<int>().FromInstance(1);
        bindings.Rebind<int>().FromInstance(2);
        bindings.Bind<string>().FromInstance("removed");
        bindings.Unbind<string>();

        Assert.That(bindings.ResolveInstance<ConfigOption>(), Is.SameAs(config));
        Assert.That(bindings.TryResolveInstance<ConfigOption>(out var tryConfig), Is.True);
        Assert.That(tryConfig, Is.SameAs(config));
        Assert.That(bindings.ResolveInstanceNullable<ConfigOption>(), Is.SameAs(config));
        Assert.That(bindings.ResolveInstanceNullable<ServiceImpl>(), Is.Null);
        Assert.That(bindings.ResolveInstanceNullableValue<int>(), Is.EqualTo(2));
        Assert.That(bindings.ResolveInstanceNullableValue<double>(), Is.Null);

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(container.Resolve<int>(), Is.EqualTo(2));
        Assert.That(container.WouldResolve<string>(), Is.False);
    }

    [Test]
    public async Task TestMultiLevelDiContainerParentChain()
    {
        var grandparentService = new ServiceImpl("grandparent");
        var parentService = new ServiceImpl("parent");
        var childService = new ServiceImpl("child");

        var gpKeyedService = new ServiceImpl("gp-keyed");

        await using var grandparent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService>().FromInstance(grandparentService);
            b.Bind<string>().FromInstance("from-grandparent");
            b.Bind<int>().FromInstance(100);
            b.BindKeyed<IService, ServiceImpl, PrimaryKey>().FromInstance(gpKeyedService);
            b.Bind<Task<string>>().FromMethod(_ => Task.FromResult<object?>("async-gp"));
        }).Build(CancellationToken.None);

        await using var parent = await new DiContainerBindings()
            .WithParentContainer(grandparent)
            .Install(b =>
            {
                b.Bind<IService>().FromInstance(parentService);
                b.Bind<long>().FromInstance(200L);
            })
            .Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<IService>().FromInstance(childService);
            })
            .Build(CancellationToken.None);

        Assert.That(child.Resolve<IService>(), Is.SameAs(childService));
        Assert.That(child.Resolve<long>(), Is.EqualTo(200L));
        Assert.That(child.Resolve<string>(), Is.EqualTo("from-grandparent"));
        Assert.That(child.Resolve(typeof(string)), Is.EqualTo("from-grandparent"));
        Assert.That(child.ResolveNullableValue<int>(), Is.EqualTo(100));
        Assert.That(child.ResolveNullableValue<double>(), Is.Null);
        Assert.That(child.ResolveNullable<ConfigOption>(), Is.Null);
        Assert.That(await child.ResolveNullableAsync<string>(), Is.EqualTo("async-gp"));
        Assert.That(child.ResolveKeyed<IService, PrimaryKey>(), Is.SameAs(gpKeyedService));
        Assert.That(child.ResolveKeyedNullable<IService, SecondaryKey>(), Is.Null);

        Assert.That(child.TryResolve<string>(out var gpString), Is.True);
        Assert.That(gpString, Is.EqualTo("from-grandparent"));
        Assert.That(child.TryResolve<double>(out _), Is.False);

        Assert.That(child.WouldResolve<string>(), Is.True);
        Assert.That(child.WouldResolve<double>(), Is.False);
        Assert.That(child.WouldResolveAsync<string>(), Is.True);
        Assert.That(child.WouldResolveAsync<double>(), Is.False);

        var all = child.ResolveAll<IService>();
        Assert.That(all, Is.EqualTo(new IService[] { childService, parentService, grandparentService, gpKeyedService }));
        Assert.That(child.ResolveAll(typeof(IService)), Is.EqualTo(new object[] { childService, parentService, grandparentService, gpKeyedService }));
        Assert.That(child.ResolveAll<double>(), Is.Empty);

        var missingEx = Assert.Throws<InvalidOperationException>(() => child.Resolve<double>());
        Assert.That(missingEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(double).FullName} injected into null"));
    }

    [Test]
    public async Task TestDirectCustomIDiContainerFallback()
    {
        var custom = Substitute.For<IDiContainer>();
        var service = new ServiceImpl("custom");
        var keyedService = new ServiceImpl("custom-keyed");

        custom.ResolveContainer(typeof(IService)).Returns(service);
        custom.ResolveContainer(typeof(int)).Returns(55);
        custom.ResolveContainer(typeof(Keyed<IService, PrimaryKey>)).Returns(keyedService);
        custom.ResolveContainer(typeof(Task<IService>)).Returns(Task.FromResult<object?>(service));
        custom.ResolveContainer(typeof(Task<int>)).Returns(Task.FromResult<object?>(88));
        custom.WouldResolveContainer(typeof(IService)).Returns(true);
        custom.WouldResolveContainer(typeof(double)).Returns(false);
        custom.WouldResolveContainer(typeof(Task<IService>)).Returns(true);
        custom.WouldResolveContainer(typeof(Task<double>)).Returns(false);
        custom.When(c => c.ResolveAllContainer(typeof(IService), Arg.Any<IList>()))
            .Do(call => call.ArgAt<IList>(1).Add(service));

        Assert.That(custom.Resolve<IService>(), Is.SameAs(service));
        Assert.That(custom.TryResolve<IService>(out var resolved), Is.True);
        Assert.That(resolved, Is.SameAs(service));
        Assert.That(custom.TryResolve<double>(out _), Is.False);
        Assert.That(custom.ResolveNullable<IService>(), Is.SameAs(service));
        Assert.That(custom.ResolveNullable<string>(), Is.Null);
        Assert.That(custom.ResolveNullableValue<int>(), Is.EqualTo(55));
        Assert.That(custom.ResolveNullableValue<double>(), Is.Null);
        Assert.That(await custom.ResolveNullableAsync<IService>(), Is.SameAs(service));
        Assert.That(await custom.ResolveNullableValueAsync<int>(), Is.EqualTo(88));
        Assert.That(custom.ResolveKeyed<IService, PrimaryKey>(), Is.SameAs(keyedService));
        Assert.That(custom.ResolveKeyedNullable<IService, PrimaryKey>(), Is.SameAs(keyedService));
        Assert.That(custom.ResolveKeyedNullable<IService, SecondaryKey>(), Is.Null);
        Assert.That(custom.WouldResolve<IService>(), Is.True);
        Assert.That(custom.WouldResolve<double>(), Is.False);
        Assert.That(custom.WouldResolveAsync<IService>(), Is.True);
        Assert.That(custom.WouldResolveAsync<double>(), Is.False);
        Assert.That(custom.ResolveAll<IService>(), Is.EqualTo(new[] { service }));
        Assert.Throws<InvalidOperationException>(() => custom.Resolve<double>());
    }

    [Test]
    public async Task TestDiContainerWithCustomIDiContainerAncestorFallback()
    {
        var customGrandparent = Substitute.For<IDiContainer>();
        var localService = new ServiceImpl("local");
        var midService = new ServiceImpl("mid");
        var customService = new ServiceImpl("custom-grandparent");

        customGrandparent.ResolveContainer(typeof(string)).Returns("from-custom-gp");
        customGrandparent.ResolveContainer(typeof(int)).Returns(77);
        customGrandparent.ResolveContainer(typeof(Keyed<IService, PrimaryKey>)).Returns(customService);
        customGrandparent.ResolveContainer(typeof(Task<string>)).Returns(Task.FromResult<object?>("async-custom-gp"));
        customGrandparent.WouldResolveContainer(typeof(string)).Returns(true);
        customGrandparent.WouldResolveContainer(typeof(double)).Returns(false);
        customGrandparent.WouldResolveContainer(typeof(Task<string>)).Returns(true);
        customGrandparent.WouldResolveContainer(typeof(Task<double>)).Returns(false);
        customGrandparent.When(c => c.ResolveAllContainer(typeof(IService), Arg.Any<IList>()))
            .Do(call => call.ArgAt<IList>(1).Add(customService));

        await using var midParent = await new DiContainerBindings()
            .WithParentContainer(customGrandparent)
            .Install(b =>
            {
                b.Bind<IService>().FromInstance(midService);
                b.Bind<long>().FromInstance(123L);
            })
            .Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(midParent)
            .Install(b =>
            {
                b.Bind<IService>().FromInstance(localService);
            })
            .Build(CancellationToken.None);

        // Hits in DiContainer chain must NOT fall through to custom grandparent
        Assert.That(child.Resolve<IService>(), Is.SameAs(localService));
        Assert.That(child.Resolve<long>(), Is.EqualTo(123L));
        Assert.That(child.WouldResolve<IService>(), Is.True);
        Assert.That(child.WouldResolve<long>(), Is.True);
        customGrandparent.DidNotReceive().ResolveContainer(typeof(IService));
        customGrandparent.DidNotReceive().ResolveContainer(typeof(long));
        customGrandparent.DidNotReceive().WouldResolveContainer(typeof(IService));
        customGrandparent.DidNotReceive().WouldResolveContainer(typeof(long));

        // Misses in DiContainer chain MUST fall through to custom grandparent
        Assert.That(child.Resolve<string>(), Is.EqualTo("from-custom-gp"));
        Assert.That(child.Resolve(typeof(string)), Is.EqualTo("from-custom-gp"));
        Assert.That(child.TryResolve<int>(out var gpInt), Is.True);
        Assert.That(gpInt, Is.EqualTo(77));
        Assert.That(child.ResolveNullable<string>(), Is.EqualTo("from-custom-gp"));
        Assert.That(child.ResolveNullableValue<int>(), Is.EqualTo(77));
        Assert.That(await child.ResolveNullableAsync<string>(), Is.EqualTo("async-custom-gp"));
        Assert.That(child.ResolveKeyed<IService, PrimaryKey>(), Is.SameAs(customService));
        Assert.That(child.ResolveKeyedNullable<IService, PrimaryKey>(), Is.SameAs(customService));
        Assert.That(child.WouldResolve<string>(), Is.True);
        Assert.That(child.WouldResolve<double>(), Is.False);
        Assert.That(child.WouldResolveAsync<string>(), Is.True);
        Assert.That(child.WouldResolveAsync<double>(), Is.False);

        // ResolveAll collects from child -> mid -> customGrandparent
        var all = child.ResolveAll<IService>();
        Assert.That(all, Is.EqualTo(new IService[] { localService, midService, customService }));

        // Missing everywhere throws
        Assert.Throws<InvalidOperationException>(() => child.Resolve<double>());
    }

    [Test]
    public async Task TestDependencyResolverAndDependencyExtractorWithTypeHandleCache()
    {
        var parentService = new ServiceImpl("parent-svc");
        var subService = new ServiceImpl("sub-svc");

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<string>().FromInstance("parent-str");
            b.Bind<IService>().FromInstance(parentService);
            b.BindSubContainer<SubRoot>(sub =>
            {
                sub.Bind<IService>().FromInstance(subService);
                sub.Bind<SubDep>()
                    .FromMethod(c => new SubDep(c.Resolve<string>()))
                    .DependsOn(d => d.ConstructorDependency<string>());
                sub.Bind<SubRoot>()
                    .FromMethod(c => new SubRoot(c.Resolve<SubDep>(), c.Resolve<string>(), c.ResolveAll<IService>()))
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<SubDep>();
                        d.ConstructorDependency<string>();
                        d.NullableConstructorDependency<int>();
                        d.AllConstructorDependency<IService>();
                        d.InjectionDependency<string>();
                        d.NullableInjectionDependency<double>();
                    });
            });
        }).Build(CancellationToken.None);

        var root = container.Resolve<SubRoot>();
        Assert.That(root.Dep.Value, Is.EqualTo("parent-str"));
        Assert.That(root.ParentValue, Is.EqualTo("parent-str"));
        Assert.That(root.AllServices, Is.EqualTo(new IService[] { subService, parentService }));

        // Verify DependencyExtractor filters local bindings and forwards external dependencies
        var extracted = new DiContainerBindings().Install(sub =>
        {
            sub.Bind<SubDep>().FromInstance(new SubDep("local"));
            sub.Bind<SubRoot>()
                .FromMethod(_ => null!)
                .DependsOn(d =>
                {
                    d.ConstructorDependency<SubDep>();
                    d.ConstructorDependency<string>();
                    d.NullableConstructorDependency<SubDep>();
                    d.NullableConstructorDependency<int>();
                    d.AllConstructorDependency<IService>();
                    d.InjectionDependency<SubDep>();
                    d.InjectionDependency<long>();
                    d.NullableInjectionDependency<SubDep>();
                    d.NullableInjectionDependency<double>();
                });
        }).GatherDependencies();

        var resolver = Substitute.For<IDependencyResolver>();
        extracted.Invoke(resolver);

        resolver.DidNotReceive().ConstructorDependency<SubDep>();
        resolver.Received(1).ConstructorDependency<string>();
        resolver.DidNotReceive().NullableConstructorDependency<SubDep>();
        resolver.Received(1).NullableConstructorDependency<int>();
        resolver.Received(1).AllConstructorDependency<IService>();
        resolver.DidNotReceive().InjectionDependency<SubDep>();
        resolver.Received(1).InjectionDependency<long>();
        resolver.DidNotReceive().NullableInjectionDependency<SubDep>();
        resolver.Received(1).NullableInjectionDependency<double>();
    }

    [Test]
    public void TestDiContainerMissingInjectionDependencyThrows()
    {
        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<SubDep>()
                    .FromMethod(_ => new SubDep("x"))
                    .DependsOn(d => d.InjectionDependency<string>());
            }).Build(CancellationToken.None);
        });

        Assert.That(ex!.Message, Does.Contain("is not registered"));
    }

    [Test]
    public async Task TestDiContainerForwardsDependencyCallsToCustomParent()
    {
        var customParent = Substitute.For<IDiContainer>();
        customParent.ResolveContainer(typeof(string)).Returns("from-parent");

        await using var container = await new DiContainerBindings()
            .WithParentContainer(customParent)
            .Install(b =>
            {
                b.Bind<SubDep>()
                    .FromMethod(c => new SubDep(c.Resolve<string>()))
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<string>();
                        d.NullableConstructorDependency<int>();
                        d.AllConstructorDependency<IService>();
                        d.InjectionDependency<long>();
                        d.NullableInjectionDependency<double>();
                    });
            }).Build(CancellationToken.None);

        customParent.Received(1).ConstructorDependency<string>();
        customParent.Received(1).NullableConstructorDependency<int>();
        customParent.Received(1).AllConstructorDependency<IService>();
        customParent.Received(1).InjectionDependency<long>();
        customParent.Received(1).NullableInjectionDependency<double>();
        Assert.That(container.Resolve<SubDep>().Value, Is.EqualTo("from-parent"));
    }
}
