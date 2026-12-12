using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using ManualDi.Sync.Generators;

namespace ManualDi.Sync.Tests
{
    public static class GeneratorTestHelper
    {
        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) Generate(string code, LanguageVersion? languageVersion = null)
        {
            return Generate(new ManualDiSourceGenerator(), code, languageVersion);
        }

        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) GenerateInjectable(string code, LanguageVersion? languageVersion = null)
        {
            return Generate(new ManualDiInjectableSourceGenerator(), code, languageVersion);
        }

        public static (IEnumerable<string> code, ImmutableArray<Diagnostic> diagnostics) Generate(IIncrementalGenerator generator, string code, LanguageVersion? languageVersion = null)
        {
            var references = AppDomain.CurrentDomain
                .GetAssemblies()
                .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("ManualDi.Sync.Tests.dll"))
                .Select(a => MetadataReference.CreateFromFile(a.Location))
                .ToList();
            
            references.Add(MetadataReference.CreateFromFile(typeof(IDiContainer).Assembly.Location));

            var parseOptions = languageVersion.HasValue
                ? CSharpParseOptions.Default.WithLanguageVersion(languageVersion.Value)
                : CSharpParseOptions.Default;

            var compilation = CSharpCompilation.Create("AssemblyName",
                [CSharpSyntaxTree.ParseText(SourceText.From(code, Encoding.UTF8), parseOptions)],
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                    .WithNullableContextOptions(NullableContextOptions.Enable));

            var driver = CSharpGeneratorDriver.Create(
                [generator.AsSourceGenerator()],
                parseOptions: parseOptions);
            driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics);
            
            var generatedTrees = outputCompilation.SyntaxTrees.ToList();
            
            var generatedCode = generatedTrees.Skip(1).Select(x => x.ToString());
            return (code: generatedCode, diagnostics: generatorDiagnostics.AddRange(outputCompilation.GetDiagnostics()));
        }
    }
}
