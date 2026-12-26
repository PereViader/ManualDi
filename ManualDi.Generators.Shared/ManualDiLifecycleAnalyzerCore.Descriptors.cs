using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace ManualDi.Generators
{
    internal static partial class ManualDiLifecycleAnalyzerCore
    {
        private const string DiagnosticCategory = "ManualDi";

#pragma warning disable RS2008
        public static readonly DiagnosticDescriptor VirtualLifecycleMethodNotSupported = new DiagnosticDescriptor(
            id: "MDI001",
            title: "ManualDi lifecycle methods cannot be virtual, abstract, or override",
            messageFormat: "Method '{0}' on '{1}' cannot be virtual, abstract, or override. Use non-virtual methods instead.",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor StaticClassNotSupported = new DiagnosticDescriptor(
            id: "MDI002",
            title: "Static classes cannot be processed by ManualDi",
            messageFormat: "Type '{0}' is static and will be skipped by ManualDi source generation",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor InaccessibleClassSkipped = new DiagnosticDescriptor(
            id: "MDI003",
            title: "Inaccessible classes are skipped by ManualDi",
            messageFormat: "Type '{0}' has '{1}' effective accessibility and will be skipped by ManualDi source generation",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor SkippedLifecycleMethod = new DiagnosticDescriptor(
            id: "MDI004",
            title: "ManualDi lifecycle method signature is invalid and will be skipped",
            messageFormat: "Method '{0}' on '{1}' will be skipped by ManualDi because {2}",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor AmbiguousConstructor = new DiagnosticDescriptor(
            id: "MDI005",
            title: "Multiple accessible constructors on [ManualDi] type",
            messageFormat: "Constructor '{0}' on '{1}' will be ignored because ManualDi only uses one constructor and selected '{2}'",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor MultipleInjectMethods = new DiagnosticDescriptor(
            id: "MDI006",
            title: "Multiple Inject methods on ManualDi type",
            messageFormat: "Method '{0}' on '{1}' will be ignored because ManualDi only invokes one Inject method per type and selected '{2}'",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor InvalidKeyedAttributePlacement = new DiagnosticDescriptor(
            id: "MDI007",
            title: "Invalid [Keyed] attribute placement",
            messageFormat: "[Keyed] on '{0}' will be ignored by ManualDi because {1}",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor InvalidKeyedTypeArgument = new DiagnosticDescriptor(
            id: "MDI008",
            title: "Invalid [Keyed] key type argument",
            messageFormat: "[Keyed] key type '{0}' must be a non-nullable value type (struct)",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor FromConstructorSkippedDueToRequiredMember = new DiagnosticDescriptor(
            id: "MDI009",
            title: "FromConstructor omitted due to unresolvable required member",
            messageFormat: "FromConstructor will not be generated for '{0}' because required member '{1}' cannot be resolved or assigned by ManualDi",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor InvalidCyclicDependencyPlacement = new DiagnosticDescriptor(
            id: "MDI010",
            title: "Invalid [CyclicDependency] attribute placement",
            messageFormat: "[CyclicDependency] on '{0}' will be ignored by ManualDi because {1}",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor RecordTypeNotSupported = new DiagnosticDescriptor(
            id: "MDI011",
            title: "Record types cannot be processed by ManualDi",
            messageFormat: "Type '{0}' is a record and will be skipped by ManualDi source generation",
            category: DiagnosticCategory,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);
#pragma warning restore RS2008

        public static readonly ImmutableArray<DiagnosticDescriptor> SyncSupportedDiagnostics =
            ImmutableArray.Create(
                VirtualLifecycleMethodNotSupported,
                StaticClassNotSupported,
                InaccessibleClassSkipped,
                SkippedLifecycleMethod,
                AmbiguousConstructor,
                MultipleInjectMethods,
                InvalidKeyedAttributePlacement,
                InvalidKeyedTypeArgument,
                FromConstructorSkippedDueToRequiredMember,
                RecordTypeNotSupported);

        public static readonly ImmutableArray<DiagnosticDescriptor> AsyncSupportedDiagnostics =
            ImmutableArray.Create(
                VirtualLifecycleMethodNotSupported,
                StaticClassNotSupported,
                InaccessibleClassSkipped,
                SkippedLifecycleMethod,
                AmbiguousConstructor,
                MultipleInjectMethods,
                InvalidKeyedAttributePlacement,
                InvalidKeyedTypeArgument,
                FromConstructorSkippedDueToRequiredMember,
                InvalidCyclicDependencyPlacement,
                RecordTypeNotSupported);
    }
}
