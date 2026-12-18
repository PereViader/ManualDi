using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerInstall
{
    private sealed class RecordingInstaller(string value, List<string> installOrder) : IInstaller
    {
        public DiContainerBindings? ReceivedBindings { get; private set; }
        public int InstallCount { get; private set; }

        public void Install(DiContainerBindings bindings)
        {
            InstallCount++;
            ReceivedBindings = bindings;
            installOrder.Add(value);
            bindings.Bind<string>().FromInstance(value);
        }
    }

    private sealed class CompositeInstaller(IInstaller inner) : IInstaller
    {
        public void Install(DiContainerBindings bindings)
        {
            bindings.Install(inner);
            bindings.Bind<object>().FromInstance(new object());
        }
    }

    [Test]
    public async Task TestInstall_SingleIInstaller_InstallsAndReturnsSameBindings()
    {
        var order = new List<string>();
        var installer = new RecordingInstaller("alpha", order);
        var bindings = new DiContainerBindings();

        var returned = bindings.Install(installer);

        Assert.That(returned, Is.SameAs(bindings));
        Assert.That(installer.InstallCount, Is.EqualTo(1));
        Assert.That(installer.ReceivedBindings, Is.SameAs(bindings));
        Assert.That(order, Is.EqualTo(new[] { "alpha" }));

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(container.Resolve<string>(), Is.EqualTo("alpha"));
    }

    [Test]
    public async Task TestInstall_EnumerableIInstaller_ExecutesInOrderAndHandlesEmpty()
    {
        var order = new List<string>();
        var installers = new IInstaller[]
        {
            new RecordingInstaller("first", order),
            new RecordingInstaller("second", order),
            new RecordingInstaller("third", order),
        };

        var bindings = new DiContainerBindings();
        var returned = bindings.Install((IEnumerable<IInstaller>)installers);
        Assert.That(returned, Is.SameAs(bindings));

        var emptyReturned = bindings.Install(Array.Empty<IInstaller>());
        Assert.That(emptyReturned, Is.SameAs(bindings));

        Assert.That(order, Is.EqualTo(new[] { "first", "second", "third" }));

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(container.ResolveAll<string>(), Is.EqualTo(new[] { "first", "second", "third" }));
    }

    [Test]
    public async Task TestInstall_EnumerableInstallDelegate_ExecutesInOrderAndHandlesEmpty()
    {
        var order = new List<string>();
        IEnumerable<InstallDelegate> delegates =
        [
            b => { order.Add("d1"); b.Bind<string>().FromInstance("d1"); },
            b => { order.Add("d2"); b.Bind<string>().FromInstance("d2"); },
        ];

        var bindings = new DiContainerBindings();
        var returned = bindings.Install(delegates);
        Assert.That(returned, Is.SameAs(bindings));

        var emptyReturned = bindings.Install(Array.Empty<InstallDelegate>());
        Assert.That(emptyReturned, Is.SameAs(bindings));

        Assert.That(order, Is.EqualTo(new[] { "d1", "d2" }));

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(container.ResolveAll<string>(), Is.EqualTo(new[] { "d1", "d2" }));
    }

    [Test]
    public async Task TestInstall_AllOverloadsFluentChainingAndNestedInstaller()
    {
        var order = new List<string>();
        var bindings = new DiContainerBindings();

        await using var container = await bindings
            .Install(new CompositeInstaller(new RecordingInstaller("nested", order)))
            .Install(b =>
            {
                order.Add("delegate");
                b.Bind<string>().FromInstance("delegate");
            })
            .Install((IEnumerable<IInstaller>)[new RecordingInstaller("enum_installer", order)])
            .Install((IEnumerable<InstallDelegate>)[b =>
            {
                order.Add("enum_delegate");
                b.Bind<string>().FromInstance("enum_delegate");
            }])
            .Build(CancellationToken.None);

        Assert.That(order, Is.EqualTo(new[] { "nested", "delegate", "enum_installer", "enum_delegate" }));
        Assert.That(container.Resolve<object>(), Is.Not.Null);
        Assert.That(container.ResolveAll<string>(), Is.EqualTo(new[] { "nested", "delegate", "enum_installer", "enum_delegate" }));
    }
}
