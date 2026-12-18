using System.Collections.Immutable;
using ManualDi.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ManualDi.Async.Generators
{
    /// <summary>
    /// Reports <c>MDI001</c> when a <c>[ManualDi]</c> or <c>[ManualDiInjectable]</c> type declares a
    /// <c>virtual</c>, <c>abstract</c>, or <c>override</c> lifecycle method (<c>Inject</c>, <c>Initialize</c>, or <c>InitializeAsync</c>).
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class ManualDiLifecycleAnalyzer : DiagnosticAnalyzer
    {
        public static readonly DiagnosticDescriptor VirtualLifecycleMethodNotSupported =
            ManualDiLifecycleAnalyzerCore.VirtualLifecycleMethodNotSupported;

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ManualDiLifecycleAnalyzerCore.SupportedDiagnostics;

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            ManualDiLifecycleAnalyzerCore.RegisterCompilationStart(context, GeneratorVariant.Async);
        }
    }
}
