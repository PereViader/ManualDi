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
            var (constructorParameters, requiredMembers) = GetConstructorData(symbol, wellKnownTypes, context.SemanticModel.Compilation, checkCyclic);
            var injectParameters = GeneratorHelpers.GetInjectMethodParameters(symbol, wellKnownTypes, checkCyclic);
            var hasInitializeMethod = HasInitializeMethod(symbol);
            var hasInitializeAsyncMethod = variant.SupportsInitializeAsync && HasInitializeAsyncMethod(symbol, wellKnownTypes);
            var isDisposable = wellKnownTypes.IsDisposable(symbol);
            var baseDiSymbol = GeneratorHelpers.FindAttributedBaseSymbol(symbol, wellKnownTypes.ManualDiAttribute);
            var baseTypeCall = GeneratorHelpers.CreateBaseTypeCall(baseDiSymbol, "_Extensions");
            var baseTypesAndInterfaces = GetTypeHierarchyNames(symbol);
            var baseDiTypesAndInterfaces = GetTypeHierarchyNames(baseDiSymbol);

            return new DiClassData(
                FileName: header.FileName,
                ClassName: header.ClassName,
                Namespace: header.Namespace,
                Accessibility: header.Accessibility,
                TypeParameters: header.TypeParameters,
                TypeParameterConstraints: header.TypeParameterConstraints,
                ObsoleteText: header.ObsoleteText,
                ConstructorParameters: constructorParameters,
                RequiredMembers: requiredMembers,
                InjectMethodParameters: injectParameters,
                HasInitializeMethod: hasInitializeMethod,
                HasInitializeAsyncMethod: hasInitializeAsyncMethod,
                IsDisposable: isDisposable,
                BaseTypeCall: baseTypeCall,
                IsSealed: symbol.IsSealed,
                BaseTypesAndInterfaces: baseTypesAndInterfaces,
                BaseDiTypesAndInterfaces: baseDiTypesAndInterfaces,
                HasBaseDi: baseDiSymbol is not null
            );
        }

        private static EquatableArray<string> GetTypeHierarchyNames(INamedTypeSymbol? symbol)
        {
            if (symbol is null)
            {
                return new EquatableArray<string>(Array.Empty<string>());
            }

            var result = new List<string>();
            result.Add(symbol.ToDisplayString());
            foreach (var iface in symbol.AllInterfaces)
            {
                result.Add(iface.ToDisplayString());
            }

            var currentBase = symbol.BaseType;
            int depth = 0;
            while (currentBase is not null && depth++ < 100)
            {
                result.Add(currentBase.ToDisplayString());
                currentBase = currentBase.BaseType;
            }

            return result;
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

            IMethodSymbol? constructor = null;
            foreach (var c in classSymbol.Constructors)
            {
                if (c.DeclaredAccessibility is Accessibility.Public)
                {
                    constructor = c;
                    break;
                }
                if (GeneratorHelpers.IsInternallyAccessible(c.DeclaredAccessibility) &&
                    (constructor is null || c.DeclaredAccessibility > constructor.DeclaredAccessibility))
                {
                    constructor = c;
                }
            }

            if (constructor is null)
            {
                return (default, default);
            }

            var parameters = new List<Resolution>(constructor.Parameters.Length);
            foreach (var parameter in constructor.Parameters)
            {
                parameters.Add(GeneratorHelpers.CreateResolution(parameter, types, checkCyclic));
            }

            if (constructor.GetAttributes().Length > 0 && HasSetsRequiredMembersAttribute(constructor, compilation))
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
            HashSet<IPropertySymbol>? overriddenProperties = null;
            HashSet<string>? derivedMemberNames = null;
            List<List<RequiredMember>>? membersByLevel = null;
            INamedTypeSymbol? requiredMemberAttribute = null;
            bool lookedUpRequiredMemberAttribute = false;

            var current = classSymbol;
            int depth = 0;
            while (current is not null && current.SpecialType != SpecialType.System_Object && depth++ < 100)
            {
                if (current.DeclaringSyntaxReferences.IsEmpty)
                {
                    if (!lookedUpRequiredMemberAttribute)
                    {
                        requiredMemberAttribute = compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.RequiredMemberAttribute");
                        lookedUpRequiredMemberAttribute = true;
                    }

                    if (!GeneratorHelpers.HasAttribute(current, requiredMemberAttribute))
                    {
                        current = current.BaseType;
                        continue;
                    }
                }

                bool hasBaseType = current.BaseType is not null && current.BaseType.SpecialType != SpecialType.System_Object;
                List<RequiredMember>? levelMembers = null;
                List<string>? currentLevelNames = null;

                foreach (var member in current.GetMembers())
                {
                    if (member.IsStatic)
                    {
                        continue;
                    }

                    if (member is IPropertySymbol prop)
                    {
                        if (prop.OverriddenProperty is not null)
                        {
                            overriddenProperties ??= new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);
                            overriddenProperties.Add(prop.OverriddenProperty);
                        }

                        if (prop.IsRequired && (overriddenProperties is null || !overriddenProperties.Contains(prop)))
                        {
                            if ((derivedMemberNames is not null && derivedMemberNames.Contains(prop.Name)) ||
                                prop.IsIndexer ||
                                prop.SetMethod is null ||
                                !compilation.IsSymbolAccessibleWithin(prop, compilation.Assembly) ||
                                !compilation.IsSymbolAccessibleWithin(prop.SetMethod, compilation.Assembly) ||
                                !GeneratorHelpers.IsResolvableMemberType(prop.Type))
                            {
                                requiredMembers = default;
                                return false;
                            }

                            levelMembers ??= new List<RequiredMember>();
                            levelMembers.Add(new RequiredMember(GeneratorHelpers.FormatMemberName(prop.Name), GeneratorHelpers.CreateResolution(prop.Type, prop.GetAttributes(), types)));
                        }
                    }
                    else if (member is IFieldSymbol field)
                    {
                        if (field.IsRequired)
                        {
                            if ((derivedMemberNames is not null && derivedMemberNames.Contains(field.Name)) ||
                                field.IsReadOnly ||
                                !compilation.IsSymbolAccessibleWithin(field, compilation.Assembly) ||
                                !GeneratorHelpers.IsResolvableMemberType(field.Type))
                            {
                                requiredMembers = default;
                                return false;
                            }

                            levelMembers ??= new List<RequiredMember>();
                            levelMembers.Add(new RequiredMember(GeneratorHelpers.FormatMemberName(field.Name), GeneratorHelpers.CreateResolution(field.Type, field.GetAttributes(), types)));
                        }
                    }

                    if (hasBaseType &&
                        !member.IsImplicitlyDeclared &&
                        member.DeclaredAccessibility != Accessibility.Private &&
                        member is IPropertySymbol or IFieldSymbol or IEventSymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary })
                    {
                        currentLevelNames ??= new List<string>();
                        currentLevelNames.Add(member.Name);
                    }
                }

                if (currentLevelNames is not null)
                {
                    derivedMemberNames ??= new HashSet<string>(StringComparer.Ordinal);
                    foreach (var name in currentLevelNames)
                    {
                        derivedMemberNames.Add(name);
                    }
                }

                if (levelMembers is not null)
                {
                    membersByLevel ??= new List<List<RequiredMember>>();
                    membersByLevel.Add(levelMembers);
                }

                current = current.BaseType;
            }

            if (membersByLevel is null)
            {
                requiredMembers = default;
                return true;
            }

            var result = new List<RequiredMember>();
            for (int i = membersByLevel.Count - 1; i >= 0; i--)
            {
                result.AddRange(membersByLevel[i]);
            }

            requiredMembers = result;
            return true;
        }

        private static bool HasSetsRequiredMembersAttribute(IMethodSymbol method, Compilation compilation)
        {
            var attributeSymbol = compilation.GetTypeByMetadataName("System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute");
            return GeneratorHelpers.HasAttribute(method, attributeSymbol);
        }

        private static bool HasInitializeMethod(INamedTypeSymbol classSymbol)
        {
            foreach (var member in classSymbol.GetMembers())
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
            foreach (var member in classSymbol.GetMembers())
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
