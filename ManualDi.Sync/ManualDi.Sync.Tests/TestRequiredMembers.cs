using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace ManualDi.Sync.Tests;

[TestFixture]
public class TestRequiredMembers
{
    public struct PrimaryKey { }
    public interface IDep { }
    [ManualDi]
    public class DepA : IDep { }
    [ManualDi]
    public class DepB : IDep { }

    [ManualDi]
    public class RequiredMembersService(DepA ctorDep)
    {
        public required DepB InitProp { get; init; }
        public required DepB? NullableProp { get; set; }
        public required int? NullableValueField;
        [Keyed(typeof(PrimaryKey))]
        public required IDep KeyedProp { get; init; }
        public required IReadOnlyList<IDep> CollectionProp { get; init; }
        public required IDiContainer Container { get; init; }
        public required CancellationToken CancellationToken { get; init; }

        public DepA CtorDep { get; } = ctorDep;
    }

    [ManualDi]
    public class BaseWithRequired
    {
        public required DepA BaseProp { get; init; }
    }

    [ManualDi]
    public class DerivedWithRequired : BaseWithRequired
    {
        public required DepB DerivedProp { get; init; }
    }

    [ManualDi]
    public abstract class AbstractWithRequired
    {
        public required DepA BaseProp { get; init; }
        public bool Initialized { get; private set; }

        public void Initialize()
        {
            Initialized = true;
        }
    }

    public class ConcreteFromAbstract : AbstractWithRequired
    {
    }

