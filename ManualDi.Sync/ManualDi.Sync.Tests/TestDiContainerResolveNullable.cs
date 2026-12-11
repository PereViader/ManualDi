using System;
using NUnit.Framework;

namespace ManualDi.Sync.Tests;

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
    public void TestResolveNullable_BoundAndUnboundReferenceType()
    {
        var service = new Service();
        var obj = new object();

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<object>().FromInstance(obj);
        }).Build();

        Assert.That(container.ResolveNullable<IService>(), Is.SameAs(service));
        Assert.That(container.ResolveNullable<object>(), Is.SameAs(obj));
        Assert.That(container.ResolveNullable<string>(), Is.Null);
        Assert.That(container.ResolveNullable<Service>(), Is.Null);
    }

    [Test]
    public void TestResolveNullableValue_BoundAndUnboundValueType()
    {
        var custom = new CustomValue(7);

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<int>().FromInstance(0);
            b.Bind<CustomValue>().FromInstance(custom);
        }).Build();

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
    public void TestResolveNullableByType_BoundAndUnbound()
    {
        var service = new Service();
        var custom = new CustomValue(9);

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<int>().FromInstance(0);
            b.Bind<CustomValue>().FromInstance(custom);
        }).Build();

        Assert.That(container.ResolveNullable(typeof(IService)), Is.SameAs(service));
        Assert.That(container.ResolveNullable(typeof(int)), Is.EqualTo(0));
        Assert.That(container.ResolveNullable(typeof(CustomValue)), Is.EqualTo(custom));
        Assert.That(container.ResolveNullable(typeof(string)), Is.Null);
        Assert.That(container.ResolveNullable(typeof(long)), Is.Null);
    }

    [Test]
    public void TestResolveNullable_ParentContainer()
    {
        var parentService = new Service();

        using var parent = new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(parentService);
            b.Bind<int>().FromInstance(42);
        }).Build();

        using var child = new DiContainerBindings()
            .WithParentContainer(parent)
            .Build();

        Assert.That(child.ResolveNullable<IService>(), Is.SameAs(parentService));
        Assert.That(child.ResolveNullableValue<int>(), Is.EqualTo(42));
        Assert.That(child.ResolveNullable(typeof(IService)), Is.SameAs(parentService));
        Assert.That(child.ResolveNullable(typeof(int)), Is.EqualTo(42));
        Assert.That(child.ResolveNullable<string>(), Is.Null);
        Assert.That(child.ResolveNullableValue<long>(), Is.Null);
        Assert.That(child.ResolveNullable(typeof(string)), Is.Null);
    }
}
