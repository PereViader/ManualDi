using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerResolveNullable
{
    private interface IService;
    private sealed class Service : IService;

    private readonly struct CustomValue(int id) : IEquatable<CustomValue>
    {
        public int Id { get; } = id;

        public bool Equals(CustomValue other) => Id == other.Id;
        public override bool Equals(object? obj) => obj is CustomValue other && Equals(other);
        public override int GetHashCode() => Id;
    }

    [Test]
    public async Task TestResolveNullable_BoundAndUnboundReferenceType()
    {
        var service = new Service();
        var obj = new object();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<object>().FromInstance(obj);
        }).Build(CancellationToken.None);

        Assert.That(container.ResolveNullable<IService>(), Is.SameAs(service));
        Assert.That(container.ResolveNullable<object>(), Is.SameAs(obj));
        Assert.That(container.ResolveNullable<string>(), Is.Null);
        Assert.That(container.ResolveNullable<Service>(), Is.Null);
    }

    [Test]
    public async Task TestResolveNullableValue_BoundAndUnboundValueType()
    {
        var custom = new CustomValue(7);

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<int>().FromInstance(0);
            b.Bind<CustomValue>().FromInstance(custom);
        }).Build(CancellationToken.None);

        var resolvedInt = container.ResolveNullableValue<int>();
        Assert.That(resolvedInt.HasValue, Is.True);
        Assert.That(resolvedInt!.Value, Is.EqualTo(0));

        var resolvedCustom = container.ResolveNullableValue<CustomValue>();
        Assert.That(resolvedCustom.HasValue, Is.True);
        Assert.That(resolvedCustom!.Value, Is.EqualTo(custom));

        var missingLong = container.ResolveNullableValue<long>();
        Assert.That(missingLong.HasValue, Is.False);
        Assert.That(missingLong, Is.Null);
    }

    [Test]
    public async Task TestResolveNullableByType_BoundAndUnbound()
    {
        var service = new Service();
        var custom = new CustomValue(9);

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<int>().FromInstance(0);
            b.Bind<CustomValue>().FromInstance(custom);
        }).Build(CancellationToken.None);

        Assert.That(container.ResolveNullable(typeof(IService)), Is.SameAs(service));
        Assert.That(container.ResolveNullable(typeof(int)), Is.EqualTo(0));
        Assert.That(container.ResolveNullable(typeof(CustomValue)), Is.EqualTo(custom));
        Assert.That(container.ResolveNullable(typeof(string)), Is.Null);
        Assert.That(container.ResolveNullable(typeof(long)), Is.Null);
    }

    [Test]
    public async Task TestResolveNullable_ParentContainer()
    {
        var parentService = new Service();

        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(parentService);
            b.Bind<int>().FromInstance(42);
        }).Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Build(CancellationToken.None);

        Assert.That(child.ResolveNullable<IService>(), Is.SameAs(parentService));
        Assert.That(child.ResolveNullableValue<int>(), Is.EqualTo(42));
        Assert.That(child.ResolveNullable(typeof(IService)), Is.SameAs(parentService));
        Assert.That(child.ResolveNullable(typeof(int)), Is.EqualTo(42));
        Assert.That(child.ResolveNullable<string>(), Is.Null);
        Assert.That(child.ResolveNullableValue<long>(), Is.Null);
        Assert.That(child.ResolveNullable(typeof(string)), Is.Null);
    }

    [Test]
    public async Task TestResolveNullable_AsyncCreatedBinding_ResolvesSynchronously()
    {
        var service = new Service();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return service;
            });
            b.Bind<int>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return 123;
            });
        }).Build(CancellationToken.None);

        Assert.That(container.ResolveNullable<IService>(), Is.SameAs(service));
        Assert.That(container.ResolveNullableValue<int>(), Is.EqualTo(123));
        Assert.That(container.ResolveNullable(typeof(IService)), Is.SameAs(service));
        Assert.That(container.ResolveNullable(typeof(int)), Is.EqualTo(123));
    }
}
