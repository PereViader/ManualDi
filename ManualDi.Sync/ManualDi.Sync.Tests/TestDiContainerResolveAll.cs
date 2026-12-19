using System.Collections.Generic;
using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestDiContainerResolveAll
{
    private interface IItem;
    private sealed class Item(int id) : IItem
    {
        public int Id { get; } = id;
    }

    [Test]
    public void TestResolveAll_GenericAndByType_ReturnsAllBindingsInOrderAndEmptyWhenUnbound()
    {
        var first = new Item(1);
        var second = new Item(2);

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IItem, Item>().FromInstance(first);
            b.Bind<IItem, Item>().FromInstance(second);
        }).Build();

        Assert.That(container.ResolveAll<IItem>(), Is.EqualTo(new IItem[] { first, second }));
        Assert.That(container.ResolveAll(typeof(IItem)), Is.EqualTo(new object[] { first, second }));
        Assert.That(container.ResolveAll<Item>(), Is.Empty);
        Assert.That(container.ResolveAll(typeof(Item)), Is.Empty);
        Assert.That(container.ResolveAll<string>(), Is.Empty);
        Assert.That(container.ResolveAll(typeof(string)), Is.Empty);
    }

    [Test]
    public void TestResolveAll_ByType_IncludesChildThenParentBindings()
    {
        var parentItem = new Item(1);
        var childItem1 = new Item(2);
        var childItem2 = new Item(3);

        using var parent = new DiContainerBindings().Install(b =>
        {
            b.Bind<IItem, Item>().FromInstance(parentItem);
        }).Build();

        using var child = new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<IItem, Item>().FromInstance(childItem1);
                b.Bind<IItem, Item>().FromInstance(childItem2);
            })
            .Build();

        Assert.That(child.ResolveAll<IItem>(), Is.EqualTo(new IItem[] { childItem1, childItem2, parentItem }));
        Assert.That(child.ResolveAll(typeof(IItem)), Is.EqualTo(new object[] { childItem1, childItem2, parentItem }));
    }

    [Test]
    public void TestResolveAllContainer_AppendsToEndOfExistingListAcrossParent()
    {
        var existing = new Item(0);
        var parentItem = new Item(1);
        var childItem = new Item(2);

        using var parent = new DiContainerBindings().Install(b =>
        {
            b.Bind<IItem, Item>().FromInstance(parentItem);
        }).Build();

        using var child = new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<IItem, Item>().FromInstance(childItem);
            })
            .Build();

        var results = new List<object> { existing };
        child.ResolveAllContainer(typeof(IItem), results);

        Assert.That(results, Is.EqualTo(new object[] { existing, childItem, parentItem }));
    }
}
