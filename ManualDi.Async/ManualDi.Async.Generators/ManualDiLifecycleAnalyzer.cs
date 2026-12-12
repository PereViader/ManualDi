using System.Collections.Immutable;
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
#pragma warning disable RS2008
        public static readonly DiagnosticDescriptor VirtualLifecycleMethodNotSupported = new DiagnosticDescriptor(
            id: "MDI001",
            title: "ManualDi lifecycle methods cannot be virtual, abstract, or override",
            messageFormat: "Method '{0}' on '{1}' cannot be virtual, abstract, or override. Use non-virtual methods instead.",
            category: "ManualDi",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);
#pragma warning restore RS2008

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(VirtualLifecycleMethodNotSupported);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(static compilationContext =>
            {
                var types = new WellKnownTypes(compilationContext.Compilation);
                if (types.ManualDiAttribute is null && types.ManualDiInjectableAttribute is null)
                {
                    return;
                }

                compilationContext.RegisterSymbolAction(
                    symbolContext => AnalyzeNamedType(symbolContext, types),
                    SymbolKind.NamedType);
            });
        }

        private static void AnalyzeNamedType(SymbolAnalysisContext context, WellKnownTypes types)
        {
            if (context.Symbol is not INamedTypeSymbol classSymbol ||
                classSymbol.TypeKind != TypeKind.Class ||
                classSymbol.IsStatic)
            {
                return;
            }

            var hasManualDi = types.HasManualDiAttribute(classSymbol);
            var hasManualDiInjectable = types.HasManualDiInjectableAttribute(classSymbol);
            if (!hasManualDi && !hasManualDiInjectable)
            {
                return;
            }

            var accessibility = GeneratorHelpers.GetSymbolAccessibility(classSymbol);
            if (accessibility is not (Accessibility.Public or Accessibility.Internal))
            {
                return;
            }

            foreach (var member in classSymbol.GetMembers())
            {
                if (member is not IMethodSymbol method || !GeneratorHelpers.IsVirtualOrOverride(method))
                {
                    continue;
                }

                if (GeneratorHelpers.IsInjectMethodCandidate(method) ||
                    (hasManualDi && GeneratorHelpers.IsInitializeMethodCandidate(method)) ||
                    (hasManualDi && GeneratorHelpers.IsInitializeAsyncMethodCandidate(method, types)))
                {
                    var location = method.Locations.Length > 0 ? method.Locations[0] : Location.None;
                    context.ReportDiagnostic(Diagnostic.Create(
                        VirtualLifecycleMethodNotSupported,
                        location,
                        method.Name,
                        classSymbol.Name));
                }
            }
        }
    }
}
