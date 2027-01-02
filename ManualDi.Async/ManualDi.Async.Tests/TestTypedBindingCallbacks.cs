using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestTypedBindingCallbacks
{
    private sealed class Foo;
    private interface IBase;
    private sealed class Derived : IBase;

    private sealed class TrackingItem
    {
        public readonly List<string> Events = new();
        public void Initialize() => Events.Add("init");
        public Task InitializeAsync(CancellationToken ct)
        {
            Events.Add("init_async");
            return Task.CompletedTask;
        }
        public void DoDispose() => Events.Add("dispose");
        public ValueTask DoDisposeAsync()
        {
            Events.Add("dispose_async");
            return ValueTask.CompletedTask;
        }
    }

    private sealed class CustomException : Exception;

    private static CSharpCompilation CreateCompilation(string code, LanguageVersion languageVersion)
    {
        var references = AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .ToList();

        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(languageVersion);
        return CSharpCompilation.Create(
            "TypedBindingCallbackTest",
            [CSharpSyntaxTree.ParseText(SourceText.From(code, Encoding.UTF8), parseOptions)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithNullableContextOptions(NullableContextOptions.Enable));
    }

    [TestCase(LanguageVersion.CSharp9)]
    [TestCase(LanguageVersion.Preview)]
    public void Roslyn_FromMethodMismatch_FailsWithCS0029(LanguageVersion languageVersion)
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Foo { }
                public class Bar { }

                public static class Setup
                {
                    public static void Configure(DiContainerBindings b)
                    {
                        b.Bind<Foo>().FromMethod(c => new Bar());
                    }
                }
            }
            """;

        var diagnostics = CreateCompilation(code, languageVersion).GetDiagnostics();
        Assert.That(diagnostics.Any(d => d.Id == "CS0029"), Is.True, string.Join("\n", diagnostics));
    }

    [TestCase(LanguageVersion.CSharp9)]
    [TestCase(LanguageVersion.Preview)]
    public void Roslyn_NullableReturnAndInstance_DoNotPoisonChain(LanguageVersion languageVersion)
    {
        const string fromMethodCode = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Foo
                {
                    public void Init() { }
                }

                public static class Setup
                {
                    public static void Configure(DiContainerBindings b, Foo? nullableFoo)
                    {
                        b.Bind<Foo>()
                            .FromMethod(_ => nullableFoo)
                            .Inject((o, c) => o.Init())
                            .Initialize(o => o.Init());
                    }
                }
            }
            """;

        var fromMethodDiagnostics = CreateCompilation(fromMethodCode, languageVersion).GetDiagnostics();
        Assert.That(fromMethodDiagnostics.Select(d => d.Id), Is.EqualTo(new[] { "CS8603" }), string.Join("\n", fromMethodDiagnostics));

        const string fromInstanceCode = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Foo
                {
                    public void Init() { }
                }

                public static class Setup
                {
                    public static void Configure(DiContainerBindings b, Foo? nullableFoo)
                    {
                        b.Bind<Foo>()
                            .FromInstance(nullableFoo)
                            .Inject((o, c) => o.Init());
                    }
                }
            }
            """;

        var fromInstanceDiagnostics = CreateCompilation(fromInstanceCode, languageVersion).GetDiagnostics();
        Assert.That(fromInstanceDiagnostics.Select(d => d.Id), Is.EqualTo(new[] { "CS8604" }), string.Join("\n", fromInstanceDiagnostics));
    }

    [TestCase(LanguageVersion.CSharp9)]
    [TestCase(LanguageVersion.Preview)]
    public void Roslyn_ExplicitUntypedLambdaMigration_FailsWithCS1678(LanguageVersion languageVersion)
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Foo { }

                public static class Setup
                {
                    public static void Configure(DiContainerBindings b)
                    {
                        b.Bind<Foo>().Inject((object o, IDiContainer c) => { });
                    }
                }
            }
            """;

        var diagnostics = CreateCompilation(code, languageVersion).GetDiagnostics();
        Assert.That(diagnostics.Any(d => d.Id == "CS1678"), Is.True, string.Join("\n", diagnostics));
        Assert.That(diagnostics.Any(d => d.Id == "CS0411"), Is.False, string.Join("\n", diagnostics));
    }

    [TestCase(LanguageVersion.CSharp9)]
    [TestCase(LanguageVersion.Preview)]
    public void Roslyn_ContravariantDelegates_CompileWithZeroDiagnostics(LanguageVersion languageVersion)
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public interface IBase { }
                public class Derived : IBase { }

                public static class Setup
                {
                    public static void Configure(
                        DiContainerBindings b,
                        DisposeDelegate<IBase> disposeBase,
                        DisposeAsyncDelegate<IBase> disposeAsyncBase,
                        InitializeAsyncDelegate<IBase> initAsyncBase)
                    {
                        b.Bind<Derived>()
                            .FromMethod(_ => new Derived())
                            .InitializeAsync(initAsyncBase)
                            .Dispose(disposeBase)
                            .DisposeAsync(disposeAsyncBase);
                    }
                }
            }
            """;

        var diagnostics = CreateCompilation(code, languageVersion).GetDiagnostics();
        Assert.That(diagnostics, Is.Empty, string.Join("\n", diagnostics));
    }

    [TestCase(LanguageVersion.CSharp9)]
    [TestCase(LanguageVersion.Preview)]
    public void Roslyn_FromMethodAsyncMismatch_FailsWithCS0029(LanguageVersion languageVersion)
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Foo { }
                public class Bar { }

                public static class Setup
                {
                    public static void Configure(DiContainerBindings b)
                    {
                        b.Bind<Foo>().FromMethodAsync(async (c, ct) => new Bar());
                    }
                }
            }
            """;

        var diagnostics = CreateCompilation(code, languageVersion).GetDiagnostics();
        Assert.That(diagnostics.Any(d => d.Id == "CS0029"), Is.True, string.Join("\n", diagnostics));
    }

    [TestCase(LanguageVersion.CSharp9)]
    [TestCase(LanguageVersion.Preview)]
    public void Roslyn_ValidTypedCallbacks_CompileWithZeroDiagnostics(LanguageVersion languageVersion)
    {
        const string code = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public interface IBase { }
                public class Derived : IBase { }

                public class Foo
                {
                    public void Init() { }
                    public Task InitAsync(CancellationToken ct) => Task.CompletedTask;
                    public void Cleanup() { }
                    public ValueTask CleanupAsync() => default;
                }

                public static class Loader
                {
                    public static Task<Foo> LoadAsync(CancellationToken ct) => Task.FromResult(new Foo());
                }

                public static class Setup
                {
                    public static void Configure(DiContainerBindings b)
                    {
                        b.Bind<IBase>().FromMethod(c => new Derived());
                        b.Bind<IBase>().FromMethodAsync(async (c, ct) => { await Task.Yield(); return new Derived(); });
                        b.Bind<Foo>().FromMethodAsync((_, _) => Task.FromResult(new Foo()));
                        b.Bind<Foo>().FromMethodAsync((c, ct) => Loader.LoadAsync(ct));
                        b.Bind<object>().FromMethod(c => new object());
                        b.Bind<object>().FromMethodAsync(async (c, ct) => { await Task.Yield(); return new object(); });
                        b.Bind<object>().FromMethod(_ => "text");
                        b.Bind<Foo>().FromMethod(c => new())
                            .Inject((o, c) => o.Init())
                            .Inject((_, _) => { })
                            .Initialize(o => o.Init())
                            .Initialize(_ => { })
                            .InitializeAsync((o, ct) => o.InitAsync(ct))
                            .InitializeAsync((_, _) => Task.CompletedTask)
                            .Dispose(o => o.Cleanup())
                            .Dispose(_ => { })
                            .DisposeAsync(o => o.CleanupAsync())
                            .DisposeAsync(_ => default);
                    }
                }
            }
            """;

        var diagnostics = CreateCompilation(code, languageVersion).GetDiagnostics();
        Assert.That(diagnostics, Is.Empty, string.Join("\n", diagnostics));
    }

    [Test]
    public async Task NullCallbacks_AreIgnoredWithoutThrowing()
    {
        var item = new TrackingItem();

        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<TrackingItem>()
                .FromInstance(item)
                .Inject(null!)
                .Initialize(null!)
                .InitializeAsync(null!)
                .Dispose(null!)
                .DisposeAsync(null!);
        }).Build(CancellationToken.None))
        {
            Assert.That(container.Resolve<TrackingItem>(), Is.SameAs(item));
            Assert.That(item.Events, Is.Empty);
        }

        Assert.That(item.Events, Is.Empty);
    }

    [Test]
    public async Task ContravariantDelegates_ExecuteAndChainWithoutThrowing()
    {
        var events = new List<string>();
        DisposeDelegate<IBase> disposeBase = _ => events.Add("dispose_base");
        DisposeAsyncDelegate<IBase> disposeAsyncBase = _ =>
        {
            events.Add("dispose_async_base");
            return default;
        };
        InitializeAsyncDelegate<IBase> initAsyncBase = (_, _) =>
        {
            events.Add("init_async_base");
            return Task.CompletedTask;
        };
        InitializeAsyncDelegate<Derived> initAsyncDerived = (_, _) =>
        {
            events.Add("init_async_derived");
            return Task.CompletedTask;
        };

        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Derived>()
                .FromMethod(_ => new Derived())
                .InitializeAsync(initAsyncBase)
                .InitializeAsync(initAsyncDerived)
                .Dispose(disposeBase)
                .DisposeAsync(disposeAsyncBase);
        }).Build(CancellationToken.None))
        {
            Assert.That(container.Resolve<Derived>(), Is.Not.Null);
            Assert.That(events, Is.EqualTo(new[] { "init_async_base", "init_async_derived" }));
        }

        Assert.That(events, Is.EqualTo(new[] { "init_async_base", "init_async_derived", "dispose_async_base", "dispose_base" }));
    }

    [Test]
    public void InitializeAsync_ReturningNullTask_ThrowsNullReferenceException()
    {
        Assert.ThrowsAsync<NullReferenceException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<TrackingItem>()
                    .FromInstance(new TrackingItem())
                    .InitializeAsync((_, _) => null!);
            }).Build(CancellationToken.None);
        });

        Assert.ThrowsAsync<NullReferenceException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<TrackingItem>()
                    .FromInstance(new TrackingItem())
                    .Initialize(o => o.Initialize())
                    .InitializeAsync((_, _) => null!);
            }).Build(CancellationToken.None);
        });
    }

    [Test]
    public async Task DependsOn_WorksOnNonGenericBindingAndGenericBinding()
    {
        var order = new List<string>();
        var dep = new TrackingItem();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            Binding nonGeneric = b.Bind<Foo>()
                .FromMethod(_ =>
                {
                    order.Add("foo");
                    return new Foo();
                });
            nonGeneric.DependsOn(d => d.ConstructorDependency<TrackingItem>());

            b.Bind<Derived>()
                .FromMethod(_ =>
                {
                    order.Add("derived");
                    return new Derived();
                })
                .DependsOn(d => d.ConstructorDependency<Foo>());

            b.Bind<TrackingItem>()
                .FromMethod(_ =>
                {
                    order.Add("tracking");
                    return dep;
                });
        }).Build(CancellationToken.None);

        Assert.That(container.Resolve<TrackingItem>(), Is.SameAs(dep));
        Assert.That(order, Is.EqualTo(new[] { "tracking", "foo", "derived" }));
    }

    [Test]
    public async Task FromInstance_WithDelegateInstances_ResolvesWithoutInvoking()
    {
        int calls = 0;
        Action action = () => calls++;
        FromDelegate<Foo> syncFactory = _ =>
        {
            calls++;
            return new Foo();
        };
        FromAsyncDelegate<Foo> asyncFactory = (_, _) =>
        {
            calls++;
            return Task.FromResult(new Foo());
        };

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Action>().FromInstance(action);
            b.Bind<FromDelegate<Foo>>().FromInstance(syncFactory);
            b.Bind<FromAsyncDelegate<Foo>>().FromInstance(asyncFactory);
        }).Build(CancellationToken.None);

        Assert.That(container.Resolve<Action>(), Is.SameAs(action));
        Assert.That(container.Resolve<FromDelegate<Foo>>(), Is.SameAs(syncFactory));
        Assert.That(container.Resolve<FromAsyncDelegate<Foo>>(), Is.SameAs(asyncFactory));
        Assert.That(calls, Is.EqualTo(0));
    }

    [Test]
    public async Task OverwritingFromInstanceSyncAsync_UpdatesResolutionHelpersAndResolveInstance()
    {
        var first = new TrackingItem();
        var second = new TrackingItem();
        FromDelegate<TrackingItem> syncDelegate = _ => second;
        FromAsyncDelegate<TrackingItem> asyncDelegate = (_, _) => Task.FromResult(second);

        var bindings = new DiContainerBindings();
        var bindingA = bindings.Bind<TrackingItem>().FromInstance(first);
        Assert.That(bindings.ResolveInstance<TrackingItem>(), Is.SameAs(first));
        Assert.That(bindingA.GetFromDelegateNullable(), Is.Null);
        Assert.That(bindingA.GetFromAsyncDelegateNullable(), Is.Null);

        bindingA.FromMethod(syncDelegate);
        Assert.That(bindings.TryResolveInstance<TrackingItem>(out _), Is.False);
        Assert.That(bindingA.GetFromDelegateNullable(), Is.SameAs(syncDelegate));
        Assert.That(bindingA.GetFromAsyncDelegateNullable(), Is.Null);

        bindingA.FromMethodAsync(asyncDelegate);
        Assert.That(bindings.TryResolveInstance<TrackingItem>(out _), Is.False);
        Assert.That(bindingA.GetFromDelegateNullable(), Is.Null);
        Assert.That(bindingA.GetFromAsyncDelegateNullable(), Is.SameAs(asyncDelegate));

        var bindingObjSync = bindings.Bind<object>().FromMethod(_ => new object());
        Assert.That(bindings.TryResolveInstance<object>(out _), Is.False);
        bindingObjSync.FromMethodAsync((_, _) => Task.FromResult(new object()));
        Assert.That(bindings.TryResolveInstance<object>(out _), Is.False);

        var third = new TrackingItem();
        bindingA.FromInstance(third);
        Assert.That(bindings.ResolveInstance<TrackingItem>(), Is.SameAs(third));
        Assert.That(bindingA.GetFromDelegateNullable(), Is.Null);
        Assert.That(bindingA.GetFromAsyncDelegateNullable(), Is.Null);

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(container.Resolve<TrackingItem>(), Is.SameAs(third));
    }

    [Test]
    public async Task FromMethod_Covariance_AndGetFromAsyncDelegateNullableAfterBuild()
    {
        FromDelegate<Derived> derivedFactory = _ => new Derived();
        FromAsyncDelegate<Foo> asyncFactory = (_, _) => Task.FromResult(new Foo());
        var bindings = new DiContainerBindings();

        var baseBinding = bindings.Bind<IBase>().FromMethod(derivedFactory);
        Assert.That(baseBinding.GetFromDelegateNullable(), Is.SameAs(derivedFactory));

        var fooBinding = bindings.Bind<Foo>().FromMethodAsync(asyncFactory);
        Assert.That(fooBinding.GetFromAsyncDelegateNullable(), Is.SameAs(asyncFactory));

        await using var container = await bindings.Build(CancellationToken.None);
        Assert.That(container.Resolve<IBase>(), Is.TypeOf<Derived>());
        Assert.That(container.Resolve<Foo>(), Is.Not.Null);
        Assert.That(fooBinding.GetFromAsyncDelegateNullable(), Is.SameAs(asyncFactory));
    }

    [Test]
    public async Task FromMethodAsync_CompletedAndAsyncAndNullAndFaultedAndCanceled()
    {
        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IBase>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return new Derived();
            });
            b.Bind<string>().FromMethodAsync((_, _) => Task.FromResult("completed"));
        }).Build(CancellationToken.None))
        {
            Assert.That(container.Resolve<IBase>(), Is.TypeOf<Derived>());
            Assert.That(container.Resolve<string>(), Is.EqualTo("completed"));
        }

        var nullEx = Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromMethodAsync((_, _) => Task.FromResult<string>(null!));
            }).Build(CancellationToken.None);
        });
        Assert.That(nullEx!.Message, Is.EqualTo($"Could not create object for Binding with Concrete type {typeof(string)}"));

        var expected = new CustomException();
        var faultedEx = Assert.ThrowsAsync<CustomException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromMethodAsync((_, _) => Task.FromException<string>(expected));
            }).Build(CancellationToken.None);
        });
        Assert.That(faultedEx, Is.SameAs(expected));

        using var canceledCts = new CancellationTokenSource();
        canceledCts.Cancel();
        Assert.ThrowsAsync<TaskCanceledException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromMethodAsync((_, _) => Task.FromCanceled<string>(canceledCts.Token));
            }).Build(CancellationToken.None);
        });
    }

    [Test]
    public async Task InitializeAsync_CompletedAndFaultedAndCanceled()
    {
        var item = new TrackingItem();
        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<TrackingItem>()
                .FromInstance(item)
                .Initialize(o => o.Initialize())
                .InitializeAsync((o, ct) => o.InitializeAsync(ct))
                .Dispose(o => o.DoDispose())
                .DisposeAsync(o => o.DoDisposeAsync());
        }).Build(CancellationToken.None))
        {
            Assert.That(item.Events, Is.EqualTo(new[] { "init", "init_async" }));
        }
        Assert.That(item.Events, Is.EqualTo(new[] { "init", "init_async", "dispose_async", "dispose" }));

        var expected = new CustomException();
        var faultedEx = Assert.ThrowsAsync<CustomException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<TrackingItem>()
                    .FromInstance(new TrackingItem())
                    .InitializeAsync((_, _) => Task.FromException(expected));
            }).Build(CancellationToken.None);
        });
        Assert.That(faultedEx, Is.SameAs(expected));

        using var canceledCts = new CancellationTokenSource();
        canceledCts.Cancel();
        Assert.ThrowsAsync<TaskCanceledException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<TrackingItem>()
                    .FromInstance(new TrackingItem())
                    .InitializeAsync((_, _) => Task.FromCanceled(canceledCts.Token));
            }).Build(CancellationToken.None);
        });
    }

    private static Binding<Foo> BindWithStaticCallbacks(DiContainerBindings bindings)
    {
        return bindings.Bind<Foo>()
            .FromMethod(static _ => new Foo())
            .Inject(static (_, _) => { })
            .Initialize(static _ => { });
    }

    [Test]
    public async Task Binding_HasExpectedReferenceLayout_ZeroWrapperAllocationsForCallbacks()
    {
        var warmupBindings = new DiContainerBindings(bindingsCapacity: 4);
        BindWithStaticCallbacks(warmupBindings);
        await using var _ = await warmupBindings.Build(CancellationToken.None);

        var bindings = new DiContainerBindings(bindingsCapacity: 4);
        long before = GC.GetAllocatedBytesForCurrentThread();
        var binding = BindWithStaticCallbacks(bindings);
        long after = GC.GetAllocatedBytesForCurrentThread();

        // Only Binding<Foo> (64 bytes on x64): zero closure or wrapper delegate allocations
        Assert.That(binding, Is.Not.Null);
        Assert.That(after - before, Is.EqualTo(64));
    }

    [Test]
    public async Task ExtraBindingData_FromInstanceAndDependsOn_BothOrders()
    {
        var order = new List<string>();
        var dep = new TrackingItem();
        var first = new Foo();
        var second = new Derived();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Foo>()
                .FromInstance(first)
                .DependsOn(d => d.ConstructorDependency<TrackingItem>())
                .Inject((_, _) => order.Add("foo"));

            b.Bind<Derived>()
                .DependsOn(d => d.ConstructorDependency<Foo>())
                .FromInstance(second)
                .Inject((_, _) => order.Add("derived"));

            b.Bind<TrackingItem>()
                .FromMethod(_ =>
                {
                    order.Add("tracking_create");
                    return dep;
                });
        }).Build(CancellationToken.None);

        Assert.That(container.Resolve<Foo>(), Is.SameAs(first));
        Assert.That(container.Resolve<Derived>(), Is.SameAs(second));
        Assert.That(container.Resolve<TrackingItem>(), Is.SameAs(dep));
        Assert.That(order, Is.EqualTo(new[] { "tracking_create", "foo", "derived" }));
    }

    [Test]
    public async Task ExtraBindingData_FromMethodAsyncAndDependsOn_BothOrders()
    {
        var order = new List<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Foo>()
                .FromMethodAsync(async (c, _) =>
                {
                    await Task.Yield();
                    Assert.That(c.Resolve<TrackingItem>(), Is.Not.Null);
                    order.Add("foo");
                    return new Foo();
                })
                .DependsOn(d => d.ConstructorDependency<TrackingItem>());

            b.Bind<Derived>()
                .DependsOn(d => d.ConstructorDependency<Foo>())
                .FromMethodAsync(async (c, _) =>
                {
                    await Task.Yield();
                    Assert.That(c.Resolve<Foo>(), Is.Not.Null);
                    order.Add("derived");
                    return new Derived();
                });

            b.Bind<TrackingItem>()
                .FromMethod(_ =>
                {
                    order.Add("tracking");
                    return new TrackingItem();
                });
        }).Build(CancellationToken.None);

        Assert.That(order, Is.EqualTo(new[] { "tracking", "foo", "derived" }));
    }

    [Test]
    public async Task ExtraBindingData_BoundActionDependencyResolver_IsNotInvokedAsDependencies()
    {
        int calls = 0;
        Action<IDependencyResolver> action = _ => calls++;

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Action<IDependencyResolver>>().FromInstance(action);
        }).Build(CancellationToken.None);

        Assert.That(container.Resolve<Action<IDependencyResolver>>(), Is.SameAs(action));
        Assert.That(calls, Is.EqualTo(0));
    }

    [Test]
    public async Task ExtraBindingData_DisposeWithDependsOn_AndOverwriteAsyncWithSyncPreservesDependsOn()
    {
        var item = new TrackingItem();
        var events = new List<string>();

        await using (var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<TrackingItem>()
                .FromInstance(item)
                .Dispose(o => o.DoDispose())
                .DependsOn(d => d.ConstructorDependency<Foo>());

            b.Bind<Foo>()
                .FromMethodAsync((_, _) => Task.FromException<Foo>(new InvalidOperationException("should be replaced")))
                .DependsOn(d => d.ConstructorDependency<Derived>())
                .FromMethod(c =>
                {
                    Assert.That(c.Resolve<Derived>(), Is.Not.Null);
                    events.Add("foo_sync");
                    return new Foo();
                });

            b.Bind<Derived>()
                .FromMethod(_ =>
                {
                    events.Add("derived");
                    return new Derived();
                });
        }).Build(CancellationToken.None))
        {
            Assert.That(events, Is.EqualTo(new[] { "derived", "foo_sync" }));
            Assert.That(container.Resolve<TrackingItem>(), Is.SameAs(item));
        }

        Assert.That(item.Events, Is.EqualTo(new[] { "dispose" }));
    }

    [Test]
    public void ExtraBindingData_ResolvingUncreatedFromInstanceOrAsync_ThrowsCouldNotResolveElement()
    {
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<Foo>().FromMethod(c =>
                {
                    _ = c.Resolve<TrackingItem>();
                    return new Foo();
                });
                b.Bind<TrackingItem>().FromInstance(new TrackingItem());
            }).Build(CancellationToken.None);
        });

        Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await new DiContainerBindings().Install(b =>
            {
                b.Bind<Foo>().FromMethod(c =>
                {
                    _ = c.Resolve<TrackingItem>();
                    return new Foo();
                });
                b.Bind<TrackingItem>().FromMethodAsync((_, _) => Task.FromResult(new TrackingItem()));
            }).Build(CancellationToken.None);
        });
    }
}
