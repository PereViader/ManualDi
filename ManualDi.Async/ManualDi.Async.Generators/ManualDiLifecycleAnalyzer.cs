using System.Collections.Immutable;
using ManualDi.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ManualDi.Async.Generators
{
    /// <summary>
    /// Analyzes <c>[ManualDi]</c>, <c>[ManualDiInjectable]</c>, <c>[Keyed]</c>, and <c>[CyclicDependency]</c> usage
    /// and reports diagnostics (<c>MDI001</c>–<c>MDI011</c>) for silent skips, ambiguities, and invalid placements.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class ManualDiLifecycleAnalyzer : DiagnosticAnalyzer
    {
        public static readonly DiagnosticDescriptor VirtualLifecycleMethodNotSupported =
            ManualDiLifecycleAnalyzerCore.VirtualLifecycleMethodNotSupported;

        public static readonly DiagnosticDescriptor StaticClassNotSupported =
            ManualDiLifecycleAnalyzerCore.StaticClassNotSupported;

        public static readonly DiagnosticDescriptor InaccessibleClassSkipped =
            ManualDiLifecycleAnalyzerCore.InaccessibleClassSkipped;

        public static readonly DiagnosticDescriptor SkippedLifecycleMethod =
            ManualDiLifecycleAnalyzerCore.SkippedLifecycleMethod;

        public static readonly DiagnosticDescriptor AmbiguousConstructor =
            ManualDiLifecycleAnalyzerCore.AmbiguousConstructor;

        public static readonly DiagnosticDescriptor MultipleInjectMethods =
            ManualDiLifecycleAnalyzerCore.MultipleInjectMethods;

        public static readonly DiagnosticDescriptor InvalidKeyedAttributePlacement =
            ManualDiLifecycleAnalyzerCore.InvalidKeyedAttributePlacement;

        public static readonly DiagnosticDescriptor InvalidKeyedTypeArgument =
            ManualDiLifecycleAnalyzerCore.InvalidKeyedTypeArgument;

        public static readonly DiagnosticDescriptor FromConstructorSkippedDueToRequiredMember =
            ManualDiLifecycleAnalyzerCore.FromConstructorSkippedDueToRequiredMember;

        public static readonly DiagnosticDescriptor InvalidCyclicDependencyPlacement =
            ManualDiLifecycleAnalyzerCore.InvalidCyclicDependencyPlacement;

        public static readonly DiagnosticDescriptor RecordTypeNotSupported =
            ManualDiLifecycleAnalyzerCore.RecordTypeNotSupported;

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ManualDiLifecycleAnalyzerCore.AsyncSupportedDiagnostics;

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            ManualDiLifecycleAnalyzerCore.RegisterCompilationStart(context, GeneratorVariant.Async);
        }
    }
}
