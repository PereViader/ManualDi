using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace ManualDi.Sync.Tests;

public class TestTypedBindingCallbacks
{
    private sealed class Foo;
    private sealed class Bar;

    private interface IBase;
    private sealed class Derived : IBase;

    private sealed class TrackingItem
    {
        public readonly List<string> Events = new();
        public void Initialize() => Events.Add("init");
        public void DoDispose() => Events.Add("dispose");
    }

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
            using ManualDi.Sync;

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
            using ManualDi.Sync;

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
            using ManualDi.Sync;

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
            using ManualDi.Sync;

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
    public void Roslyn_ContravariantDisposeDelegate_CompilesWithZeroDiagnostics(LanguageVersion languageVersion)
    {
        const string code = """
            using ManualDi.Sync;

            namespace TestNs
            {
                public interface IBase { }
                public class Derived : IBase { }

                public static class Setup
                {
                    public static void Configure(DiContainerBindings b, DisposeDelegate<IBase> disposeBase, DisposeDelegate<object> disposeObj)
                    {
                        b.Bind<Derived>()
                            .FromMethod(_ => new Derived())
                            .Dispose(disposeBase)
                            .Dispose(disposeObj);
                    }
                }
            }
            """;

        var diagnostics = CreateCompilation(code, languageVersion).GetDiagnostics();
        Assert.That(diagnostics, Is.Empty, string.Join("\n", diagnostics));
    }

    [TestCase(LanguageVersion.CSharp9)]
    [TestCase(LanguageVersion.Preview)]
    public void Roslyn_ValidTypedCallbacks_CompileWithZeroDiagnostics(LanguageVersion languageVersion)
    {
        const string code = """
            using ManualDi.Sync;

            namespace TestNs
            {
                public interface IBase { }
                public class Derived : IBase { }

                public class Foo
                {
                    public void Init() { }
                    public void Cleanup() { }
                }

                public static class Setup
                {
                    public static void Configure(DiContainerBindings b)
                    {
                        b.Bind<IBase>().FromMethod(c => new Derived());
                        b.Bind<object>().FromMethod(c => new object());
                        b.Bind<object>().FromMethod(_ => "text");
                        b.Bind<Foo>().FromMethod(c => new())
                            .Inject((o, c) => o.Init())
                            .Inject((_, _) => { })
                            .Initialize(o => o.Init())
                            .Initialize(_ => { })
                            .Dispose(o => o.Cleanup())
                            .Dispose(_ => { });
                    }
                }
            }
            """;

        var diagnostics = CreateCompilation(code, languageVersion).GetDiagnostics();
        Assert.That(diagnostics, Is.Empty, string.Join("\n", diagnostics));
    }

