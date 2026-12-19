using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerResolveAll
{
    private interface IItem;
    private sealed class Item(int id) : IItem
    {
        public int Id { get; } = id;
    }

    [Test]
    public async Task TestResolveAll_GenericAndByType_ReturnsAllBindingsInOrderAndEmptyWhenUnbound()
    {
        var first = new Item(1);
        var second = new Item(2);

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IItem, Item>().FromInstance(first);
            b.Bind<IItem, Item>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return second;
            });
        }).Build(CancellationToken.None);

        Assert.That(container.ResolveAll<IItem>(), Is.EqualTo(new IItem[] { first, second }));
        Assert.That(container.ResolveAll(typeof(IItem)), Is.EqualTo(new object[] { first, second }));
        Assert.That(container.ResolveAll<Item>(), Is.Empty);
        Assert.That(container.ResolveAll(typeof(Item)), Is.Empty);
        Assert.That(container.ResolveAll<string>(), Is.Empty);
        Assert.That(container.ResolveAll(typeof(string)), Is.Empty);
    }

    [Test]
    public async Task TestResolveAll_ByType_IncludesChildThenParentBindings()
    {
        var parentItem = new Item(1);
        var childItem1 = new Item(2);
        var childItem2 = new Item(3);

        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IItem, Item>().FromInstance(parentItem);
        }).Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<IItem, Item>().FromInstance(childItem1);
                b.Bind<IItem, Item>().FromInstance(childItem2);
            })
            .Build(CancellationToken.None);

        Assert.That(child.ResolveAll<IItem>(), Is.EqualTo(new IItem[] { childItem1, childItem2, parentItem }));
        Assert.That(child.ResolveAll(typeof(IItem)), Is.EqualTo(new object[] { childItem1, childItem2, parentItem }));
    }

    [Test]
    public async Task TestResolveAllContainer_AppendsToEndOfExistingListAcrossParent()
    {
        var existing = new Item(0);
        var parentItem = new Item(1);
        var childItem = new Item(2);

        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IItem, Item>().FromInstance(parentItem);
        }).Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<IItem, Item>().FromInstance(childItem);
            })
            .Build(CancellationToken.None);

        var results = new List<object> { existing };
        child.ResolveAllContainer(typeof(IItem), results);

        Assert.That(results, Is.EqualTo(new object[] { existing, childItem, parentItem }));
    }
}
