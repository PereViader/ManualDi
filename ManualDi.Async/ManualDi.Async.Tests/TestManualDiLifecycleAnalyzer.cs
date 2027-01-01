using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ManualDi.Async.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

[TestFixture]
public class TestManualDiLifecycleAnalyzer
{
    private static readonly List<MetadataReference> References = CreateReferences();

    private static List<MetadataReference> CreateReferences()
    {
        var references = AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("ManualDi.Async.Tests.dll"))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .ToList();

        references.Add(MetadataReference.CreateFromFile(typeof(IDiContainer).Assembly.Location));
        return references;
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string code,
        LanguageVersion? languageVersion = null,
        bool allowUnsafe = false)
    {
        var parseOptions = languageVersion.HasValue
            ? CSharpParseOptions.Default.WithLanguageVersion(languageVersion.Value)
            : CSharpParseOptions.Default;

        var compilation = CSharpCompilation.Create(
            "AssemblyName",
            [CSharpSyntaxTree.ParseText(SourceText.From(code, Encoding.UTF8), parseOptions)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: allowUnsafe)
                .WithNullableContextOptions(NullableContextOptions.Enable));

        var compilationWithAnalyzers = compilation.WithAnalyzers(
            ImmutableArray.Create<DiagnosticAnalyzer>(new ManualDiLifecycleAnalyzer()));

        return await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync();
    }

    [Test]
    public async Task Analyzer_VirtualAbstractOverrideManualDiMethods_ReportsMdi001AndGeneratorSkipsEmission()
    {
        const string code = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public abstract class AbstractBase
                {
                    public abstract void Inject(Dep dep);
                    public abstract void Initialize();
                    public abstract Task InitializeAsync(CancellationToken ct);
                }

                [ManualDi]
                public class VirtualBase
                {
                    public virtual void Inject(Dep dep) { }
                    public virtual void Initialize() { }
                    public virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDi]
                public class OverrideDerived : VirtualBase
                {
                    public override void Inject(Dep dep) { }
                    public override void Initialize() { }
                    public override Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDi]
                public sealed class SealedOverrideDerived : OverrideDerived
                {
                    public sealed override void Inject(Dep dep) { }
                    public sealed override void Initialize() { }
                    public sealed override Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDi]
                public class InternalVirtualAndNewVirtual : VirtualBase
                {
                    internal virtual void Inject() { }
                    public new virtual void Initialize() { }
                    public new virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }
            }
            """;

        var analyzerDiagnostics = await AnalyzeAsync(code);
        var mdi001 = analyzerDiagnostics.Where(d => d.Id == "MDI001").ToList();
        Assert.That(mdi001, Has.Count.EqualTo(15));
        Assert.That(mdi001, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Error));
        Assert.That(mdi001, Is.All.Matches<Diagnostic>(d => d.Location != Location.None));

        var (generatedCode, compilationDiagnostics) = GeneratorTestHelper.Generate(code);
        Assert.That(compilationDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        foreach (var generated in generatedCode)
        {
            Assert.That(generated, Does.Not.Contain(".Inject("));
            Assert.That(generated, Does.Not.Contain(".Initialize("));
            Assert.That(generated, Does.Not.Contain(".InitializeAsync("));
        }
    }

    [Test]
    public async Task Analyzer_VirtualAbstractOverrideInjectable_ReportsMdi001AndGeneratorSkipsEmission()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                [ManualDiInjectable]
                public abstract class AbstractInjectable
                {
                    public abstract void Inject(Dep dep);
                }

                [ManualDiInjectable]
                public class VirtualInjectable
                {
                    public virtual void Inject(Dep dep) { }
                }

                [ManualDiInjectable]
                public class OverrideInjectable : VirtualInjectable
                {
                    public override void Inject(Dep dep) { }
                }

                [ManualDiInjectable]
                public sealed class SealedOverrideInjectable : OverrideInjectable
                {
                    public sealed override void Inject(Dep dep) { }
                }
            }
            """;

        var analyzerDiagnostics = await AnalyzeAsync(code);
        var mdi001 = analyzerDiagnostics.Where(d => d.Id == "MDI001").ToList();
        Assert.That(mdi001, Has.Count.EqualTo(4));
        Assert.That(mdi001, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Error));

        var (generatedCode, compilationDiagnostics) = GeneratorTestHelper.GenerateInjectable(code);
        Assert.That(compilationDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        foreach (var generated in generatedCode)
        {
            Assert.That(generated, Does.Not.Contain("target.Inject("));
        }
    }

    [Test]
    public async Task Analyzer_BothAttributesOnSameClass_ReportsMdi001OncePerMethod()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class DepA { }
                public class DepB { }

                [ManualDi]
                [ManualDiInjectable]
                public class NonVirtualFirst
                {
                    public void Inject(DepA a) { }
                    public virtual void Inject(DepB b) { }
                }

                [ManualDi]
                [ManualDiInjectable]
                public class VirtualFirst
                {
                    public virtual void Inject(DepB b) { }
                    public void Inject(DepA a) { }
                }
            }
            """;

        var analyzerDiagnostics = await AnalyzeAsync(code);
        Assert.That(analyzerDiagnostics.Where(d => d.Id == "MDI001").Count(), Is.EqualTo(2));

        var (diCode, diDiag) = GeneratorTestHelper.Generate(code);
        Assert.That(diDiag.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        foreach (var generated in diCode)
        {
            Assert.That(generated, Does.Contain("c.Resolve<global::TestNs.DepA>()"));
            Assert.That(generated, Does.Not.Contain("DepB"));
        }

        var (injCode, injDiag) = GeneratorTestHelper.GenerateInjectable(code);
        Assert.That(injDiag.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        foreach (var generated in injCode.Where(x => !x.Contains("ManualDi_Injection_Registration")))
        {
            Assert.That(generated, Does.Contain("container.Resolve<global::TestNs.DepA>()"));
            Assert.That(generated, Does.Not.Contain("DepB"));
        }
    }

    [Test]
    public async Task Analyzer_AllowedNonVirtualInterfaceNewAndProtectedVirtual_NoDiagnostics()
    {
        const string code = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                public interface ILifecycle
                {
                    void Inject(Dep dep);
                    void Initialize();
                    Task InitializeAsync(CancellationToken ct);
                }

                [ManualDi]
                [ManualDiInjectable]
                public class InterfaceImpl : ILifecycle
                {
                    public void Inject(Dep dep) { }
                    public void Initialize() { }
                    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDi]
                [ManualDiInjectable]
                public class BaseNonVirtual
                {
                    public void Inject(Dep dep) { }
                    public void Initialize() { }
                    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDi]
                [ManualDiInjectable]
                public class DerivedHidingWithNew : BaseNonVirtual
                {
                    public new void Inject(Dep dep) { }
                    public new void Initialize() { }
                    public new Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDi]
                [ManualDiInjectable]
                public class ProtectedVirtualOnly
                {
                    protected virtual void Inject(Dep dep) { }
                    protected virtual void Initialize() { }
                    protected virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDiInjectable]
                public class InjectableWithVirtualInitialize
                {
                    public void Inject(Dep dep) { }
                    public virtual void Initialize() { }
                    public virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                public class UnattributedVirtual
                {
                    public virtual void Inject(Dep dep) { }
                    public virtual void Initialize() { }
                    public virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }
            }
            """;

        var analyzerDiagnostics = await AnalyzeAsync(code);
        Assert.That(analyzerDiagnostics, Is.Empty);

        var (diCode, diDiag) = GeneratorTestHelper.Generate(code);
        Assert.That(diDiag, Is.Empty);
        var ifaceDi = diCode.Single(x => x.Contains("class ManualDi_TestNs_InterfaceImpl_Extensions"));
        Assert.That(ifaceDi, Does.Contain(".Inject("));
        Assert.That(ifaceDi, Does.Contain(".Initialize("));
        Assert.That(ifaceDi, Does.Contain(".InitializeAsync("));

        var (injCode, injDiag) = GeneratorTestHelper.GenerateInjectable(code);
        Assert.That(injDiag, Is.Empty);
        var ifaceInj = injCode.Single(x => x.Contains("class ManualDi_TestNs_InterfaceImpl_Injector"));
        Assert.That(ifaceInj, Does.Contain("target.Inject("));
    }

    [Test]
    public void Generator_VirtualToNonVirtual_IncrementalRegenerates()
    {
        const string virtualCode = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public virtual void Inject() { }
                    public virtual void Initialize() { }
                    public virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }
            }
            """;

        const string nonVirtualCode = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public void Inject() { }
                    public void Initialize() { }
                    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }
            }
            """;

        var tree1 = CSharpSyntaxTree.ParseText(SourceText.From(virtualCode, Encoding.UTF8));
        var compilation1 = CSharpCompilation.Create(
            "AssemblyName",
            [tree1],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithNullableContextOptions(NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new ManualDiSourceGenerator().AsSourceGenerator()],
            driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation1, out var output1, out var genDiag1);
        Assert.That(genDiag1, Is.Empty);
        var gen1 = string.Join("\n", output1.SyntaxTrees.Skip(1).Select(t => t.ToString()));
        Assert.That(gen1, Does.Not.Contain(".Inject("));
        Assert.That(gen1, Does.Not.Contain(".Initialize("));
        Assert.That(gen1, Does.Not.Contain(".InitializeAsync("));

        var tree2 = CSharpSyntaxTree.ParseText(SourceText.From(nonVirtualCode, Encoding.UTF8));
        var compilation2 = compilation1.ReplaceSyntaxTree(tree1, tree2);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation2, out var output2, out var genDiag2);
        Assert.That(genDiag2, Is.Empty);
        Assert.That(output2.GetDiagnostics(), Is.Empty);
        var gen2 = string.Join("\n", output2.SyntaxTrees.Skip(1).Select(t => t.ToString()));
        Assert.That(gen2, Does.Contain("to.Inject("));
        Assert.That(gen2, Does.Contain(").Initialize()"));
        Assert.That(gen2, Does.Contain(").InitializeAsync(ct)"));

        var reasons = driver.GetRunResult().Results[0].TrackedOutputSteps.Values
            .SelectMany(steps => steps)
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason)
            .ToList();
        Assert.That(reasons, Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void SupportedDiagnostics_ContainsExpectedMdiDescriptors()
    {
        var analyzer = new ManualDiLifecycleAnalyzer();
        var ids = analyzer.SupportedDiagnostics.Select(d => d.Id).ToList();
        Assert.That(ids, Is.EqualTo(new[]
        {
            "MDI001", "MDI002", "MDI003", "MDI004", "MDI005",
            "MDI006", "MDI007", "MDI008", "MDI009", "MDI010"
        }));
    }

    [Test]
    public async Task Analyzer_StaticAttributedAndPartialStaticClasses_ReportsMdi002AndGeneratorsSkipEmission()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                [ManualDi]
                public static class StaticDi { }

                [ManualDiInjectable]
                internal static class StaticInjectable { }

                [ManualDi]
                [ManualDiInjectable]
                public static class StaticBoth { }

                [ManualDi]
                [ManualDiInjectable]
                public partial class PartialStatic { }

                public static partial class PartialStatic { }
            }
            """;

        var diagnostics = await AnalyzeAsync(code);
        var mdi002 = diagnostics.Where(d => d.Id == "MDI002").ToList();
        Assert.That(mdi002, Has.Count.EqualTo(4));
        Assert.That(mdi002, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Warning));
        Assert.That(diagnostics.Where(d => d.Id != "MDI002"), Is.Empty);

        var (diCode, diDiag) = GeneratorTestHelper.Generate(code);
        Assert.That(diDiag.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        Assert.That(diCode, Is.Empty);

        var (injCode, injDiag) = GeneratorTestHelper.GenerateInjectable(code);
        Assert.That(injDiag.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        Assert.That(injCode, Is.Empty);
    }

    [Test]
    public async Task Analyzer_InaccessibleAttributedClasses_ReportsMdi003OncePerType()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Outer
                {
                    [ManualDi]
                    private class PrivateDi { }

                    [ManualDiInjectable]
                    protected class ProtectedInjectable { }

                    [ManualDi]
                    [ManualDiInjectable]
                    private protected class PrivateProtectedBoth { }

                    private class PrivateMiddle
                    {
                        [ManualDi]
                        [ManualDiInjectable]
                        public class PublicLeaf { }
                    }

                    protected class ProtectedMiddle
                    {
                        [ManualDi]
                        public class PublicInProtected { }
                    }

                    private protected class PrivateProtectedMiddle
                    {
                        [ManualDi]
                        public class PublicInPrivateProtected { }
                    }
                }

                public partial class PartialInaccessibleContainer
                {
                    [ManualDi]
                    partial class PartialPrivate { }

                    private partial class PartialPrivate { }
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code);
        var mdi003 = diagnostics.Where(d => d.Id == "MDI003").ToList();
        Assert.That(mdi003, Has.Count.EqualTo(7));
        Assert.That(mdi003, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Warning));
        Assert.That(diagnostics.Where(d => d.Id != "MDI003"), Is.Empty);
    }

    [Test]
    public async Task Analyzer_SkippedLifecycleMethods_ReportsMdi004()
    {
        const string code = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public class BadManualDiMethods
                {
                    private void Inject(Dep dep) { }
                    public static void Inject(string s) { }
                    public void Inject<T>(T value) { }
                    public async Task Inject(Dep dep, CancellationToken ct) { await Task.Yield(); }
                    public ValueTask Inject(object o) => default;
                    public int Inject() => 0;

                    private void Initialize() { }
                    public static void Initialize(int unused) { }
                    public void Initialize<T>() { }
                    public Task Initialize(string x) => Task.CompletedTask;
                    public void Initialize(Dep dep) { }

                    private Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                    public static Task InitializeAsync(CancellationToken ct, int _) => Task.CompletedTask;
                    public Task InitializeAsync<T>(CancellationToken ct) => Task.CompletedTask;
                    public void InitializeAsync(CancellationToken ct) { }
                    public ValueTask InitializeAsync(CancellationToken ct, string _) => default;
                    public Task InitializeAsync() => Task.CompletedTask;
                    public Task InitializeAsync(ref CancellationToken ct) => Task.CompletedTask;
                    public Task InitializeAsync(out CancellationToken ct) { ct = default; return Task.CompletedTask; }
                }

                [ManualDiInjectable]
                public class BadInjectableMethods
                {
                    private void Inject(Dep dep) { }
                    public static void Inject(string s) { }
                    public void Inject<T>(T value) { }
                    public Task Inject(Dep dep, CancellationToken ct) => Task.CompletedTask;
                    public int Inject() => 0;

                    // Non-Inject methods on [ManualDiInjectable]-only classes are allowed without diagnostics
                    private void Initialize() { }
                    public Task InitializeAsync() => Task.CompletedTask;
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code);
        var mdi004 = diagnostics.Where(d => d.Id == "MDI004").ToList();
        Assert.That(mdi004, Has.Count.EqualTo(24));
        Assert.That(mdi004, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Warning));
        Assert.That(diagnostics.Where(d => d.Id != "MDI004"), Is.Empty);
    }

    [Test]
    public async Task Analyzer_AmbiguousConstructors_ReportsMdi005ForIgnoredConstructorsOnly()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class DepA { }
                public class DepB { }

                [ManualDi]
                public class TwoPublicCtors
                {
                    public TwoPublicCtors(DepA a) { }
                    public TwoPublicCtors(DepB b) { }
                }

                [ManualDi]
                public class InternalBeforePublicCtor
                {
                    internal InternalBeforePublicCtor(DepA a) { }
                    public InternalBeforePublicCtor(DepB b) { }
                }

                [ManualDi]
                public class InternalAndProtectedInternalCtors
                {
                    internal InternalAndProtectedInternalCtors(DepA a) { }
                    protected internal InternalAndProtectedInternalCtors(DepB b) { }
                }

                [ManualDi]
                public class TwoInternalCtors
                {
                    internal TwoInternalCtors(DepA a) { }
                    internal TwoInternalCtors(DepB b) { }
                }

                // Allowed cases:
                [ManualDi]
                public class PublicAndPrivateCtor
                {
                    public PublicAndPrivateCtor(DepA a) { }
                    private PublicAndPrivateCtor() { }
                }

                [ManualDi]
                public abstract class AbstractMultipleCtors
                {
                    protected AbstractMultipleCtors(DepA a) { }
                    public AbstractMultipleCtors(DepB b) { }
                    internal AbstractMultipleCtors() { }
                }

                [ManualDiInjectable]
                public class InjectableMultipleCtors
                {
                    public InjectableMultipleCtors(DepA a) { }
                    public InjectableMultipleCtors(DepB b) { }
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code);
        var mdi005 = diagnostics.Where(d => d.Id == "MDI005").ToList();
        Assert.That(mdi005, Has.Count.EqualTo(4));
        Assert.That(mdi005, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Warning));
        Assert.That(diagnostics.Where(d => d.Id != "MDI005"), Is.Empty);
    }

    [Test]
    public async Task Analyzer_MultipleInjectMethods_ReportsMdi006ForIgnoredOverloadsOnly()
    {
        const string code = """
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public class DepA { }
                public class DepB { }

                [ManualDi]
                public class BaseService
                {
                    public void Inject(DepA a) { }
                }

                [ManualDi]
                public class DerivedService : BaseService
                {
                    public void Inject(DepB b) { }
                }

                [ManualDi]
                [ManualDiInjectable]
                public class TwoPublicInjects
                {
                    public void Inject(DepA a) { }
                    public void Inject(DepB b) { }
                }

                [ManualDi]
                public class InternalAndPublicInject
                {
                    internal void Inject(DepA a) { }
                    public void Inject(DepB b) { }
                }

                [ManualDiInjectable]
                public class TwoInternalInjects
                {
                    internal void Inject(DepA a) { }
                    internal void Inject(DepB b) { }
                }

                [ManualDi]
                public class ValidAndSkippedInject
                {
                    public void Inject(DepA a) { }
                    private void Inject() { }
                    public Task Inject(DepB b) => Task.CompletedTask;
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code);
        var mdi006 = diagnostics.Where(d => d.Id == "MDI006").ToList();
        Assert.That(mdi006, Has.Count.EqualTo(3));
        Assert.That(mdi006, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Warning));

        var mdi004 = diagnostics.Where(d => d.Id == "MDI004").ToList();
        Assert.That(mdi004, Has.Count.EqualTo(2));
        Assert.That(diagnostics.Where(d => d.Id is not ("MDI004" or "MDI006")), Is.Empty);
    }

    [Test]
    public async Task Analyzer_InvalidKeyedPlacementAndKeyType_ReportsMdi007AndMdi008()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Diagnostics.CodeAnalysis;
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public struct KeyA { }
                public struct GenericKey<T> { }
                public enum KeyEnum { One }
                public class RefKey { }
                public interface IKeyInterface { }
                public class Dep { }

                [ManualDi]
                public unsafe class InvalidMemberKeyed
                {
                    [Keyed(typeof(KeyA))]
                    public Dep? NonRequiredProp { get; set; }

                    [Keyed(typeof(KeyA))]
                    public Dep? NonRequiredField;

                    [Keyed(typeof(KeyA))]
                    public required Dep PrivateSetterProp { get; private set; }

                    [Keyed(typeof(KeyA))]
                    public required readonly Dep ReadonlyRequiredField;

                    [Keyed(typeof(KeyA))]
                    public required int* PointerProp { get; init; }

                    [Keyed(typeof(KeyA))]
                    public required IDiContainer ContainerProp { get; init; }

                    [Keyed(typeof(KeyA))]
                    public required CancellationToken CtProp { get; init; }

                    [SetsRequiredMembers]
                    public InvalidMemberKeyed()
                    {
                        PrivateSetterProp = new Dep();
                        ReadonlyRequiredField = new Dep();
                        PointerProp = null;
                        ContainerProp = null!;
                        CtProp = default;
                    }
                }

                public sealed class SealedNonAttributedWithRequired
                {
                    [Keyed(typeof(KeyA))]
                    public required Dep Prop { get; init; }
                }

                [ManualDi]
                public sealed class SealedSetsRequiredMembers
                {
                    [Keyed(typeof(KeyA))]
                    public required Dep Prop { get; init; }

                    [SetsRequiredMembers]
                    public SealedSetsRequiredMembers()
                    {
                        Prop = new Dep();
                    }
                }

                public class NonAttributedCtorKeyed
                {
                    public NonAttributedCtorKeyed([Keyed(typeof(KeyA))] Dep dep) { }
                }

                [ManualDiInjectable]
                public class InjectableCtorKeyed
                {
                    public InjectableCtorKeyed([Keyed(typeof(KeyA))] Dep dep) { }
                }

                [ManualDi]
                public abstract class AbstractCtorKeyed
                {
                    protected AbstractCtorKeyed([Keyed(typeof(KeyA))] Dep dep) { }
                }

                [ManualDi]
                public class InvalidParamKeyed
                {
                    public InvalidParamKeyed(
                        [Keyed(typeof(KeyA))] out Dep outDep,
                        [Keyed(typeof(KeyA))] IDiContainer container,
                        [Keyed(typeof(KeyA))] CancellationToken ct)
                    {
                        outDep = new Dep();
                    }

                    public void Inject(
                        [Keyed(typeof(KeyA))] out Dep outDep,
                        [Keyed(typeof(KeyA))] IDiContainer container,
                        [Keyed(typeof(KeyA))] CancellationToken ct)
                    {
                        outDep = new Dep();
                    }

                    public void Initialize([Keyed(typeof(KeyA))] Dep dep) { }
                    public Task InitializeAsync([Keyed(typeof(KeyA))] CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDi]
                public class InvalidKeyTypes<TUnconstrained, TStruct, TUnmanaged>
                    where TStruct : struct
                    where TUnmanaged : unmanaged
                {
                    public InvalidKeyTypes(
                        [Keyed(typeof(RefKey))] Dep a,
                        [Keyed(typeof(IKeyInterface))] Dep b,
                        [Keyed(typeof(int?))] Dep c,
                        [Keyed(typeof(KeyA?))] Dep d,
                        [Keyed(typeof(void))] Dep e,
                        [Keyed(typeof(GenericKey<>))] Dep f,
                        [Keyed(null!)] Dep g,
                        [Keyed(typeof(TUnconstrained))] Dep h,
                        [Keyed(typeof(KeyEnum))] Dep validEnum,
                        [Keyed(typeof(GenericKey<int>))] Dep validClosedGeneric,
                        [Keyed(typeof(TStruct))] Dep validStructParam,
                        [Keyed(typeof(TUnmanaged))] Dep validUnmanagedParam)
                    {
                    }
                }

                public static class ReflectionInvokeWithInvalidLambdaKey
                {
                    public static void Test(IDiContainer c)
                    {
                        Action<Dep> lambda = ([Keyed(typeof(RefKey))] Dep d) => { };
                        Action<Dep> validLambda = ([Keyed(typeof(KeyA))] Dep d) => { };
                    }
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code, LanguageVersion.Preview, allowUnsafe: true);
        var mdi007 = diagnostics.Where(d => d.Id == "MDI007").ToList();
        var mdi008 = diagnostics.Where(d => d.Id == "MDI008").ToList();

        Assert.That(mdi007, Has.Count.EqualTo(20));
        Assert.That(mdi007, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Error));

        Assert.That(mdi008, Has.Count.EqualTo(9));
        Assert.That(mdi008, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Test]
    public async Task Analyzer_ValidKeyedUsagesAndReflectionTargets_NoDiagnostics()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            using ManualDi.Async;

            namespace TestNs
            {
                public struct KeyA { }
                public class Dep { }

                public class UnsealedBaseWithRequired
                {
                    [Keyed(typeof(KeyA))]
                    public required Dep BaseProp { get; init; }
                }

                [ManualDi]
                [ManualDiInjectable]
                public class ValidService : UnsealedBaseWithRequired
                {
                    [Keyed(typeof(KeyA))]
                    public required Dep DerivedField;

                    [Keyed(typeof(KeyA))]
                    public required List<Dep> KeyedListProp { get; init; }

                    public ValidService(
                        [Keyed(typeof(KeyA))] Dep a,
                        [Keyed(typeof(KeyA))] ref Dep b,
                        [Keyed(typeof(KeyA))] int[,] matrix,
                        [Keyed(typeof(KeyA))] Dep[] arr,
                        [Keyed(typeof(KeyA))] IReadOnlyList<Dep> list)
                    {
                    }

                    public void Inject(
                        [Keyed(typeof(KeyA))] Dep? a,
                        [Keyed(typeof(KeyA))] ref Dep b,
                        [Keyed(typeof(KeyA))] int[,]? matrix,
                        [Keyed(typeof(KeyA))] IEnumerable<Dep> items,
                        [Keyed(typeof(KeyA))] Dep[]? optArr)
                    {
                    }

                    public void CustomDelegateMethod([Keyed(typeof(KeyA))] Dep d) { }
                }

                public static class ReflectionHelpers
                {
                    public static void InvokeMe([Keyed(typeof(KeyA))] Dep d) { }

                    public static void Register()
                    {
                        Action<Dep> a = ([Keyed(typeof(KeyA))] Dep d) => { };
                        void Local([Keyed(typeof(KeyA))] Dep d) { }
                    }
                }

                public class Outer
                {
                    [ManualDi]
                    private class SkippedPrivateWithValidKeyed
                    {
                        [Keyed(typeof(KeyA))]
                        public required Dep Prop { get; init; }

                        public SkippedPrivateWithValidKeyed([Keyed(typeof(KeyA))] Dep dep) { }
                        public void Inject([Keyed(typeof(KeyA))] Dep dep) { }
                    }
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code, LanguageVersion.Preview);
        Assert.That(diagnostics.Where(d => d.Id != "MDI003"), Is.Empty);
        Assert.That(diagnostics.Count(d => d.Id == "MDI003"), Is.EqualTo(1));
    }

    [Test]
    public async Task Analyzer_UnresolvableRequiredMembers_ReportsMdi009()
    {
        const string code = """
            using System.Diagnostics.CodeAnalysis;
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public unsafe class PointerRequiredBase
                {
                    public required int* Ptr { get; init; }
                }

                [ManualDi]
                public class DerivedFromPointerRequired : PointerRequiredBase
                {
                }

                [ManualDi]
                public class PrivateSetterRequired
                {
                    public required Dep Prop { get; private set; }
                }

                [ManualDi]
                public class ReadonlyFieldRequired
                {
                    public required readonly Dep Field = new Dep();
                }

                // Allowed: SetsRequiredMembers and abstract classes do not skip FromConstructor unexpectedly
                [ManualDi]
                public unsafe class SetsRequiredOk
                {
                    public required int* Ptr { get; init; }

                    [SetsRequiredMembers]
                    public SetsRequiredOk() => Ptr = null;
                }

                [ManualDi]
                public abstract unsafe class AbstractWithUnresolvableRequired
                {
                    public required int* Ptr { get; init; }
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code, LanguageVersion.Preview, allowUnsafe: true);
        var mdi009 = diagnostics.Where(d => d.Id == "MDI009").ToList();
        Assert.That(mdi009, Has.Count.EqualTo(4));
        Assert.That(mdi009, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Warning));
        Assert.That(diagnostics.Where(d => d.Id != "MDI009"), Is.Empty);
    }

    [Test]
    public async Task Analyzer_InvalidCyclicDependencyPlacement_ReportsMdi010()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public class BadCyclicUsage
                {
                    public BadCyclicUsage([CyclicDependency] Dep ctorDep) { }

                    public void Inject(
                        [CyclicDependency] Dep validDep,
                        [CyclicDependency] IReadOnlyList<Dep> validList,
                        [CyclicDependency] ref Dep validRef,
                        [CyclicDependency] out Dep outDep,
                        [CyclicDependency] IDiContainer container,
                        [CyclicDependency] CancellationToken ct)
                    {
                        outDep = new Dep();
                    }

                    public Task InitializeAsync([CyclicDependency] CancellationToken ct) => Task.CompletedTask;
                    public void Helper([CyclicDependency] Dep helperDep) { }
                }

                [ManualDiInjectable]
                public class InjectableCyclicUsage
                {
                    public void Inject([CyclicDependency] Dep dep) { }
                }

                public class UnattributedCyclicUsage
                {
                    public void Inject([CyclicDependency] Dep dep) { }
                }

                [ManualDi]
                public class MultipleInjectCyclicUsage
                {
                    public void Inject(Dep dep) { }
                    internal void Inject([CyclicDependency] Dep shadowedDep) { }
                }

                public static class LambdaCyclicUsage
                {
                    public static void Test()
                    {
                        Action<Dep> a = ([CyclicDependency] Dep d) => { };
                        void Local([CyclicDependency] Dep d) { }
                    }
                }

                public class Outer
                {
                    [ManualDi]
                    private class SkippedPrivateWithValidCyclic
                    {
                        public void Inject([CyclicDependency] Dep dep) { }
                    }
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code);
        var mdi010 = diagnostics.Where(d => d.Id == "MDI010").ToList();
        Assert.That(mdi010, Has.Count.EqualTo(11));
        Assert.That(mdi010, Is.All.Matches<Diagnostic>(d => d.Severity == DiagnosticSeverity.Error));
        Assert.That(mdi010, Is.All.Matches<Diagnostic>(d => !d.GetMessage().Contains("because [CyclicDependency]")));
    }

    [Test]
    public async Task Analyzer_ReviewEdgeCases_HandledCorrectly()
    {
        const string code = """
            using System;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public struct KeyA { }
                public ref struct RefKey { }
                public class Dep { }
                public enum PlainEnum { A, B, C }
                public delegate void PlainDelegate(Dep d);
                public interface IPlainInterface { }

                // [ManualDiInjectable]-only: Initialize / InitializeAsync are NOT lifecycle methods
                [ManualDiInjectable]
                public class InjectableWithKeyedInitialize
                {
                    public void Initialize([Keyed(typeof(KeyA))] Dep dep) { }
                    public Task InitializeAsync([Keyed(typeof(KeyA))] Dep dep) => Task.CompletedTask;
                }

                // ref struct key types must emit MDI008
                public static class RefStructKeys
                {
                    public static void A([Keyed(typeof(Span<int>))] Dep d) { }
                    public static void B([Keyed(typeof(RefKey))] Dep d) { }
                }

                public record UnsealedRecordBase
                {
                    [Keyed(typeof(KeyA))]
                    public required Dep BaseProp { get; init; }
                }

                // sealed [ManualDi] with no accessible constructor cannot generate FromConstructor
                [ManualDi]
                public sealed class SealedPrivateCtorWithKeyedRequired
                {
                    private SealedPrivateCtorWithKeyedRequired() { }

                    [Keyed(typeof(KeyA))]
                    public required Dep Prop { get; init; }
                }

                // virtual Inject should report MDI001 only (no cascading MDI007/MDI010)
                [ManualDi]
                public class VirtualInjectNoCascade
                {
                    public virtual void Inject([Keyed(typeof(KeyA))] Dep a, [CyclicDependency] Dep b) { }
                }

                // Indexer parameter with [CyclicDependency] should report MDI010
                [ManualDi]
                public class IndexerCyclic
                {
                    public int this[[CyclicDependency] int index] => index;
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code, LanguageVersion.Preview);

        Assert.That(diagnostics.Count(d => d.Id == "MDI001"), Is.EqualTo(1));
        Assert.That(diagnostics.Where(d => d.Id == "MDI004"), Is.Empty);
        Assert.That(diagnostics.Where(d => d.Id == "MDI005"), Is.Empty);
        Assert.That(diagnostics.Where(d => d.Id == "MDI006"), Is.Empty);
        Assert.That(diagnostics.Count(d => d.Id == "MDI007"), Is.EqualTo(1));
        Assert.That(diagnostics.Count(d => d.Id == "MDI008"), Is.EqualTo(2));
        Assert.That(diagnostics.Where(d => d.Id == "MDI009"), Is.Empty);
        Assert.That(diagnostics.Count(d => d.Id == "MDI010"), Is.EqualTo(1));
    }

    [Test]
    public async Task Analyzer_ValidRecordTypes_EmitNoDiagnosticsAndExcludeCopyConstructors()
    {
        const string code = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public struct KeyA { }
                public class Dep { }

                [ManualDi]
                public record DiRecord { }

                [ManualDiInjectable]
                internal record InjectableRecord { }

                [ManualDi]
                [ManualDiInjectable]
                public record BothRecord { }

                [ManualDi]
                public record class ExplicitRecordClass { }

                [ManualDi]
                public record PositionalRecord([Keyed(typeof(KeyA))] Dep Dep);

                [ManualDi]
                public sealed record SealedPositionalRecord(Dep Dep);

                [ManualDi]
                public abstract record AbstractRecord
                {
                    public void Inject(Dep dep) { }
                }

                [ManualDi]
                public record DerivedRecord : AbstractRecord
                {
                    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                }

                [ManualDiInjectable]
                public partial record PartialRecord(Dep Dep);

                public partial record PartialRecord
                {
                    public string? Extra { get; init; }
                }

                [ManualDi]
                public record GenericRecord<T>(T Value) where T : class;

                public record UnattributedUnsealedBaseRecord
                {
                    [Keyed(typeof(KeyA))]
                    public required Dep BaseProp { get; init; }
                }

                [ManualDi]
                public record DerivedFromUnattributedBaseRecord : UnattributedUnsealedBaseRecord { }

                public record PlainRecord(Dep Dep);
                public record struct PlainRecordStruct(Dep Dep);
            }
            """;

        var diagnostics = await AnalyzeAsync(code, LanguageVersion.Preview);
        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task Analyzer_InvalidRecordPatterns_ReportsStandardDiagnostics()
    {
        const string code = """
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;

            namespace TestNs
            {
                public struct KeyA { }
                public class Dep { }

                [ManualDi]
                public record RecordWithInvalidLifecycle
                {
                    public RecordWithInvalidLifecycle() { }
                    public RecordWithInvalidLifecycle(Dep dep) { }
                    public virtual void Inject(Dep dep) { }
                    public void Inject() { }
                    public virtual void Initialize() { }
                    public virtual Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                    public int Initialize(int x) => x;
                }

                [ManualDi]
                public record RecordWithMultipleInjects
                {
                    public void Inject(Dep dep) { }
                    public void Inject() { }
                }

                [ManualDi]
                public record RecordWithPrimaryAndExtraCtor(Dep Dep)
                {
                    public RecordWithPrimaryAndExtraCtor() : this(new Dep()) { }
                }

                public class Outer
                {
                    [ManualDi]
                    private record PrivateNestedRecord { }
                }

                [ManualDi]
                public record RecordWithPropertyKeyed([property: Keyed(typeof(KeyA))] Dep Dep);

                public sealed record UnattributedSealedRecordWithKeyedRequired
                {
                    [Keyed(typeof(KeyA))]
                    public required Dep Prop { get; init; }
                }

                public record struct RecordStructWithKeyedRequired
                {
                    [Keyed(typeof(KeyA))]
                    public required Dep Prop { get; init; }
                }

                [ManualDi]
                public record RecordWithInvalidKeyType([Keyed(typeof(string))] Dep Dep);

                [ManualDi]
                public record RecordWithUnresolvableRequired
                {
                    public required Dep HiddenSetter { private init; get; }
                }

                [ManualDi]
                public record RecordWithCyclicCtorParam([CyclicDependency] Dep Dep);
            }
            """;

        var diagnostics = await AnalyzeAsync(code, LanguageVersion.Preview);

        Assert.That(diagnostics.Count(d => d.Id == "MDI001"), Is.EqualTo(3));
        Assert.That(diagnostics.Count(d => d.Id == "MDI003"), Is.EqualTo(1));
        Assert.That(diagnostics.Count(d => d.Id == "MDI004"), Is.EqualTo(1));
        Assert.That(diagnostics.Count(d => d.Id == "MDI005"), Is.EqualTo(2));
        Assert.That(diagnostics.Count(d => d.Id == "MDI006"), Is.EqualTo(1));
        Assert.That(diagnostics.Count(d => d.Id == "MDI007"), Is.EqualTo(3));
        Assert.That(diagnostics.Count(d => d.Id == "MDI008"), Is.EqualTo(1));
        Assert.That(diagnostics.Count(d => d.Id == "MDI009"), Is.EqualTo(1));
        Assert.That(diagnostics.Count(d => d.Id == "MDI010"), Is.EqualTo(1));
    }

    [Test]
    public async Task Analyzer_KeyedInvalidSyntaxArguments_DoesNotReportMisleadingNullMdi008()
    {
        const string code = """
            using ManualDi.Async;

            namespace TestNs
            {
                public class Dep { }

                public static class BadKeyArgs
                {
                    public static void Unresolved([Keyed(doesNotExist)] Dep a) { }
                    public static void WrongType([Keyed("notAType")] Dep b) { }
                    public static void ExplicitNull([Keyed(null)] Dep c) { }
                }
            }
            """;

        var diagnostics = await AnalyzeAsync(code);
        var mdi008 = diagnostics.Where(d => d.Id == "MDI008").ToList();

        Assert.That(mdi008, Has.Count.EqualTo(1));
        Assert.That(mdi008[0].GetMessage(), Does.Contain("'null'"));
    }
}
