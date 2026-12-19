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

            var assemblyFlags = context.CompilationProvider.Select((compilation, _) =>
            {
                var types = WellKnownTypes.Get(compilation, variant);
                return new AssemblyFlags(
                    HasModuleInitializer: types.HasModuleInitializer,
                    HasUnityPreserve: types.HasUnityPreserve,
                    HasUnityRuntimeInitialize: types.HasUnityRuntimeInitialize,
                    HasGeneratedCode: types.HasGeneratedCode,
                    HasEditorBrowsable: types.HasEditorBrowsable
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
            var baseSymbol = header.WellKnownTypes.FindAttributedBaseSymbol(header.Symbol, isInjectable: true);
            var baseTypeCall = GeneratorHelpers.CreateBaseTypeCall(baseSymbol, "_Injector", header.WellKnownTypes);
            var hasUnityPreserve = header.WellKnownTypes.HasUnityPreserve;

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
