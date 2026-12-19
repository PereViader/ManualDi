using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace ManualDi.Generators
{
    /// <summary>
    /// Shared incremental generator implementation for <c>[ManualDi]</c> types across Sync and Async variants.
    /// </summary>
    internal static partial class ManualDiSourceGeneratorCore
    {
        public static void Initialize(IncrementalGeneratorInitializationContext context, GeneratorVariant variant)
        {
            var classData = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    variant.ManualDiAttributeMetadataName,
                    GeneratorHelpers.IsValidClassSyntax,
                    (ctx, ct) => GetClassData(ctx, variant, ct))
                .Where(static x => x is not null);

            context.RegisterSourceOutput(classData, (spc, data) => Generate(spc, data!, variant));
        }

        private static DiClassData? GetClassData(GeneratorAttributeSyntaxContext context, GeneratorVariant variant, CancellationToken ct)
        {
            if (!GeneratorHelpers.TryGetTargetClassHeader(context, variant, isInjectable: false, "_Extensions", ct, out var header))
            {
                return null;
            }

            var symbol = header.Symbol;
            var wellKnownTypes = header.WellKnownTypes;
            var checkCyclic = variant.SupportsCyclicDependencies;
            var compilation = context.SemanticModel.Compilation;
            var (constructorParameters, requiredMembers) = GetConstructorData(symbol, wellKnownTypes, compilation, checkCyclic);
            var injectParameters = GeneratorHelpers.GetInjectMethodParameters(symbol, wellKnownTypes, checkCyclic);
            var hasInitializeMethod = HasInitializeMethod(symbol);
            var hasInitializeAsyncMethod = variant.SupportsInitializeAsync && HasInitializeAsyncMethod(symbol, wellKnownTypes);
            var isDisposable = wellKnownTypes.IsDisposable(symbol);
            var baseDiSymbol = wellKnownTypes.FindAttributedBaseSymbol(symbol, isInjectable: false);
            var baseTypeCall = GeneratorHelpers.CreateBaseTypeCall(baseDiSymbol, "_Extensions", wellKnownTypes);

            return new DiClassData(
                FileName: header.FileName,
                ClassName: header.ClassName,
                Accessibility: header.Accessibility,
                TypeParameters: header.TypeParameters,
                TypeParameterConstraints: header.TypeParameterConstraints,
                IsObsolete: header.IsObsolete,
                HasGeneratedCode: header.HasGeneratedCode,
                HasEditorBrowsable: header.HasEditorBrowsable,
                ConstructorParameters: constructorParameters,
                RequiredMembers: requiredMembers,
                InjectMethodParameters: injectParameters,
                HasInitializeMethod: hasInitializeMethod,
                HasInitializeAsyncMethod: hasInitializeAsyncMethod,
                IsDisposable: isDisposable,
                BaseTypeCall: baseTypeCall,
                IsSealed: symbol.IsSealed
            );
        }

        private static (EquatableArray<Resolution> Parameters, EquatableArray<RequiredMember> RequiredMembers) GetConstructorData(
            INamedTypeSymbol classSymbol,
            WellKnownTypes types,
            Compilation compilation,
            bool checkCyclic)
        {
            if (classSymbol.IsAbstract)
            {
                return (default, default);
            }

            var constructor = GeneratorHelpers.GetBestConstructor(classSymbol);
            if (constructor is null)
            {
                return (default, default);
            }

            var ctorParams = constructor.Parameters;
            Resolution[] parameters;
            if (ctorParams.Length == 0)
            {
                parameters = Array.Empty<Resolution>();
            }
            else
            {
                parameters = new Resolution[ctorParams.Length];
                for (int i = 0; i < ctorParams.Length; i++)
                {
                    parameters[i] = GeneratorHelpers.CreateResolution(ctorParams[i], types, checkCyclic);
                }
            }

            if (GeneratorHelpers.HasSetsRequiredMembersAttribute(constructor, types))
            {
                return (parameters, default);
            }

            if (!TryGetRequiredMembers(classSymbol, types, compilation, out var requiredMembers))
            {
                return (default, default);
            }

            return (parameters, requiredMembers);
        }

        private static bool TryGetRequiredMembers(
            INamedTypeSymbol classSymbol,
            WellKnownTypes types,
            Compilation compilation,
            out EquatableArray<RequiredMember> requiredMembers)
        {
            if (!GeneratorHelpers.TryGetRequiredMemberSymbols(
                    classSymbol,
                    compilation,
                    types,
                    collectValidMembers: true,
                    out var validMembers,
                    out _))
            {
                requiredMembers = default;
                return false;
            }

            if (validMembers is null)
            {
                requiredMembers = default;
                return true;
            }

            var result = new RequiredMember[validMembers.Count];
            int count = 0;
            for (int i = 0; i < validMembers.Count; i++)
            {
                var member = validMembers[i];
                if (member is IPropertySymbol prop)
                {
                    result[count++] = new RequiredMember(GeneratorHelpers.FormatMemberName(prop.Name), GeneratorHelpers.CreateResolution(prop.Type, prop.GetAttributes(), types));
                }
                else if (member is IFieldSymbol field)
                {
                    result[count++] = new RequiredMember(GeneratorHelpers.FormatMemberName(field.Name), GeneratorHelpers.CreateResolution(field.Type, field.GetAttributes(), types));
                }
            }

            if (count != result.Length)
            {
                Array.Resize(ref result, count);
            }

            requiredMembers = result;
            return true;
        }

        private static bool HasInitializeMethod(INamedTypeSymbol classSymbol)
        {
            foreach (var member in classSymbol.GetMembers("Initialize"))
            {
                if (member is not IMethodSymbol method || !GeneratorHelpers.IsInitializeMethodCandidate(method))
                {
                    continue;
                }

                return !GeneratorHelpers.IsVirtualOrOverride(method);
            }

            return false;
        }

        private static bool HasInitializeAsyncMethod(INamedTypeSymbol classSymbol, WellKnownTypes types)
        {
            foreach (var member in classSymbol.GetMembers("InitializeAsync"))
            {
                if (member is not IMethodSymbol method || !GeneratorHelpers.IsInitializeAsyncMethodCandidate(method, types))
                {
                    continue;
                }

                return !GeneratorHelpers.IsVirtualOrOverride(method);
            }

            return false;
        }
    }
}
