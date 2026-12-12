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

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string code)
    {
        var compilation = CSharpCompilation.Create(
            "AssemblyName",
            [CSharpSyntaxTree.ParseText(SourceText.From(code, Encoding.UTF8))],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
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
}
