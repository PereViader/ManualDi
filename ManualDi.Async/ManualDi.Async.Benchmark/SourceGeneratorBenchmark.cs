using System.Text;
using BenchmarkDotNet.Attributes;
using ManualDi.Async.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ManualDi.Async.Benchmark;

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 10)]
public class SourceGeneratorBenchmark
{
    private const int ClassCount = 200;

    private CSharpCompilation _plainCompilation = null!;
    private CSharpCompilation _deepHierarchyCompilation = null!;
    private CSharpCompilation _requiredCompilation = null!;
    private CSharpCompilation _injectableCompilation = null!;
    private CSharpCompilation _incrementalUpdatedCompilation = null!;

    private GeneratorDriver _plainDriver = null!;
    private GeneratorDriver _deepHierarchyDriver = null!;
    private GeneratorDriver _requiredDriver = null!;
    private GeneratorDriver _injectableDriver = null!;
    private GeneratorDriver _warmedIncrementalDriver = null!;

    [GlobalSetup]
    public void GlobalSetup()
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var compilationOptions = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            .WithNullableContextOptions(NullableContextOptions.Enable);

        var references = AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .ToList();
        references.Add(MetadataReference.CreateFromFile(typeof(IDiContainer).Assembly.Location));

        var metadataRef = BuildExternalHierarchyReference(references, parseOptions, compilationOptions);
        var refsWithHierarchy = new List<MetadataReference>(references) { metadataRef };

        var plainSource = BuildPlainServicesSource(computeValue: 1);
        var plainTree = CSharpSyntaxTree.ParseText(plainSource, parseOptions);
        _plainCompilation = CSharpCompilation.Create("PlainAsm", [plainTree], references, compilationOptions);

        var deepSource = BuildDeepHierarchyServicesSource();
        var deepTree = CSharpSyntaxTree.ParseText(deepSource, parseOptions);
        _deepHierarchyCompilation = CSharpCompilation.Create("DeepAsm", [deepTree], refsWithHierarchy, compilationOptions);

        var requiredSource = BuildRequiredServicesSource();
        var requiredTree = CSharpSyntaxTree.ParseText(requiredSource, parseOptions);
        _requiredCompilation = CSharpCompilation.Create("RequiredAsm", [requiredTree], references, compilationOptions);

        var injectableSource = BuildInjectableServicesSource();
        var injectableTree = CSharpSyntaxTree.ParseText(injectableSource, parseOptions);
        _injectableCompilation = CSharpCompilation.Create("InjectableAsm", [injectableTree], references, compilationOptions);

        var updatedSource = BuildPlainServicesSource(computeValue: 2);
        var updatedTree = CSharpSyntaxTree.ParseText(updatedSource, parseOptions);
        _incrementalUpdatedCompilation = _plainCompilation.ReplaceSyntaxTree(plainTree, updatedTree);

        var generator = new ManualDiSourceGenerator().AsSourceGenerator();
        var injectableGenerator = new ManualDiInjectableSourceGenerator().AsSourceGenerator();
        _plainDriver = CSharpGeneratorDriver.Create([generator], parseOptions: parseOptions);
        _deepHierarchyDriver = CSharpGeneratorDriver.Create([generator], parseOptions: parseOptions);
        _requiredDriver = CSharpGeneratorDriver.Create([generator], parseOptions: parseOptions);
        _injectableDriver = CSharpGeneratorDriver.Create([injectableGenerator], parseOptions: parseOptions);

        _warmedIncrementalDriver = CSharpGeneratorDriver.Create([generator], parseOptions: parseOptions)
            .RunGenerators(_plainCompilation);

