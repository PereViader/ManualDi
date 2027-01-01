using System;
using System.Collections;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDependencyResolver
{
    private sealed class ParentDep { }
    private sealed class ChildDep { }

    private sealed class CustomContainer : IDiContainer
    {
        private readonly Func<Type, bool> wouldResolve;

        public CustomContainer(Func<Type, bool> wouldResolve)
        {
            this.wouldResolve = wouldResolve;
        }

        public CancellationToken CancellationToken => CancellationToken.None;
        public Binding? InjectedBinding => null;
        public object? ResolveContainer(Type type) => null;
        public void ResolveAllContainer(Type type, IList resolutions) { }
        public bool WouldResolveContainer(Type type) => wouldResolve(type);
        public void QueueDispose(IDisposable disposable) { }
        public void QueueDispose(Action disposableAction) { }
        public void QueueAsyncDispose(IAsyncDisposable asyncDisposable) { }
        public void QueueAsyncDispose(Func<ValueTask> asyncDisposableFunc) { }
        public ValueTask DisposeAsync() => default;
    }

    [Test]
    public void IDiContainer_DoesNotInherit_IDependencyResolver()
    {
        Assert.That(typeof(IDependencyResolver).IsAssignableFrom(typeof(IDiContainer)), Is.False);
    }

    [Test]
    public void DiContainer_ImplementsIDependencyResolverExplicitly()
    {
        Assert.That(typeof(IDependencyResolver).IsAssignableFrom(typeof(DiContainer)), Is.True);

        var methodNames = new[]
        {
            nameof(IDependencyResolver.ConstructorDependency),
            nameof(IDependencyResolver.NullableConstructorDependency),
            nameof(IDependencyResolver.AllConstructorDependency),
            nameof(IDependencyResolver.InjectionDependency),
            nameof(IDependencyResolver.NullableInjectionDependency),
        };

        foreach (var name in methodNames)
        {
            Assert.That(
                typeof(DiContainer).GetMethod(name, BindingFlags.Public | BindingFlags.Instance),
                Is.Null,
                $"Expected {name} to be implemented explicitly on DiContainer");
        }
    }

    [Test]
    public async Task DiContainer_ForwardsDependenciesToParentDiContainer()
    {
        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<ParentDep>().FromInstance(new ParentDep());
        }).Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<ChildDep>()
                    .FromInstance(new ChildDep())
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<ParentDep>();
                        d.NullableConstructorDependency<ParentDep>();
                        d.AllConstructorDependency<ParentDep>();
                        d.InjectionDependency<ParentDep>();
                        d.NullableInjectionDependency<string>();
                    });
            })
            .Build(CancellationToken.None);

        Assert.That(child.Resolve<ChildDep>(), Is.Not.Null);
        Assert.That(child.Resolve<ParentDep>(), Is.SameAs(parent.Resolve<ParentDep>()));

        var missingBindings = new DiContainerBindings()
            .WithParentContainer(parent)
            .Install(b =>
            {
                b.Bind<ChildDep>()
                    .FromInstance(new ChildDep())
                    .DependsOn(d => d.ConstructorDependency<string>());
            });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await missingBindings.Build(CancellationToken.None));
    }

    [Test]
    public async Task DiContainer_CustomParent_UsesWouldResolveContainerForRequiredDependencies()
    {
        var customParent = new CustomContainer(type => type == typeof(ParentDep));

        await using var child = await new DiContainerBindings()
            .WithParentContainer(customParent)
            .Install(b =>
            {
                b.Bind<ChildDep>()
                    .FromInstance(new ChildDep())
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<ParentDep>();
                        d.InjectionDependency<ParentDep>();
                        d.NullableConstructorDependency<string>();
                        d.AllConstructorDependency<string>();
                        d.NullableInjectionDependency<string>();
                    });
            })
            .Build(CancellationToken.None);

        Assert.That(child.Resolve<ChildDep>(), Is.Not.Null);
    }

    [Test]
    public void DiContainer_CustomParent_MissingRequiredConstructorDependency_Throws()
    {
        var customParent = new CustomContainer(_ => false);

        var bindings = new DiContainerBindings()
            .WithParentContainer(customParent)
            .Install(b =>
            {
                b.Bind<ChildDep>()
                    .FromInstance(new ChildDep())
                    .DependsOn(d => d.ConstructorDependency<ParentDep>());
            });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
    }

    [Test]
    public void DiContainer_CustomParent_MissingRequiredInjectionDependency_Throws()
    {
        var customParent = new CustomContainer(_ => false);

        var bindings = new DiContainerBindings()
            .WithParentContainer(customParent)
            .Install(b =>
            {
                b.Bind<ChildDep>()
                    .FromInstance(new ChildDep())
                    .DependsOn(d => d.InjectionDependency<ParentDep>());
            });

        Assert.ThrowsAsync<InvalidOperationException>(async () => await bindings.Build(CancellationToken.None));
    }
}
