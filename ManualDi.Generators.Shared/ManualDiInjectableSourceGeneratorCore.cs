using System;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace ManualDi.Generators
{
    /// <summary>
    /// Shared incremental generator implementation for <c>[ManualDiInjectable]</c> types across Sync and Async variants.
    /// </summary>
    internal static partial class ManualDiInjectableSourceGeneratorCore
    {
        public static void Initialize(IncrementalGeneratorInitializationContext context, GeneratorVariant variant)
        {
            var classData = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    variant.ManualDiInjectableAttributeMetadataName,
                    GeneratorHelpers.IsValidClassSyntax,
                    (ctx, ct) => GetClassData(ctx, variant, ct))
                .Where(static x => x is not null);

            context.RegisterSourceOutput(classData, (spc, data) => GenerateInjector(spc, data!, variant));

            var assemblyFlags = context.CompilationProvider.Select(static (compilation, _) =>
            {
                var moduleInitializerSymbol = compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.ModuleInitializerAttribute");
                var hasModuleInitializer = moduleInitializerSymbol is not null && compilation.IsSymbolAccessibleWithin(moduleInitializerSymbol, compilation.Assembly);

                return new AssemblyFlags(
                    HasModuleInitializer: hasModuleInitializer,
                    HasUnityPreserve: compilation.GetTypeByMetadataName("UnityEngine.Scripting.PreserveAttribute") is not null,
                    HasUnityRuntimeInitialize: compilation.GetTypeByMetadataName("UnityEngine.RuntimeInitializeOnLoadMethodAttribute") is not null,
                    HasGeneratedCode: GeneratorHelpers.HasGeneratedCodeAttribute(compilation),
                    HasEditorBrowsable: GeneratorHelpers.HasEditorBrowsableAttribute(compilation)
                );
            });

            var registrationEntries = classData
                .Where(static x => x is not null && !x.IsAbstract && !x.IsOpenGeneric)
                .Select(static (x, _) => new RegistrationEntry(x!.ClassName, x.InjectorClassName))
                .Collect()
                .Select(static (entries, _) => CreateSortedEntries(entries));

            var registrationData = assemblyFlags.Combine(registrationEntries);
            context.RegisterSourceOutput(registrationData, (spc, tuple) => GenerateRegistration(spc, tuple.Left, tuple.Right, variant));
        }

        /// <summary>
        /// Sorts collected registration entries ordinally so generated output and incremental equality are deterministic.
        /// </summary>
        private static EquatableArray<RegistrationEntry> CreateSortedEntries(ImmutableArray<RegistrationEntry> entries)
        {
            if (entries.IsDefaultOrEmpty)
            {
                return default;
            }

            var array = new RegistrationEntry[entries.Length];
            entries.CopyTo(array);
            if (array.Length > 1)
            {
                Array.Sort(array);
            }

            return new EquatableArray<RegistrationEntry>(array);
        }

        private static InjectableClassData? GetClassData(GeneratorAttributeSyntaxContext context, GeneratorVariant variant, CancellationToken ct)
        {
            if (!GeneratorHelpers.TryGetTargetClassHeader(context, variant, isInjectable: true, "_Injector", ct, out var header))
            {
                return null;
            }

            var injectParameters = GeneratorHelpers.GetInjectMethodParameters(header.Symbol, header.WellKnownTypes, checkCyclic: false);
            var baseSymbol = GeneratorHelpers.FindAttributedBaseSymbol(header.Symbol, header.WellKnownTypes.ManualDiInjectableAttribute);
            var baseTypeCall = GeneratorHelpers.CreateBaseTypeCall(baseSymbol, "_Injector");
            var hasUnityPreserve = context.SemanticModel.Compilation.GetTypeByMetadataName("UnityEngine.Scripting.PreserveAttribute") is not null;

            return new InjectableClassData(
                FileName: header.FileName,
                ClassName: header.ClassName,
                InjectorClassName: header.FileName,
                Accessibility: header.Accessibility,
                TypeParameters: header.TypeParameters,
                TypeParameterConstraints: header.TypeParameterConstraints,
                IsObsolete: header.IsObsolete,
                InjectMethodParameters: injectParameters,
                BaseTypeCall: baseTypeCall,
                IsAbstract: header.Symbol.IsAbstract,
                IsOpenGeneric: header.IsOpenGeneric,
                HasUnityPreserve: hasUnityPreserve,
                HasGeneratedCode: header.HasGeneratedCode,
                HasEditorBrowsable: header.HasEditorBrowsable
            );
        }
    }
}