    [Test]
    public void NullCallbacks_AreIgnoredWithoutThrowing()
    {
        var item = new TrackingItem();

        using (var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<TrackingItem>()
                .FromInstance(item)
                .Inject(null!)
                .Initialize(null!)
                .Dispose(null!);
        }).Build())
        {
            Assert.That(container.Resolve<TrackingItem>(), Is.SameAs(item));
            Assert.That(item.Events, Is.Empty);
        }

        Assert.That(item.Events, Is.Empty);
    }

    [Test]
    public void ContravariantDisposeDelegate_ExecutesOnDerivedBinding()
    {
        var events = new List<string>();
        DisposeDelegate<IBase> disposeBase = _ => events.Add("dispose_base");
        DisposeDelegate<object> disposeObj = _ => events.Add("dispose_obj");

        using (var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<Derived>()
                .FromMethod(_ => new Derived())
                .Dispose(disposeBase)
                .Dispose(disposeObj);
        }).Build())
        {
            Assert.That(container.Resolve<Derived>(), Is.Not.Null);
        }

        Assert.That(events, Is.EqualTo(new[] { "dispose_obj", "dispose_base" }));
    }

    [Test]
    public void FromInstance_WithDelegateInstances_ResolvesWithoutInvoking()
    {
        int calls = 0;
        Action action = () => calls++;
        FromDelegate<Foo> factory = _ =>
        {
            calls++;
            return new Foo();
        };

        using var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<Action>().FromInstance(action);
            b.Bind<FromDelegate<Foo>>().FromInstance(factory);
        }).Build();

        Assert.That(container.Resolve<Action>(), Is.SameAs(action));
        Assert.That(container.Resolve<FromDelegate<Foo>>(), Is.SameAs(factory));
        Assert.That(calls, Is.EqualTo(0));
    }

    [Test]
    public void OverwritingFromInstanceAndFromMethod_UpdatesResolutionAndResolveInstance()
    {
        var first = new TrackingItem();
        var second = new TrackingItem();

        var bindings = new DiContainerBindings();
        var bindingA = bindings.Bind<TrackingItem>().FromInstance(first);
        Assert.That(bindings.ResolveInstance<TrackingItem>(), Is.SameAs(first));

        bindingA.FromMethod(_ => second);
        Assert.That(bindings.TryResolveInstance<TrackingItem>(out _), Is.False);

        var expectedObj = new object();
        bindings.Bind<object>().FromMethod(_ => expectedObj);
        Assert.That(bindings.TryResolveInstance<object>(out _), Is.False);

        var third = new TrackingItem();
        var bindingB = bindings.Bind<Foo>().FromMethod(_ => new Foo());
        var expectedFoo = new Foo();
        bindingB.FromInstance(expectedFoo);
        Assert.That(bindings.ResolveInstance<Foo>(), Is.SameAs(expectedFoo));

        bindingA.FromInstance(third);
        Assert.That(bindings.ResolveInstance<TrackingItem>(), Is.SameAs(third));

        using var container = bindings.Build();
        Assert.That(container.Resolve<TrackingItem>(), Is.SameAs(third));
        Assert.That(container.Resolve<Foo>(), Is.SameAs(expectedFoo));
        Assert.That(container.Resolve<object>(), Is.SameAs(expectedObj));
    }

    [Test]
    public void FromMethod_Subtype_AndTypedCallbacks_ExecuteProperly()
    {
        var item = new TrackingItem();
        FromDelegate<Derived> derivedFactory = _ => new Derived();

        using (var container = new DiContainerBindings().Install(b =>
        {
            b.Bind<IBase>().FromMethod(derivedFactory);
            b.Bind<TrackingItem>()
                .FromMethod(_ => item)
                .Inject((o, _) => o.Events.Add("inject"))
                .Initialize(o => o.Initialize())
                .Dispose(o => o.DoDispose());
        }).Build())
        {
            Assert.That(container.Resolve<IBase>(), Is.TypeOf<Derived>());
            Assert.That(container.Resolve<TrackingItem>().Events, Is.EqualTo(new[] { "inject", "init" }));
        }

        Assert.That(item.Events, Is.EqualTo(new[] { "inject", "init", "dispose" }));
    }

    private static Binding<Foo> BindWithStaticCallbacks(DiContainerBindings bindings)
    {
        return bindings.Bind<Foo>()
            .FromMethod(static _ => new Foo())
            .Inject(static (_, _) => { })
            .Initialize(static _ => { });
    }

    [Test]
    public void Binding_HasExpectedReferenceLayout_ZeroWrapperAllocationsForDefaultFromConstructor()
    {
        var warmupBindings = new DiContainerBindings(bindingsCapacity: 4);
        BindWithStaticCallbacks(warmupBindings);
        using var warmupContainer = warmupBindings.Build();
        _ = warmupContainer.Resolve<Foo>();

        var bindings = new DiContainerBindings(bindingsCapacity: 4);
        long before = GC.GetAllocatedBytesForCurrentThread();
        var binding = BindWithStaticCallbacks(bindings);
        long after = GC.GetAllocatedBytesForCurrentThread();

        // Only Binding<Foo> (56 bytes on x64): zero closure or wrapper delegate allocations
        Assert.That(binding, Is.Not.Null);
        Assert.That(after - before, Is.EqualTo(56));
    }
}
