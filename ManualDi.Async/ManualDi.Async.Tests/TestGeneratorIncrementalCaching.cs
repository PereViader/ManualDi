using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ManualDi.Async.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

[TestFixture]
public class TestGeneratorIncrementalCaching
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

    private static (string generated1, string generated2, GeneratorRunResult runResult) RunIncremental(
        IIncrementalGenerator generator,
        string initialCode,
        string updatedCode,
        LanguageVersion? languageVersion = null)
    {
        var parseOptions = languageVersion.HasValue
            ? CSharpParseOptions.Default.WithLanguageVersion(languageVersion.Value)
            : CSharpParseOptions.Default;

        var tree1 = CSharpSyntaxTree.ParseText(SourceText.From(initialCode, Encoding.UTF8), parseOptions);
        var compilation1 = CSharpCompilation.Create(
            "AssemblyName",
            [tree1],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithNullableContextOptions(NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [generator.AsSourceGenerator()],
            parseOptions: parseOptions,
            driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation1, out var outputCompilation1, out var genDiag1);
        Assert.That(genDiag1, Is.Empty);
        Assert.That(outputCompilation1.GetDiagnostics(), Is.Empty);

        var tree2 = CSharpSyntaxTree.ParseText(SourceText.From(updatedCode, Encoding.UTF8), parseOptions);
        var compilation2 = compilation1.ReplaceSyntaxTree(tree1, tree2);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation2, out var outputCompilation2, out var genDiag2);
        Assert.That(genDiag2, Is.Empty);
        Assert.That(outputCompilation2.GetDiagnostics(), Is.Empty);

        var generated1 = string.Join("\n", outputCompilation1.SyntaxTrees.Skip(1).Select(t => t.ToString()));
        var generated2 = string.Join("\n", outputCompilation2.SyntaxTrees.Skip(1).Select(t => t.ToString()));
        var runResult = driver.GetRunResult().Results[0];

        return (generated1, generated2, runResult);
    }

    private static List<IncrementalStepRunReason> GetOutputReasons(GeneratorRunResult runResult)
    {
        return runResult.TrackedOutputSteps.Values
            .SelectMany(steps => steps)
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason)
            .ToList();
    }

    [Test]
    public void ManualDiSourceGenerator_ConstructorVisibility_PublicToPrivate_Regenerates()
    {
        const string publicCtor = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public Service() { }
                }
            }
            """;

        const string privateCtor = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    private Service() { }
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiSourceGenerator(), publicCtor, privateCtor);

        Assert.That(gen1, Does.Contain("FromConstructor"));
        Assert.That(gen2, Does.Not.Contain("FromConstructor"));
        Assert.That(GetOutputReasons(runResult), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_ConstructorVisibility_PrivateToPublic_Regenerates()
    {
        const string privateCtor = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    private Service() { }
                }
            }
            """;

        const string publicCtor = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public Service() { }
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiSourceGenerator(), privateCtor, publicCtor);

        Assert.That(gen1, Does.Not.Contain("FromConstructor"));
        Assert.That(gen2, Does.Contain("FromConstructor"));
        Assert.That(GetOutputReasons(runResult), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_ParameterlessInject_AbsentToPresent_Regenerates()
    {
        const string withoutInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                }
            }
            """;

        const string withInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public void Inject() { }
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiSourceGenerator(), withoutInject, withInject);

        Assert.That(gen1, Does.Not.Contain(".Inject("));
        Assert.That(gen2, Does.Contain(".Inject("));
        Assert.That(gen2, Does.Contain("to.Inject("));
        Assert.That(GetOutputReasons(runResult), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_ParameterlessInject_PresentToAbsent_Regenerates()
    {
        const string withInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public void Inject() { }
                }
            }
            """;

        const string withoutInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiSourceGenerator(), withInject, withoutInject);

        Assert.That(gen1, Does.Contain(".Inject("));
        Assert.That(gen2, Does.Not.Contain(".Inject("));
        Assert.That(GetOutputReasons(runResult), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_ParameterlessInject_VisibilityToggle_Regenerates()
    {
        const string publicInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public void Inject() { }
                }
            }
            """;

        const string privateInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    private void Inject() { }
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), publicInject, privateInject);
        Assert.That(gen1, Does.Contain(".Inject("));
        Assert.That(gen2, Does.Not.Contain(".Inject("));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), privateInject, publicInject);
        Assert.That(gen3, Does.Not.Contain(".Inject("));
        Assert.That(gen4, Does.Contain(".Inject("));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_UnrelatedEdit_RemainsCached()
    {
        const string initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public void Inject() { }
                    public int Compute() => 1;
                }
            }
            """;

        const string updated = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public void Inject() { }
                    public int Compute() => 2;
                }
            }
            """;

        var (_, _, runResult) = RunIncremental(new ManualDiSourceGenerator(), initial, updated);

        var reasons = GetOutputReasons(runResult);
        Assert.That(reasons, Is.Not.Empty);
        Assert.That(reasons, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_ParameterlessInject_AbsentToPresent_And_PresentToAbsent_Regenerates()
    {
        const string withoutInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class Service
                {
                }
            }
            """;

        const string withInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class Service
                {
                    public void Inject() { }
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiInjectableSourceGenerator(), withoutInject, withInject);
        Assert.That(gen1, Does.Not.Contain("target.Inject("));
        Assert.That(gen2, Does.Contain("target.Inject("));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiInjectableSourceGenerator(), withInject, withoutInject);
        Assert.That(gen3, Does.Contain("target.Inject("));
        Assert.That(gen4, Does.Not.Contain("target.Inject("));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_ParameterlessInject_VisibilityToggle_Regenerates()
    {
        const string publicInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class Service
                {
                    public void Inject() { }
                }
            }
            """;

        const string privateInject = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class Service
                {
                    private void Inject() { }
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiInjectableSourceGenerator(), publicInject, privateInject);
        Assert.That(gen1, Does.Contain("target.Inject("));
        Assert.That(gen2, Does.Not.Contain("target.Inject("));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiInjectableSourceGenerator(), privateInject, publicInject);
        Assert.That(gen3, Does.Not.Contain("target.Inject("));
        Assert.That(gen4, Does.Contain("target.Inject("));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_UnrelatedEdit_RemainsCached()
    {
        const string initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class Service
                {
                    public void Inject() { }
                    public int Compute() => 1;
                }
            }
            """;

        const string updated = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class Service
                {
                    public void Inject() { }
                    public int Compute() => 2;
                }
            }
            """;

        var (_, _, runResult) = RunIncremental(new ManualDiInjectableSourceGenerator(), initial, updated);

        var reasons = GetOutputReasons(runResult);
        Assert.That(reasons, Is.Not.Empty);
        Assert.That(reasons, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    [Test]
    public void ManualDiSourceGenerator_RequiredMemberAdded_Regenerates()
    {
        const string initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                }
            }
            """;

        const string updated = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public class Service
                {
                    public required Dep Dep { get; init; }
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiSourceGenerator(), initial, updated, LanguageVersion.Preview);

        Assert.That(gen1, Does.Not.Contain("Dep ="));
        Assert.That(gen2, Does.Contain("Dep = c.Resolve<global::TestNs.Dep>()"));
        Assert.That(GetOutputReasons(runResult), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_KeyedAttributeAddedChangedRemoved_Regenerates()
    {
        const string unkeyed = """
            using ManualDi.Async;
            namespace TestNs
            {
                public struct KeyA { }
                public struct KeyB { }
                public interface IDep { }

                [ManualDi]
                public class Service
                {
                    public Service(IDep dep) { }
                }
            }
            """;

        const string keyedA = """
            using ManualDi.Async;
            namespace TestNs
            {
                public struct KeyA { }
                public struct KeyB { }
                public interface IDep { }

                [ManualDi]
                public class Service
                {
                    public Service([Keyed(typeof(KeyA))] IDep dep) { }
                }
            }
            """;

        const string keyedB = """
            using ManualDi.Async;
            namespace TestNs
            {
                public struct KeyA { }
                public struct KeyB { }
                public interface IDep { }

                [ManualDi]
                public class Service
                {
                    public Service([Keyed(typeof(KeyB))] IDep dep) { }
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), unkeyed, keyedA);
        Assert.That(gen1, Does.Contain("d.ConstructorDependency<global::TestNs.IDep>();"));
        Assert.That(gen2, Does.Contain("d.ConstructorDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyA>>();"));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), keyedA, keyedB);
        Assert.That(gen3, Does.Contain("KeyA"));
        Assert.That(gen4, Does.Contain("d.ConstructorDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyB>>();"));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (_, gen5, runResult3) = RunIncremental(new ManualDiSourceGenerator(), keyedB, unkeyed);
        Assert.That(gen5, Does.Contain("d.ConstructorDependency<global::TestNs.IDep>();"));
        Assert.That(GetOutputReasons(runResult3), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_GrandparentAttributeAddedAndRemoved_RegeneratesChild()
    {
        const string withoutGrandAttr = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class GrandBase
                {
                    public void Inject() { }
                }

                public class Middle : GrandBase { }

                [ManualDi]
                public class Child : Middle { }
            }
            """;

        const string withGrandAttr = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class GrandBase
                {
                    public void Inject() { }
                }

                public class Middle : GrandBase { }

                [ManualDi]
                public class Child : Middle { }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), withoutGrandAttr, withGrandAttr);
        Assert.That(gen1, Does.Not.Contain("GrandBase_Extensions.DefaultImpl"));
        Assert.That(gen2, Does.Contain("ManualDi_TestNs_GrandBase_Extensions.DefaultImpl<TDefaultImpl>(binding);"));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), withGrandAttr, withoutGrandAttr);
        Assert.That(gen3, Does.Contain("ManualDi_TestNs_GrandBase_Extensions.DefaultImpl<TDefaultImpl>(binding);"));
        Assert.That(gen4, Does.Not.Contain("GrandBase_Extensions.DefaultImpl"));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_MiddleAttributeToggled_SwitchesChildBaseTarget()
    {
        const string withoutMiddleAttr = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class GrandBase { }

                public class Middle : GrandBase { }

                [ManualDi]
                public class Child : Middle { }
            }
            """;

        const string withMiddleAttr = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class GrandBase { }

                [ManualDi]
                public class Middle : GrandBase { }

                [ManualDi]
                public class Child : Middle { }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), withoutMiddleAttr, withMiddleAttr);
        Assert.That(gen1, Does.Not.Contain("ManualDi_TestNs_Middle_Extensions.DefaultImpl"));
        Assert.That(gen2, Does.Contain("ManualDi_TestNs_Middle_Extensions.DefaultImpl<TDefaultImpl>(binding);"));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), withMiddleAttr, withoutMiddleAttr);
        Assert.That(gen3, Does.Contain("ManualDi_TestNs_Middle_Extensions.DefaultImpl<TDefaultImpl>(binding);"));
        Assert.That(gen4, Does.Not.Contain("ManualDi_TestNs_Middle_Extensions.DefaultImpl"));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_GrandparentAndMiddleUnrelatedEdit_RemainsCached()
    {
        const string initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class GrandBase
                {
                    public void Inject() { }
                    public int Compute() => 1;
                }

                public class Middle : GrandBase
                {
                    public int MiddleCompute() => 10;
                }

                [ManualDi]
                public class Child : Middle
                {
                    public void Inject(object x) { }
                }
            }
            """;

        const string updated = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class GrandBase
                {
                    public void Inject() { }
                    public int Compute() => 2;
                }

                public class Middle : GrandBase
                {
                    public int MiddleCompute() => 20;
                }

                [ManualDi]
                public class Child : Middle
                {
                    public void Inject(object x) { }
                }
            }
            """;

        var (_, _, runResult) = RunIncremental(new ManualDiSourceGenerator(), initial, updated);

        var reasons = GetOutputReasons(runResult);
        Assert.That(reasons, Is.Not.Empty);
        Assert.That(reasons, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    [Test]
    public void ManualDiSourceGenerator_NonDisposableInterfaceToggledOnClass_RemainsCached()
    {
        const string withoutInterface = """
            using ManualDi.Async;
            namespace TestNs
            {
                public interface IMarker { }

                [ManualDi]
                public class Service
                {
                    public Service() { }
                }
            }
            """;

        const string withInterface = """
            using ManualDi.Async;
            namespace TestNs
            {
                public interface IMarker { }

                [ManualDi]
                public class Service : IMarker
                {
                    public Service() { }
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), withoutInterface, withInterface);
        Assert.That(gen2, Is.EqualTo(gen1));
        var reasons1 = GetOutputReasons(runResult1);
        Assert.That(reasons1, Is.Not.Empty);
        Assert.That(reasons1, Is.All.EqualTo(IncrementalStepRunReason.Cached));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), withInterface, withoutInterface);
        Assert.That(gen4, Is.EqualTo(gen3));
        var reasons2 = GetOutputReasons(runResult2);
        Assert.That(reasons2, Is.Not.Empty);
        Assert.That(reasons2, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    [Test]
    public void ManualDiSourceGenerator_NonDisposableInterfaceToggledOnBaseDiClass_RemainsCached()
    {
        const string withoutInterface = """
            using ManualDi.Async;
            namespace TestNs
            {
                public interface IMarker { }

                [ManualDi]
                public class BaseService { }

                [ManualDi]
                public class ChildService : BaseService { }
            }
            """;

        const string withInterface = """
            using ManualDi.Async;
            namespace TestNs
            {
                public interface IMarker { }

                [ManualDi]
                public class BaseService : IMarker { }

                [ManualDi]
                public class ChildService : BaseService { }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), withoutInterface, withInterface);
        Assert.That(gen2, Is.EqualTo(gen1));
        var reasons1 = GetOutputReasons(runResult1);
        Assert.That(reasons1, Is.Not.Empty);
        Assert.That(reasons1, Is.All.EqualTo(IncrementalStepRunReason.Cached));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), withInterface, withoutInterface);
        Assert.That(gen4, Is.EqualTo(gen3));
        var reasons2 = GetOutputReasons(runResult2);
        Assert.That(reasons2, Is.Not.Empty);
        Assert.That(reasons2, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    [Test]
    public void ManualDiSourceGenerator_NonDiBaseClassInterfaceChanged_RemainsCached()
    {
        const string withoutInterface = """
            using ManualDi.Async;
            namespace TestNs
            {
                public interface IMarker { }
                public class PlainBase { }

                [ManualDi]
                public class Service : PlainBase { }
            }
            """;

        const string withInterface = """
            using ManualDi.Async;
            namespace TestNs
            {
                public interface IMarker { }
                public class PlainBase : IMarker { }

                [ManualDi]
                public class Service : PlainBase { }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiSourceGenerator(), withoutInterface, withInterface);
        Assert.That(gen2, Is.EqualTo(gen1));
        var reasons = GetOutputReasons(runResult);
        Assert.That(reasons, Is.Not.Empty);
        Assert.That(reasons, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }

    [Test]
    public void ManualDiSourceGenerator_DisposableInterfaceToggled_Regenerates()
    {
        const string nonDisposable = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public Service() { }
                    public void Dispose() { }
                }
            }
            """;

        const string disposable = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service : global::System.IDisposable
                {
                    public Service() { }
                    public void Dispose() { }
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), nonDisposable, disposable);
        Assert.That(gen1, Does.Contain(".SkipDisposable()"));
        Assert.That(gen2, Does.Not.Contain(".SkipDisposable()"));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), disposable, nonDisposable);
        Assert.That(gen3, Does.Not.Contain(".SkipDisposable()"));
        Assert.That(gen4, Does.Contain(".SkipDisposable()"));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_AsyncDisposableInterfaceToggled_Regenerates()
    {
        const string nonDisposable = """
            using System.Threading.Tasks;
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service
                {
                    public Service() { }
                    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                }
            }
            """;

        const string asyncDisposable = """
            using System.Threading.Tasks;
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                public class Service : global::System.IAsyncDisposable
                {
                    public Service() { }
                    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), nonDisposable, asyncDisposable);
        Assert.That(gen1, Does.Contain(".SkipDisposable()"));
        Assert.That(gen2, Does.Not.Contain(".SkipDisposable()"));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), asyncDisposable, nonDisposable);
        Assert.That(gen3, Does.Not.Contain(".SkipDisposable()"));
        Assert.That(gen4, Does.Contain(".SkipDisposable()"));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_NonDisposableInterfaceToggledOnClassAndBase_RemainsCached()
    {
        const string withoutInterfaces = """
            using ManualDi.Async;
            namespace TestNs
            {
                public interface IMarker { }

                [ManualDiInjectable]
                public class BaseService
                {
                    public void Inject() { }
                }

                [ManualDiInjectable]
                public class ChildService : BaseService
                {
                    public void Inject(object x) { }
                }
            }
            """;

        const string withInterfaces = """
            using ManualDi.Async;
            namespace TestNs
            {
                public interface IMarker { }

                [ManualDiInjectable]
                public class BaseService : IMarker
                {
                    public void Inject() { }
                }

                [ManualDiInjectable]
                public class ChildService : BaseService, IMarker
                {
                    public void Inject(object x) { }
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiInjectableSourceGenerator(), withoutInterfaces, withInterfaces);
        Assert.That(gen2, Is.EqualTo(gen1));
        var reasons1 = GetOutputReasons(runResult1);
        Assert.That(reasons1, Is.Not.Empty);
        Assert.That(reasons1, Is.All.EqualTo(IncrementalStepRunReason.Cached));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiInjectableSourceGenerator(), withInterfaces, withoutInterfaces);
        Assert.That(gen4, Is.EqualTo(gen3));
        var reasons2 = GetOutputReasons(runResult2);
        Assert.That(reasons2, Is.Not.Empty);
        Assert.That(reasons2, Is.All.EqualTo(IncrementalStepRunReason.Cached));
    }
}