        VerifyNoErrors(_plainDriver, _plainCompilation);
        VerifyNoErrors(_deepHierarchyDriver, _deepHierarchyCompilation);
        VerifyNoErrors(_requiredDriver, _requiredCompilation);
        VerifyNoErrors(_injectableDriver, _injectableCompilation);
    }

    [Benchmark]
    public GeneratorDriverRunResult PlainServices_200()
    {
        return _plainDriver.RunGenerators(_plainCompilation).GetRunResult();
    }

    [Benchmark]
    public GeneratorDriverRunResult DeepMetadataHierarchy_200()
    {
        return _deepHierarchyDriver.RunGenerators(_deepHierarchyCompilation).GetRunResult();
    }

    [Benchmark]
    public GeneratorDriverRunResult RequiredMembers_200()
    {
        return _requiredDriver.RunGenerators(_requiredCompilation).GetRunResult();
    }

    [Benchmark]
    public GeneratorDriverRunResult InjectableServices_200()
    {
        return _injectableDriver.RunGenerators(_injectableCompilation).GetRunResult();
    }

    [Benchmark]
    public GeneratorDriverRunResult IncrementalEdit_Cached()
    {
        return _warmedIncrementalDriver.RunGenerators(_incrementalUpdatedCompilation).GetRunResult();
    }

    private static void VerifyNoErrors(GeneratorDriver driver, CSharpCompilation compilation)
    {
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiagnostics);
        if (!genDiagnostics.IsEmpty)
        {
            throw new InvalidOperationException($"Generator diagnostics: {string.Join(", ", genDiagnostics)}");
        }

        var errors = outputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            throw new InvalidOperationException($"Compilation errors: {string.Join(", ", errors.Take(5))}");
        }
    }

    private static MetadataReference BuildExternalHierarchyReference(
        List<MetadataReference> references,
        CSharpParseOptions parseOptions,
        CSharpCompilationOptions compilationOptions)
    {
        var sb = new StringBuilder();
        sb.AppendLine("namespace EngineMock;");
        string[] typeNames = ["ObjectBase", "ComponentBase", "BehaviourBase", "MonoBehaviourBase"];

        for (int level = 0; level < typeNames.Length; level++)
        {
            var baseClause = level == 0 ? "" : $" : {typeNames[level - 1]}";
            sb.AppendLine($"public class {typeNames[level]}{baseClause}");
            sb.AppendLine("{");
            for (int m = 0; m < 10; m++)
            {
                sb.AppendLine($"    public int Prop_{level}_{m} {{ get; set; }}");
                sb.AppendLine($"    protected string Field_{level}_{m} = string.Empty;");
                sb.AppendLine($"    public void Method_{level}_{m}() {{ }}");
            }
            sb.AppendLine("}");
        }

        var compilation = CSharpCompilation.Create(
            "EngineMockAsm",
            [CSharpSyntaxTree.ParseText(sb.ToString(), parseOptions)],
            references,
            compilationOptions);

        using var ms = new MemoryStream();
        var emit = compilation.Emit(ms);
        if (!emit.Success)
        {
            throw new InvalidOperationException($"EngineMockAsm emit failed: {string.Join(", ", emit.Diagnostics)}");
        }
        ms.Position = 0;
        return MetadataReference.CreateFromStream(ms);
    }

    private static string BuildPlainServicesSource(int computeValue)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Threading;");
        sb.AppendLine("using System.Threading.Tasks;");
        sb.AppendLine("using ManualDi.Async;");
        sb.AppendLine("namespace BenchNs;");
        sb.AppendLine("public interface IDep { }");
        sb.AppendLine("[ManualDi] public class Dep : IDep { }");

        for (int i = 0; i < ClassCount; i++)
        {
            var body = i == 0 ? computeValue : 1;
            sb.AppendLine($$"""
                [ManualDi]
                public class PlainService{{i}} : IDisposable
                {
                    public PlainService{{i}}(IDep dep, Dep? optionalDep) { }
                    public void Inject(IDep injected) { }
                    public Task InitializeAsync(CancellationToken ct) => Task.CompletedTask;
                    public void Dispose() { }
                    public int Compute() => {{body}};
                }
                """);
        }

        return sb.ToString();
    }

    private static string BuildDeepHierarchyServicesSource()
    {
        var sb = new StringBuilder();
        sb.AppendLine("using EngineMock;");
        sb.AppendLine("using ManualDi.Async;");
        sb.AppendLine("namespace BenchNs;");
        sb.AppendLine("public interface IDep { }");
        sb.AppendLine("[ManualDi] public class Dep : IDep { }");

        for (int i = 0; i < ClassCount; i++)
        {
            sb.AppendLine($$"""
                [ManualDi]
                public class BehaviourService{{i}} : MonoBehaviourBase
                {
                    public void Inject(IDep dep) { }
                    public void Initialize() { }
                }
                """);
        }

        return sb.ToString();
    }

    private static string BuildRequiredServicesSource()
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Diagnostics.CodeAnalysis;");
        sb.AppendLine("using ManualDi.Async;");
        sb.AppendLine("namespace BenchNs;");
        sb.AppendLine("public struct PrimaryKey { }");
        sb.AppendLine("public interface IDep { }");
        sb.AppendLine("[ManualDi] public class Dep : IDep { }");
        sb.AppendLine("[ManualDi] public class RequiredBase { public required Dep BaseReq { get; init; } }");

        for (int i = 0; i < ClassCount; i++)
        {
            if (i % 4 == 0)
            {
                sb.AppendLine($$"""
                    [ManualDi]
                    public class RequiredService{{i}}
                    {
                        public required Dep Prop { get; init; }
                        [SetsRequiredMembers]
                        public RequiredService{{i}}() { Prop = new Dep(); }
                    }
                    """);
            }
            else if (i % 4 == 1)
            {
                sb.AppendLine($$"""
                    [ManualDi]
                    public class RequiredService{{i}} : RequiredBase
                    {
                        public required Dep? OptionalProp { get; init; }
                    }
                    """);
            }
            else
            {
                sb.AppendLine($$"""
                    [ManualDi]
                    public class RequiredService{{i}}
                    {
                        public RequiredService{{i}}(Dep ctorDep) { }
                        public required IDep Prop { get; init; }
                        [Keyed(typeof(PrimaryKey))]
                        public required IDep KeyedField;
                        public required IReadOnlyList<IDep> ListProp { get; init; }
                    }
                    """);
            }
        }

        return sb.ToString();
    }

    private static string BuildInjectableServicesSource()
    {
        var sb = new StringBuilder();
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using ManualDi.Async;");
        sb.AppendLine("namespace BenchNs;");
        sb.AppendLine("public interface IDep { }");
        sb.AppendLine("public class Dep : IDep { }");

        for (int i = 0; i < ClassCount; i++)
        {
            sb.AppendLine($$"""
                [ManualDiInjectable]
                public class InjectableService{{i}}
                {
                    public void Inject(IDep dep, Dep? optionalDep, IReadOnlyList<IDep> deps) { }
                }
                """);
        }

        return sb.ToString();
    }
}