    [Test]
    public void Runtime_FromConstructor_ResolvesRequiredPropertiesFieldsAndKeyed()
    {
        using var container = new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<DepA>().Default().FromConstructor();
                b.Bind<DepB>().Default().FromConstructor();
                b.BindKeyed<IDep, DepA, PrimaryKey>().Default().FromConstructor();
                b.Bind<IDep, DepA>().Default().FromConstructor();
                b.Bind<IDep, DepB>().Default().FromConstructor();
                b.Bind<RequiredMembersService>().Default().FromConstructor();
            })
            .Build();

        var service = container.Resolve<RequiredMembersService>();
        Assert.That(service.CtorDep, Is.Not.Null);
        Assert.That(service.InitProp, Is.Not.Null);
        Assert.That(service.NullableProp, Is.Not.Null);
        Assert.That(service.NullableValueField, Is.Null);
        Assert.That(service.KeyedProp, Is.TypeOf<DepA>());
        Assert.That(service.CollectionProp, Has.Count.EqualTo(3));
        Assert.That(service.Container, Is.SameAs(container));
        Assert.That(service.CancellationToken, Is.EqualTo(container.CancellationToken));
    }

    [Test]
    public void Runtime_DerivedFromConstructor_ResolvesInheritedRequiredMembers()
    {
        using var container = new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<DepA>().Default().FromConstructor();
                b.Bind<DepB>().Default().FromConstructor();
                b.Bind<DerivedWithRequired>().Default().FromConstructor();
            })
            .Build();

        var service = container.Resolve<DerivedWithRequired>();
        Assert.That(service.BaseProp, Is.Not.Null);
        Assert.That(service.DerivedProp, Is.Not.Null);
    }

    [Test]
    public void Runtime_AbstractWithRequiredMember_StillGeneratesDefault()
    {
        using var container = new DiContainerBindings()
            .Install(b =>
            {
                b.Bind<DepA>().Default().FromConstructor();
                b.Bind<AbstractWithRequired>()
                    .Default()
                    .FromMethod(c => new ConcreteFromAbstract { BaseProp = c.Resolve<DepA>() });
            })
            .Build();

        var service = container.Resolve<AbstractWithRequired>();
        Assert.That(service.Initialized, Is.True);
        Assert.That(service.BaseProp, Is.Not.Null);
    }

    [Test]
    public void Generator_RequiredMembers_PartialAndInheritedAndOverride_NoDiagnostics()
    {
        const string code = """
            using ManualDi.Sync;

            namespace TestNs
            {
                public class DepA { }
                public class DepB { }

                [ManualDi]
                public abstract class BaseService
                {
                    public virtual required DepA OverriddenProp { get; init; }
                    public required DepB BaseField;
                }

                [ManualDi]
                public partial class DerivedService : BaseService
                {
                    public override required DepA OverriddenProp { get; init; }
                }

                public partial class DerivedService
                {
                    public required DepB PartialProp { get; set; }
                }
            }
            """;

        var (generated, diagnostics) = GeneratorTestHelper.Generate(code, Microsoft.CodeAnalysis.CSharp.LanguageVersion.Preview);
        Assert.That(diagnostics, Is.Empty);

        var allCode = string.Join("\n", generated);
        Assert.That(allCode, Does.Contain("OverriddenProp = c.Resolve<global::TestNs.DepA>()"));
        Assert.That(allCode, Does.Contain("BaseField = c.Resolve<global::TestNs.DepB>()"));
        Assert.That(allCode, Does.Contain("PartialProp = c.Resolve<global::TestNs.DepB>()"));

        // Ensure OverriddenProp is emitted only once in DerivedService's FromConstructor
        var derivedFile = System.Linq.Enumerable.First(generated, x => x.Contains("DerivedService"));
        Assert.That(derivedFile.Split("OverriddenProp =").Length - 1, Is.EqualTo(1));
    }

    [Test]
    public void Generator_SetsRequiredMembers_GeneratesFromConstructorWithoutInitializer()
    {
        const string code = """
            using System.Diagnostics.CodeAnalysis;
            using ManualDi.Sync;

            namespace TestNs
            {
                public class Dep { }

                [ManualDi]
                public class Service
                {
                    public required Dep Prop { get; init; }

                    [SetsRequiredMembers]
                    public Service()
                    {
                        Prop = new Dep();
                    }
                }
            }
            """;

        var (generated, diagnostics) = GeneratorTestHelper.Generate(code, Microsoft.CodeAnalysis.CSharp.LanguageVersion.Preview);
        Assert.That(diagnostics, Is.Empty);

        var allCode = string.Join("\n", generated);
        Assert.That(allCode, Does.Contain("FromConstructor"));
        Assert.That(allCode, Does.Not.Contain("Prop ="));
    }

    [Test]
    public void Generator_UnresolvablePointerRequiredMember_OmitsFromConstructorButGeneratesDefault()
    {
        var references = System.AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("ManualDi.Sync.Tests.dll"))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(IDiContainer).Assembly.Location));

        var parseOptions = Microsoft.CodeAnalysis.CSharp.CSharpParseOptions.Default
            .WithLanguageVersion(Microsoft.CodeAnalysis.CSharp.LanguageVersion.Preview);

        const string code = """
            using ManualDi.Sync;

            namespace TestNs
            {
                [ManualDi]
                public unsafe class PointerRequiredBase
                {
                    public required int* Ptr { get; init; }
                    public void Initialize() { }
                }

                [ManualDi]
                public class DerivedFromPointerRequired : PointerRequiredBase
                {
                }
            }
            """;

        var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
            "AssemblyName",
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(code, parseOptions)],
            references,
            new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(
                    Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary,
                    allowUnsafe: true)
                .WithNullableContextOptions(Microsoft.CodeAnalysis.NullableContextOptions.Enable));

        var driver = Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver.Create(
            [new ManualDi.Sync.Generators.ManualDiSourceGenerator().AsSourceGenerator()],
            parseOptions: parseOptions);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiagnostics);

        Assert.That(genDiagnostics, Is.Empty);
        Assert.That(outputCompilation.GetDiagnostics(), Is.Empty);

        var generatedTrees = outputCompilation.SyntaxTrees.Skip(1).Select(t => t.ToString()).ToList();
        var baseFile = generatedTrees.First(x => x.Contains("ManualDi_TestNs_PointerRequiredBase_Extensions"));
        Assert.That(baseFile, Does.Not.Contain("FromConstructor"));
        Assert.That(baseFile, Does.Contain("DefaultImpl"));

        var derivedFile = generatedTrees.First(x => x.Contains("ManualDi_TestNs_DerivedFromPointerRequired_Extensions"));
        Assert.That(derivedFile, Does.Not.Contain("FromConstructor"));
        Assert.That(derivedFile, Does.Contain("ManualDi_TestNs_PointerRequiredBase_Extensions.DefaultImpl"));
    }
}
