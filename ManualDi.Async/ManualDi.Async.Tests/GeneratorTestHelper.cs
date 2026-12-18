using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using ManualDi.Async.Generators;

namespace ManualDi.Async.Tests
{
    public static class GeneratorTestHelper
    {
        private static readonly IReadOnlyList<MetadataReference> References = CreateReferences();

        private static IReadOnlyList<MetadataReference> CreateReferences()
        {
            var references = AppDomain.CurrentDomain
                .GetAssemblies()
                .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("ManualDi.Async.Tests.dll"))
                .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
                .ToList();

            references.Add(MetadataReference.CreateFromFile(typeof(IDiContainer).Assembly.Location));
            return references;
        }

        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) Generate(string code, LanguageVersion? languageVersion = null)
        {
            return Generate(new ManualDiSourceGenerator(), [code], languageVersion);
        }

        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) Generate(IEnumerable<string> codes, LanguageVersion? languageVersion = null)
        {
            return Generate(new ManualDiSourceGenerator(), codes, languageVersion);
        }

        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) GenerateInjectable(string code, LanguageVersion? languageVersion = null)
        {
            return Generate(new ManualDiInjectableSourceGenerator(), [code], languageVersion);
        }

        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) GenerateInjectable(IEnumerable<string> codes, LanguageVersion? languageVersion = null)
        {
            return Generate(new ManualDiInjectableSourceGenerator(), codes, languageVersion);
        }

        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) Generate(IIncrementalGenerator generator, string code, LanguageVersion? languageVersion = null)
        {
            return Generate(generator, [code], languageVersion);
        }

        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) Generate(IIncrementalGenerator generator, IEnumerable<string> codes, LanguageVersion? languageVersion = null)
        {
            var (generatedCode, compilationDiagnostics, generatorDiagnostics) = GenerateWithDiagnostics(generator, codes, languageVersion);
            Assert.That(generatorDiagnostics, Is.Empty, "Generator diagnostics:\n" + string.Join("\n", generatorDiagnostics));
            return (code: generatedCode, diagnostics: compilationDiagnostics);
        }

        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> compilationDiagnostics, ImmutableArray<Diagnostic> generatorDiagnostics) GenerateWithDiagnostics(
            IIncrementalGenerator generator,
            IEnumerable<string> codes,
            LanguageVersion? languageVersion = null)
        {
            var parseOptions = languageVersion.HasValue
                ? CSharpParseOptions.Default.WithLanguageVersion(languageVersion.Value)
                : CSharpParseOptions.Default;

            var syntaxTrees = codes
                .Select(code => CSharpSyntaxTree.ParseText(SourceText.From(code, Encoding.UTF8), parseOptions))
                .ToArray();

            var compilation = CSharpCompilation.Create("AssemblyName",
                syntaxTrees,
                References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                    .WithNullableContextOptions(NullableContextOptions.Enable));

            GeneratorDriver driver = CSharpGeneratorDriver.Create(
                [generator.AsSourceGenerator()],
                parseOptions: parseOptions);
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics);

            var generatedCode = driver.GetRunResult().GeneratedTrees
                .Select(x => x.ToString())
                .ToList();
            return (generatedCode, outputCompilation.GetDiagnostics(), generatorDiagnostics);
        }
    }
}
