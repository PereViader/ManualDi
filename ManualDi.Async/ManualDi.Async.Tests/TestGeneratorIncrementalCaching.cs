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
        return RunIncremental(generator, [initialCode], 0, updatedCode, languageVersion);
    }

    private static (string generated1, string generated2, GeneratorRunResult runResult) RunIncremental(
        IIncrementalGenerator generator,
        string[] initialCodes,
        int replaceIndex,
        string updatedCode,
        LanguageVersion? languageVersion = null)
    {
        var parseOptions = languageVersion.HasValue
            ? CSharpParseOptions.Default.WithLanguageVersion(languageVersion.Value)
            : CSharpParseOptions.Default;

        var trees1 = initialCodes
            .Select((code, index) => CSharpSyntaxTree.ParseText(
                SourceText.From(code, Encoding.UTF8),
                parseOptions,
                path: $"Source{index}.cs"))
            .ToArray();

        var compilation1 = CSharpCompilation.Create(
            "AssemblyName",
            trees1,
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
        var generated1 = string.Join("\n", driver.GetRunResult().GeneratedTrees.Select(t => t.ToString()));

        var tree2 = trees1[replaceIndex].WithChangedText(SourceText.From(updatedCode, Encoding.UTF8));
        var compilation2 = compilation1.ReplaceSyntaxTree(trees1[replaceIndex], tree2);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation2, out var outputCompilation2, out var genDiag2);
        Assert.That(genDiag2, Is.Empty);
        Assert.That(outputCompilation2.GetDiagnostics(), Is.Empty);
        var generated2 = string.Join("\n", driver.GetRunResult().GeneratedTrees.Select(t => t.ToString()));

        var runResult = driver.GetRunResult().Results[0];

        return (generated1, generated2, runResult);
    }

    private static (string? reg1, string? reg2, string generated1, string generated2, GeneratorRunResult runResult) RunInjectableIncremental(
        IIncrementalGenerator generator,
        string[] initialSources,
        string[] updatedSources)
    {
        var initialTrees = initialSources
            .Select((s, i) => CSharpSyntaxTree.ParseText(SourceText.From(s, Encoding.UTF8), path: $"Source{i}.cs"))
            .ToArray();
        var compilation1 = CSharpCompilation.Create(
            "AssemblyName",
            initialTrees,
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                .WithNullableContextOptions(NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [generator.AsSourceGenerator()],
            driverOptions: new GeneratorDriverOptions(default, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation1, out var outputCompilation1, out var genDiag1);
        Assert.That(genDiag1, Is.Empty);
        Assert.That(outputCompilation1.GetDiagnostics(), Is.Empty);

        var compilation2 = compilation1;
        var commonCount = Math.Min(initialTrees.Length, updatedSources.Length);
        for (int i = 0; i < commonCount; i++)
        {
            if (initialSources[i] != updatedSources[i])
            {
                var updatedTree = CSharpSyntaxTree.ParseText(SourceText.From(updatedSources[i], Encoding.UTF8), path: $"Source{i}.cs");
                compilation2 = compilation2.ReplaceSyntaxTree(initialTrees[i], updatedTree);
            }
        }

        if (updatedSources.Length > initialTrees.Length)
        {
            var addedTrees = updatedSources
                .Skip(initialTrees.Length)
                .Select((s, idx) => CSharpSyntaxTree.ParseText(SourceText.From(s, Encoding.UTF8), path: $"Source{initialTrees.Length + idx}.cs"));
            compilation2 = compilation2.AddSyntaxTrees(addedTrees);
        }
        else if (updatedSources.Length < initialTrees.Length)
        {
            compilation2 = compilation2.RemoveSyntaxTrees(initialTrees.Skip(updatedSources.Length));
        }

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation2, out var outputCompilation2, out var genDiag2);
        Assert.That(genDiag2, Is.Empty);
        Assert.That(outputCompilation2.GetDiagnostics(), Is.Empty);

        var reg1 = outputCompilation1.SyntaxTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("ManualDi_Injection_Registration.g.cs", StringComparison.Ordinal))
            ?.ToString();
        var reg2 = outputCompilation2.SyntaxTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("ManualDi_Injection_Registration.g.cs", StringComparison.Ordinal))
            ?.ToString();

        var generated1 = string.Join("\n", outputCompilation1.SyntaxTrees.Skip(initialTrees.Length).Select(t => t.ToString()));
        var generated2 = string.Join("\n", outputCompilation2.SyntaxTrees.Skip(updatedSources.Length).Select(t => t.ToString()));
        var runResult = driver.GetRunResult().Results[0];

        return (reg1, reg2, generated1, generated2, runResult);
    }

    private static List<IncrementalStepRunReason> GetOutputReasons(GeneratorRunResult runResult)
    {
        return runResult.TrackedOutputSteps.Values
            .SelectMany(steps => steps)
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason)
            .ToList();
    }

    private static List<IncrementalStepRunReason> GetRegistrationOutputReasons(GeneratorRunResult runResult)
    {
        return runResult.TrackedOutputSteps.Values
            .SelectMany(steps => steps)
            .Where(step => step.Inputs.Length == 1 && step.Inputs[0].Source.Inputs.Length == 2)
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason)
            .ToList();
    }

    private static List<IncrementalStepRunReason> GetInjectorOutputReasons(GeneratorRunResult runResult)
    {
        return runResult.TrackedOutputSteps.Values
            .SelectMany(steps => steps)
            .Where(step => step.Inputs.Length == 1 && step.Inputs[0].Source.Inputs.Length == 1)
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason)
            .ToList();
    }

    private static List<IncrementalStepRunReason> GetStepReasons(GeneratorRunResult runResult)
    {
        return runResult.TrackedSteps.Values
            .SelectMany(steps => steps)
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason)
            .ToList();
    }

    private static void AssertCachedUnchanged(string gen1, string gen2, GeneratorRunResult runResult, bool expectUnchangedStep = true)
    {
        Assert.That(gen2, Is.EqualTo(gen1));

        var outputReasons = GetOutputReasons(runResult);
        Assert.That(outputReasons, Is.Not.Empty);
        Assert.That(outputReasons, Is.All.EqualTo(IncrementalStepRunReason.Cached));

        var stepReasons = GetStepReasons(runResult);
        Assert.That(stepReasons, Is.Not.Empty);
        if (expectUnchangedStep)
        {
            Assert.That(stepReasons, Has.Some.EqualTo(IncrementalStepRunReason.Unchanged));
        }
        Assert.That(stepReasons, Has.Some.EqualTo(IncrementalStepRunReason.Cached));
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

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiSourceGenerator(), initial, updated);

        AssertCachedUnchanged(gen1, gen2, runResult);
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

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiInjectableSourceGenerator(), initial, updated);

        AssertCachedUnchanged(gen1, gen2, runResult);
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

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiSourceGenerator(), initial, updated);

        AssertCachedUnchanged(gen1, gen2, runResult);
    }

    [Test]
    public void ManualDiSourceGenerator_CyclicDependencyToggled_Regenerates()
    {
        const string withoutCyclic = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public class Service
                {
                    public void Inject(Dep dep) { }
                }
            }
            """;

        const string withCyclic = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public class Service
                {
                    public void Inject([CyclicDependency] Dep dep) { }
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), withoutCyclic, withCyclic);
        Assert.That(gen1, Does.Contain("d.ConstructorDependency<global::TestNs.Dep>();"));
        Assert.That(gen2, Does.Contain("d.InjectionDependency<global::TestNs.Dep>();"));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), withCyclic, withoutCyclic);
        Assert.That(gen3, Does.Contain("d.InjectionDependency<global::TestNs.Dep>();"));
        Assert.That(gen4, Does.Contain("d.ConstructorDependency<global::TestNs.Dep>();"));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_MultiFile_UnrelatedFileEdited_RemainsCached()
    {
        const string serviceFile = """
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

        const string helperV1 = """
            namespace TestNs
            {
                public class Helper
                {
                    public int Compute() => 1;
                }
            }
            """;

        const string helperV2 = """
            namespace TestNs
            {
                public class Helper
                {
                    public int Compute() => 2;
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(
            new ManualDiSourceGenerator(),
            [serviceFile, helperV1],
            replaceIndex: 1,
            helperV2);

        AssertCachedUnchanged(gen1, gen2, runResult, expectUnchangedStep: false);
        Assert.That(GetStepReasons(runResult), Has.Some.EqualTo(IncrementalStepRunReason.Cached));
    }

    [Test]
    public void ManualDiSourceGenerator_MultiFile_OnlyEditedServiceRegenerates_UntouchedServiceRemainsCached()
    {
        const string serviceA = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepA { }

                [ManualDi]
                public class ServiceA
                {
                    public ServiceA(DepA depA) { }
                }
            }
            """;

        const string serviceBV1 = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepB { }
                public class DepC { }

                [ManualDi]
                public class ServiceB
                {
                    public ServiceB(DepB depB) { }
                }
            }
            """;

        const string serviceBV2 = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepB { }
                public class DepC { }

                [ManualDi]
                public class ServiceB
                {
                    public ServiceB(DepB depB, DepC depC) { }
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(
            new ManualDiSourceGenerator(),
            [serviceA, serviceBV1],
            replaceIndex: 1,
            serviceBV2);

        Assert.That(gen1, Does.Contain("ServiceA_Extensions"));
        Assert.That(gen1, Does.Not.Contain("DepC"));
        Assert.That(gen2, Does.Contain("ServiceA_Extensions"));
        Assert.That(gen2, Does.Contain("DepC"));

        var outputReasons = GetOutputReasons(runResult);
        Assert.That(outputReasons, Has.Count.EqualTo(2));
        Assert.That(outputReasons, Has.One.EqualTo(IncrementalStepRunReason.Cached));
        Assert.That(outputReasons, Has.One.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_MultiFile_UnrelatedFileEdited_RemainsCached()
    {
        const string injectableFile = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class InjectableService
                {
                    public void Inject() { }
                }
            }
            """;

        const string helperV1 = """
            namespace TestNs
            {
                public class Helper
                {
                    public int Compute() => 1;
                }
            }
            """;

        const string helperV2 = """
            namespace TestNs
            {
                public class Helper
                {
                    public int Compute() => 2;
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(
            new ManualDiInjectableSourceGenerator(),
            [injectableFile, helperV1],
            replaceIndex: 1,
            helperV2);

        AssertCachedUnchanged(gen1, gen2, runResult);
        Assert.That(GetOutputReasons(runResult), Has.Count.EqualTo(2)); // injector + registration
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_MultiFile_OnlyEditedInjectableRegenerates_UntouchedRemainsCached()
    {
        const string injectableA = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepA { }

                [ManualDiInjectable]
                public class InjectableA
                {
                    public void Inject(DepA depA) { }
                }
            }
            """;

        const string injectableBV1 = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepB { }
                public class DepC { }

                [ManualDiInjectable]
                public class InjectableB
                {
                    public void Inject(DepB depB) { }
                }
            }
            """;

        const string injectableBV2 = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepB { }
                public class DepC { }

                [ManualDiInjectable]
                public class InjectableB
                {
                    public void Inject(DepB depB, DepC depC) { }
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(
            new ManualDiInjectableSourceGenerator(),
            [injectableA, injectableBV1],
            replaceIndex: 1,
            injectableBV2);

        Assert.That(gen1, Does.Contain("InjectableA_Injector"));
        Assert.That(gen1, Does.Not.Contain("DepC"));
        Assert.That(gen2, Does.Contain("InjectableA_Injector"));
        Assert.That(gen2, Does.Contain("DepC"));

        var outputReasons = GetOutputReasons(runResult);
        Assert.That(outputReasons, Has.Count.EqualTo(3)); // InjectableA + InjectableB + Registration
        Assert.That(outputReasons.Count(r => r == IncrementalStepRunReason.Cached), Is.EqualTo(2)); // InjectableA + Registration
        Assert.That(outputReasons.Count(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New), Is.EqualTo(1)); // InjectableB
    }

    [Test]
    public void ManualDiSourceGenerator_LifecycleAndClassModifiers_Toggled_Regenerates()
    {
        const string initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public class Service
                {
                    public Service(Dep dep) { }
                }
            }
            """;

        const string withModifiers = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using ManualDi.Async;
            namespace TestNs
            {
                public class Dep { }

                [Obsolete]
                [ManualDi]
                public sealed class Service : IAsyncDisposable
                {
                    public Service(Dep? dep) { }
                    public void Initialize() { }
                    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), initial, withModifiers);
        Assert.That(gen1, Does.Contain(".SkipDisposable()"));
        Assert.That(gen1, Does.Contain("DefaultImpl"));
        Assert.That(gen1, Does.Not.Contain(".Initialize()"));
        Assert.That(gen1, Does.Not.Contain(".InitializeAsync("));
        Assert.That(gen2, Does.Not.Contain(".SkipDisposable()"));
        Assert.That(gen2, Does.Not.Contain("DefaultImpl"));
        Assert.That(gen2, Does.Contain(".Initialize()"));
        Assert.That(gen2, Does.Contain(".InitializeAsync(ct)"));
        Assert.That(gen2, Does.Contain("c.ResolveNullable<global::TestNs.Dep>()"));
        Assert.That(gen2, Does.Contain("[global::System.Obsolete]"));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_AttributeAddedAndRemoved_TracksNewAndRemoved()
    {
        const string withoutAttr = """
            namespace TestNs
            {
                public class Service
                {
                    public void Inject() { }
                }
            }
            """;

        const string withAttr = """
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

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), withoutAttr, withAttr);
        Assert.That(gen1, Is.Empty);
        Assert.That(gen2, Does.Contain("Service_Extensions"));
        Assert.That(GetOutputReasons(runResult1), Has.Some.EqualTo(IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), withAttr, withoutAttr);
        Assert.That(gen3, Does.Contain("Service_Extensions"));
        Assert.That(gen4, Is.Empty);
        Assert.That(GetOutputReasons(runResult2), Has.Some.EqualTo(IncrementalStepRunReason.Removed));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_ParametersBaseAndAbstractToggled_Regenerates()
    {
        const string initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                public struct KeyA { }
                public class Dep { }

                public class BaseService
                {
                    public void Inject(Dep dep) { }
                }

                [ManualDiInjectable]
                public class ChildService : BaseService
                {
                    public new void Inject(Dep dep) { }
                }
            }
            """;

        const string updated = """
            using ManualDi.Async;
            namespace TestNs
            {
                public struct KeyA { }
                public class Dep { }

                [ManualDiInjectable]
                public class BaseService
                {
                    public void Inject(Dep dep) { }
                }

                [ManualDiInjectable]
                public abstract class ChildService : BaseService
                {
                    public new void Inject([Keyed(typeof(KeyA))] Dep? dep) { }
                }
            }
            """;

        var (gen1, gen2, runResult) = RunIncremental(new ManualDiInjectableSourceGenerator(), initial, updated);
        Assert.That(gen1, Does.Contain("typeof(global::TestNs.ChildService)"));
        Assert.That(gen1, Does.Not.Contain("ResolveKeyedNullable"));
        Assert.That(gen2, Does.Contain("typeof(global::TestNs.BaseService)"));
        Assert.That(gen2, Does.Not.Contain("typeof(global::TestNs.ChildService)"));
        Assert.That(gen2, Does.Contain("ManualDi_TestNs_BaseService_Injector.Inject(target, container);"));
        Assert.That(gen2, Does.Contain("container.ResolveKeyedNullable<global::TestNs.Dep, global::TestNs.KeyA>()"));
        Assert.That(GetOutputReasons(runResult), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_AttributeAddedAndRemoved_TracksNewAndRemoved()
    {
        const string withoutAttr = """
            namespace TestNs
            {
                public class Service
                {
                    public void Inject() { }
                }
            }
            """;

        const string withAttr = """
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

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiInjectableSourceGenerator(), withoutAttr, withAttr);
        Assert.That(gen1, Is.Empty);
        Assert.That(gen2, Does.Contain("Service_Injector"));
        Assert.That(gen2, Does.Contain("ManualDi_Injection_Registration"));
        Assert.That(GetOutputReasons(runResult1), Has.All.EqualTo(IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiInjectableSourceGenerator(), withAttr, withoutAttr);
        Assert.That(gen3, Does.Contain("Service_Injector"));
        Assert.That(gen4, Is.Empty);
        Assert.That(GetOutputReasons(runResult2), Has.Some.EqualTo(IncrementalStepRunReason.Removed));
    }
    [Test]
    public void ManualDiInjectableSourceGenerator_InjectParameterEdit_RegistrationRemainsCached()
    {
        const string initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepA { }
                public class DepB { }

                [ManualDiInjectable]
                public class ServiceA
                {
                    public void Inject(DepA dep) { }
                }

                [ManualDiInjectable]
                public class ServiceB
                {
                    public void Inject(DepA dep) { }
                }
            }
            """;

        const string updated = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepA { }
                public class DepB { }

                [ManualDiInjectable]
                public class ServiceA
                {
                    public void Inject(DepB dep) { }
                }

                [ManualDiInjectable]
                public class ServiceB
                {
                    public void Inject(DepA dep) { }
                }
            }
            """;

        var (reg1, reg2, gen1, gen2, runResult) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [initial],
            [updated]);

        Assert.That(gen1, Does.Contain("container.Resolve<global::TestNs.DepA>()"));
        Assert.That(gen2, Does.Contain("container.Resolve<global::TestNs.DepB>()"));
        Assert.That(reg1, Is.Not.Null);
        Assert.That(reg2, Is.EqualTo(reg1));
        var injectorReasons = GetInjectorOutputReasons(runResult);
        Assert.That(injectorReasons, Has.Some.EqualTo(IncrementalStepRunReason.Cached));
        Assert.That(injectorReasons, Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
        Assert.That(GetRegistrationOutputReasons(runResult), Is.EqualTo(new[] { IncrementalStepRunReason.Cached }));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_AbstractClassEditAddRemove_RegistrationRemainsCached()
    {
        const string initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepA { }
                public class DepB { }

                [ManualDiInjectable]
                public abstract class AbstractBase
                {
                    public void Inject(DepA dep) { }
                }

                [ManualDiInjectable]
                public class Service : AbstractBase { }
            }
            """;

        const string updatedWithEditAndAdd = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepA { }
                public class DepB { }

                [ManualDiInjectable]
                public abstract class AbstractBase
                {
                    public void Inject(DepB dep) { }
                }

                [ManualDiInjectable]
                public abstract class AbstractBase2
                {
                    public void Inject(DepA dep) { }
                }

                [ManualDiInjectable]
                public class Service : AbstractBase { }
            }
            """;

        var (reg1, reg2, _, gen2, runResult1) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [initial],
            [updatedWithEditAndAdd]);

        Assert.That(reg1, Is.Not.Null);
        Assert.That(reg1, Does.Not.Contain("AbstractBase"));
        Assert.That(reg2, Is.EqualTo(reg1));
        Assert.That(gen2, Does.Contain("ManualDi_TestNs_AbstractBase2_Injector"));
        Assert.That(gen2, Does.Contain("container.Resolve<global::TestNs.DepB>()"));
        Assert.That(GetRegistrationOutputReasons(runResult1), Is.EqualTo(new[] { IncrementalStepRunReason.Cached }));

        var (_, reg3, _, _, runResult2) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [updatedWithEditAndAdd],
            [initial]);

        Assert.That(reg3, Is.EqualTo(reg1));
        Assert.That(GetRegistrationOutputReasons(runResult2), Is.EqualTo(new[] { IncrementalStepRunReason.Cached }));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_OpenGenericAndNestedGenericEdit_RegistrationRemainsCached()
    {
        const string initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepA { }

                [ManualDiInjectable]
                public class Service { }

                [ManualDiInjectable]
                public class GenericService<T> where T : class
                {
                    public void Inject(T value) { }
                }

                public class Outer<T> where T : class
                {
                    [ManualDiInjectable]
                    public class Inner
                    {
                        public void Inject(T value) { }
                    }
                }
            }
            """;

        const string updated = """
            using ManualDi.Async;
            namespace TestNs
            {
                public class DepA { }

                [ManualDiInjectable]
                public class Service { }

                [ManualDiInjectable]
                public class GenericService<T> where T : class
                {
                    public void Inject(T value, DepA dep) { }
                }

                public class Outer<T> where T : class
                {
                    [ManualDiInjectable]
                    public class Inner
                    {
                        public void Inject(T value, DepA dep) { }
                    }
                }

                [ManualDiInjectable]
                public class AnotherGeneric<T> where T : class
                {
                    public void Inject(DepA dep) { }
                }
            }
            """;

        var (reg1, reg2, _, gen2, runResult) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [initial],
            [updated]);

        Assert.That(reg1, Is.Not.Null);
        Assert.That(reg1, Does.Not.Contain("GenericService"));
        Assert.That(reg1, Does.Not.Contain("Inner"));
        Assert.That(reg2, Is.EqualTo(reg1));
        Assert.That(gen2, Does.Contain("ManualDi_TestNs_AnotherGeneric_T_Injector"));
        Assert.That(GetRegistrationOutputReasons(runResult), Is.EqualTo(new[] { IncrementalStepRunReason.Cached }));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_ReorderingDeclarationsAndFiles_IsDeterministicAndCached()
    {
        const string file0Initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class ServiceZ { }

                [ManualDiInjectable]
                public class ServiceM { }
            }
            """;

        const string file1Initial = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class ServiceA { }
            }
            """;

        const string file0Reordered = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class ServiceA { }
            }
            """;

        const string file1Reordered = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class ServiceM { }

                [ManualDiInjectable]
                public class ServiceZ { }
            }
            """;

        var (reg1, reg2, _, _, runResult) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [file0Initial, file1Initial],
            [file0Reordered, file1Reordered]);

        Assert.That(reg1, Is.Not.Null);
        var idxA = reg1!.IndexOf("typeof(global::TestNs.ServiceA)", StringComparison.Ordinal);
        var idxM = reg1.IndexOf("typeof(global::TestNs.ServiceM)", StringComparison.Ordinal);
        var idxZ = reg1.IndexOf("typeof(global::TestNs.ServiceZ)", StringComparison.Ordinal);
        Assert.That(idxA, Is.GreaterThan(0));
        Assert.That(idxM, Is.GreaterThan(idxA));
        Assert.That(idxZ, Is.GreaterThan(idxM));
        Assert.That(reg2, Is.EqualTo(reg1));
        Assert.That(GetRegistrationOutputReasons(runResult), Is.EqualTo(new[] { IncrementalStepRunReason.Cached }));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_AbstractOrOpenGenericToggledToConcrete_RegeneratesRegistration()
    {
        const string withAbstract = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class Service { }

                [ManualDiInjectable]
                public abstract class ToggleType { }
            }
            """;

        const string withConcrete = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class Service { }

                [ManualDiInjectable]
                public class ToggleType { }
            }
            """;

        const string withOpenGeneric = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public class Service { }

                [ManualDiInjectable]
                public class ToggleType<T> { }
            }
            """;

        var (reg1, reg2, _, _, runResult1) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [withAbstract],
            [withConcrete]);

        Assert.That(reg1, Does.Not.Contain("ToggleType"));
        Assert.That(reg2, Does.Contain("typeof(global::TestNs.ToggleType)"));
        Assert.That(GetRegistrationOutputReasons(runResult1), Has.Exactly(1).Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (reg3, reg4, _, _, runResult2) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [withConcrete],
            [withAbstract]);

        Assert.That(reg3, Does.Contain("typeof(global::TestNs.ToggleType)"));
        Assert.That(reg4, Does.Not.Contain("ToggleType"));
        Assert.That(GetRegistrationOutputReasons(runResult2), Has.Exactly(1).Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (reg5, reg6, _, _, runResult3) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [withOpenGeneric],
            [withConcrete]);

        Assert.That(reg5, Does.Not.Contain("ToggleType"));
        Assert.That(reg6, Does.Contain("typeof(global::TestNs.ToggleType)"));
        Assert.That(GetRegistrationOutputReasons(runResult3), Has.Exactly(1).Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (reg7, reg8, _, _, runResult4) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [withConcrete],
            [withOpenGeneric]);

        Assert.That(reg7, Does.Contain("typeof(global::TestNs.ToggleType)"));
        Assert.That(reg8, Does.Not.Contain("ToggleType"));
        Assert.That(GetRegistrationOutputReasons(runResult4), Has.Exactly(1).Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_AccessibilityAndObsoleteEdits_RegistrationRemainsCached()
    {
        const string initial = """
            #pragma warning disable CS0612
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

        const string updated = """
            #pragma warning disable CS0612
            using ManualDi.Async;
            namespace TestNs
            {
                [System.Obsolete]
                [ManualDiInjectable]
                internal class Service
                {
                    public void Inject() { }
                }
            }
            """;

        var (reg1, reg2, gen1, gen2, runResult) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [initial],
            [updated]);

        Assert.That(gen1, Does.Contain("public static void Inject("));
        Assert.That(gen2, Does.Contain("[global::System.Obsolete]"));
        Assert.That(gen2, Does.Contain("internal static void Inject("));
        Assert.That(reg1, Is.Not.Null);
        Assert.That(reg2, Is.EqualTo(reg1));
        Assert.That(GetInjectorOutputReasons(runResult), Has.Exactly(1).Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
        Assert.That(GetRegistrationOutputReasons(runResult), Is.EqualTo(new[] { IncrementalStepRunReason.Cached }));
    }

    [Test]
    public void ManualDiInjectableSourceGenerator_LastConcreteClassRemoved_RemovesRegistration_AndAbstractOnlyRemainsCached()
    {
        const string concrete = """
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

        const string abstractOnly = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public abstract class Service
                {
                    public void Inject() { }
                }
            }
            """;

        const string abstractOnlyEdited = """
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDiInjectable]
                public abstract class Service
                {
                    public void Inject(string s) { }
                }
            }
            """;

        var (reg1, reg2, _, _, runResult1) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [concrete],
            [abstractOnly]);

        Assert.That(reg1, Is.Not.Null);
        Assert.That(reg2, Is.Null);
        Assert.That(GetRegistrationOutputReasons(runResult1), Has.Exactly(1).Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (reg3, reg4, _, _, runResult2) = RunInjectableIncremental(
            new ManualDiInjectableSourceGenerator(),
            [abstractOnly],
            [abstractOnlyEdited]);

        Assert.That(reg3, Is.Null);
        Assert.That(reg4, Is.Null);
        Assert.That(GetRegistrationOutputReasons(runResult2), Is.EqualTo(new[] { IncrementalStepRunReason.Cached }));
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
    public void Generators_ClassVisibilityAndObsoleteToggled_Regenerates()
    {
        const string publicClean = """
            #pragma warning disable CS0612
            using ManualDi.Async;
            namespace TestNs
            {
                [ManualDi]
                [ManualDiInjectable]
                public class Service
                {
                    public void Inject() { }
                }
            }
            """;

        const string internalObsolete = """
            #pragma warning disable CS0612
            using ManualDi.Async;
            namespace TestNs
            {
                [global::System.Obsolete]
                [ManualDi]
                [ManualDiInjectable]
                internal class Service
                {
                    public void Inject() { }
                }
            }
            """;

        var (diGen1, diGen2, diRun) = RunIncremental(new ManualDiSourceGenerator(), publicClean, internalObsolete);
        Assert.That(diGen1, Does.Contain("public static class ManualDi_TestNs_Service_Extensions"));
        Assert.That(diGen1, Does.Not.Contain("[global::System.Obsolete]"));
        Assert.That(diGen2, Does.Contain("internal static class ManualDi_TestNs_Service_Extensions"));
        Assert.That(diGen2, Does.Contain("[global::System.Obsolete]"));
        Assert.That(GetOutputReasons(diRun), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (injGen1, injGen2, injRun) = RunIncremental(new ManualDiInjectableSourceGenerator(), publicClean, internalObsolete);
        Assert.That(injGen1, Does.Contain("public static class ManualDi_TestNs_Service_Injector"));
        Assert.That(injGen1, Does.Not.Contain("[global::System.Obsolete]"));
        Assert.That(injGen2, Does.Contain("internal static class ManualDi_TestNs_Service_Injector"));
        Assert.That(injGen2, Does.Contain("[global::System.Obsolete]"));
        Assert.That(GetOutputReasons(injRun), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
    }

    [Test]
    public void ManualDiSourceGenerator_KeyedCollectionAttributeAddedChangedRemoved_Regenerates()
    {
        const string unkeyed = """
            using System.Collections.Generic;
            using ManualDi.Async;
            namespace TestNs
            {
                public struct KeyA { }
                public struct KeyB { }
                public interface IDep { }

                [ManualDi]
                public class Service
                {
                    public Service(IReadOnlyList<IDep> deps) { }
                }
            }
            """;

        const string keyedA = """
            using System.Collections.Generic;
            using ManualDi.Async;
            namespace TestNs
            {
                public struct KeyA { }
                public struct KeyB { }
                public interface IDep { }

                [ManualDi]
                public class Service
                {
                    public Service([Keyed(typeof(KeyA))] IReadOnlyList<IDep> deps) { }
                }
            }
            """;

        const string keyedB = """
            using System.Collections.Generic;
            using ManualDi.Async;
            namespace TestNs
            {
                public struct KeyA { }
                public struct KeyB { }
                public interface IDep { }

                [ManualDi]
                public class Service
                {
                    public Service([Keyed(typeof(KeyB))] IReadOnlyList<IDep> deps) { }
                }
            }
            """;

        var (gen1, gen2, runResult1) = RunIncremental(new ManualDiSourceGenerator(), unkeyed, keyedA);
        Assert.That(gen1, Does.Contain("c.ResolveAll<global::TestNs.IDep>()"));
        Assert.That(gen2, Does.Contain("c.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyA>()"));
        Assert.That(gen2, Does.Contain("d.AllConstructorDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyA>>();"));
        Assert.That(GetOutputReasons(runResult1), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (gen3, gen4, runResult2) = RunIncremental(new ManualDiSourceGenerator(), keyedA, keyedB);
        Assert.That(gen3, Does.Contain("KeyA"));
        Assert.That(gen4, Does.Contain("c.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyB>()"));
        Assert.That(gen4, Does.Contain("d.AllConstructorDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyB>>();"));
        Assert.That(GetOutputReasons(runResult2), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));

        var (_, gen5, runResult3) = RunIncremental(new ManualDiSourceGenerator(), keyedB, unkeyed);
        Assert.That(gen5, Does.Contain("c.ResolveAll<global::TestNs.IDep>()"));
        Assert.That(gen5, Does.Contain("d.AllConstructorDependency<global::TestNs.IDep>();"));
        Assert.That(GetOutputReasons(runResult3), Has.Some.Matches<IncrementalStepRunReason>(r => r is IncrementalStepRunReason.Modified or IncrementalStepRunReason.New));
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
