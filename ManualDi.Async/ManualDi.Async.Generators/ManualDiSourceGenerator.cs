using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace ManualDi.Async.Generators
{
    [Generator]
    public partial class ManualDiSourceGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var classData = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    "ManualDi.Async.ManualDiAttribute",
                    GeneratorHelpers.IsValidClassSyntax,
                    GetClassData)
                .Where(x => x is not null);

            context.RegisterSourceOutput(classData, static (spc, data) => Generate(spc, data!));
        }

        private static ClassData? GetClassData(GeneratorAttributeSyntaxContext context, CancellationToken ct)
        {
            if (context.TargetSymbol is not INamedTypeSymbol symbol)
            {
                return null;
            }

            var wellKnownTypes = new WellKnownTypes(context.SemanticModel.Compilation);
            if (!GeneratorHelpers.IsFirstAttributedDeclaration(symbol, context.TargetNode, wellKnownTypes.ManualDiAttribute, ct))
            {
                return null;
            }

            var accessibility = GeneratorHelpers.GetSymbolAccessibility(symbol);
            if (accessibility is not (Accessibility.Public or Accessibility.Internal))
            {
                return null;
            }

            var className = GeneratorHelpers.FullyQualifyTypeWithoutNullable(symbol);
            var fileName = GeneratorHelpers.FormatGeneratedTypeName(className, "_Extensions");

            var allTypeParameters = GeneratorHelpers.GetAllTypeParameters(symbol);
            var typeParameters = allTypeParameters.Length > 0
                ? string.Join(", ", allTypeParameters.Select(x => GeneratorHelpers.FormatMemberName(x.Name)))
                : null;

            var obsoleteText = wellKnownTypes.IsSymbolObsolete(symbol) ? "[global::System.Obsolete]\r\n" : "";
            var (constructorParameters, requiredMembers) = GetConstructorData(symbol, wellKnownTypes, context.SemanticModel.Compilation);
            List<DiagnosticInfo>? diagnostics = null;
            var injectParameters = GetInjectMethodParameters(symbol, wellKnownTypes, ref diagnostics);
            var hasInitializeMethod = HasInitializeMethod(symbol, ref diagnostics);
            var hasInitializeAsyncMethod = HasInitializeAsyncMethod(symbol, wellKnownTypes, ref diagnostics);
            var isDisposable = wellKnownTypes.IsDisposable(symbol);
            var baseTypeCall = GetBaseTypeCall(symbol, wellKnownTypes);
            var typeParameterConstraints = GeneratorHelpers.GetTypeParameterConstraints(allTypeParameters);

            var baseTypesAndInterfaces = new List<string>();
            baseTypesAndInterfaces.Add(symbol.ToDisplayString());
            foreach (var i in symbol.AllInterfaces)
            {
                baseTypesAndInterfaces.Add(i.ToDisplayString());
            }
            var tempBase = symbol.BaseType;
            int tempBaseDepth = 0;
            while (tempBase != null && tempBaseDepth++ < 100)
            {
                baseTypesAndInterfaces.Add(tempBase.ToDisplayString());
                tempBase = tempBase.BaseType;
            }

            INamedTypeSymbol? baseDiSymbol = null;
            var currentBase = symbol.BaseType;
            int currentBaseDepth = 0;
            while (currentBase != null && currentBaseDepth++ < 100)
            {
                if (wellKnownTypes.HasManualDiAttribute(currentBase))
                {
                    baseDiSymbol = currentBase;
                    break;
                }
                currentBase = currentBase.BaseType;
            }

            var baseDiTypesAndInterfaces = new List<string>();
            bool hasBaseDi = baseDiSymbol != null;
            if (baseDiSymbol != null)
            {
                baseDiTypesAndInterfaces.Add(baseDiSymbol.ToDisplayString());
                foreach (var i in baseDiSymbol.AllInterfaces)
                {
                    baseDiTypesAndInterfaces.Add(i.ToDisplayString());
                }
                var tempBaseDi = baseDiSymbol.BaseType;
                int tempBaseDiDepth = 0;
                while (tempBaseDi != null && tempBaseDiDepth++ < 100)
                {
                    baseDiTypesAndInterfaces.Add(tempBaseDi.ToDisplayString());
                    tempBaseDi = tempBaseDi.BaseType;
                }
            }

            return new ClassData(
                FileName: fileName,
                ClassName: className,
                Namespace: symbol.ContainingNamespace.IsGlobalNamespace ? null : symbol.ContainingNamespace.ToDisplayString(),
                Accessibility: GeneratorHelpers.GetAccessibilityString(accessibility),
                TypeParameters: typeParameters,
                TypeParameterConstraints: typeParameterConstraints,
                ObsoleteText: obsoleteText,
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
                HasBaseDi: hasBaseDi,
                Diagnostics: diagnostics is not null ? (EquatableArray<DiagnosticInfo>)diagnostics : default
            );
        }

        private static (EquatableArray<Resolution> Parameters, EquatableArray<RequiredMember> RequiredMembers) GetConstructorData(
            INamedTypeSymbol classSymbol,
            WellKnownTypes types,
            Compilation compilation)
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
                if (c.DeclaredAccessibility is Accessibility.Internal && constructor is null)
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
                parameters.Add(CreateResolution(parameter, types));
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
                            levelMembers.Add(new RequiredMember(GeneratorHelpers.FormatMemberName(prop.Name), CreateResolution(prop.Type, prop.GetAttributes(), types)));
                        }

                        if (hasBaseType && !prop.IsImplicitlyDeclared && prop.DeclaredAccessibility != Accessibility.Private)
                        {
                            currentLevelNames ??= new List<string>();
                            currentLevelNames.Add(prop.Name);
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
                            levelMembers.Add(new RequiredMember(GeneratorHelpers.FormatMemberName(field.Name), CreateResolution(field.Type, field.GetAttributes(), types)));
                        }

                        if (hasBaseType && !field.IsImplicitlyDeclared && field.DeclaredAccessibility != Accessibility.Private)
                        {
                            currentLevelNames ??= new List<string>();
                            currentLevelNames.Add(field.Name);
                        }
                    }
                    else if (hasBaseType &&
                             !member.IsImplicitlyDeclared &&
                             member.DeclaredAccessibility != Accessibility.Private &&
                             member is IEventSymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary })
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

        private static EquatableArray<Resolution> GetInjectMethodParameters(
            INamedTypeSymbol classSymbol,
            WellKnownTypes types,
            ref List<DiagnosticInfo>? diagnostics)
        {
            var injectMethod = GeneratorHelpers.SelectInjectMethod(classSymbol, ref diagnostics);

            if (injectMethod is null)
            {
                return default;
            }

            var parameters = new List<Resolution>(injectMethod.Parameters.Length);
            foreach (var parameter in injectMethod.Parameters)
            {
                parameters.Add(CreateResolution(parameter, types));
            }

            return parameters;
        }

        private static bool HasInitializeMethod(
            INamedTypeSymbol classSymbol,
            ref List<DiagnosticInfo>? diagnostics)
        {
            foreach (var member in classSymbol.GetMembers())
            {
                if (member is not IMethodSymbol method || !GeneratorHelpers.IsInitializeMethodCandidate(method))
                {
                    continue;
                }

                if (GeneratorHelpers.IsVirtualOrOverride(method))
                {
                    diagnostics ??= new List<DiagnosticInfo>();
                    diagnostics.Add(DiagnosticInfo.Create(method, classSymbol));
                    return false;
                }

                return true;
            }

            return false;
        }

        private static bool HasInitializeAsyncMethod(
            INamedTypeSymbol classSymbol,
            WellKnownTypes types,
            ref List<DiagnosticInfo>? diagnostics)
        {
            foreach (var member in classSymbol.GetMembers())
            {
                if (member is not IMethodSymbol method || !IsInitializeAsyncMethodCandidate(method, types))
                {
                    continue;
                }

                if (GeneratorHelpers.IsVirtualOrOverride(method))
                {
                    diagnostics ??= new List<DiagnosticInfo>();
                    diagnostics.Add(DiagnosticInfo.Create(method, classSymbol));
                    return false;
                }

                return true;
            }

            return false;
        }

        private static bool IsInitializeAsyncMethodCandidate(IMethodSymbol method, WellKnownTypes types)
        {
            return method is
            {
                Name: "InitializeAsync",
                DeclaredAccessibility: Accessibility.Public or Accessibility.Internal,
                IsStatic: false,
                Parameters.Length: 1
            } && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, types.CancellationToken)
              && types.IsTask(method.ReturnType);
        }

        private static BaseTypeCall? GetBaseTypeCall(INamedTypeSymbol classSymbol, WellKnownTypes types)
        {
            var baseType = classSymbol.BaseType;
            if (baseType is null) return null;

            if (baseType.SpecialType is SpecialType.System_Object)
            {
                return null;
            }

            var accessibility = GeneratorHelpers.GetSymbolAccessibility(baseType);
            if (accessibility is not (Accessibility.Public or Accessibility.Internal))
            {
                return null;
            }

            if (!types.HasManualDiAttribute(baseType))
            {
                return null;
            }

            var baseClassName = GeneratorHelpers.FullyQualifyTypeWithoutNullable(baseType.OriginalDefinition);
            var baseExtensionsClassName = GeneratorHelpers.FormatGeneratedTypeName(baseClassName, "_Extensions");
            var allBaseTypeArguments = GeneratorHelpers.GetAllTypeArguments(baseType);
            var typeArguments = new List<string>(allBaseTypeArguments.Length);
            foreach (var typeArgument in allBaseTypeArguments)
            {
                typeArguments.Add(GeneratorHelpers.FullyQualifyTypeWithNullable(typeArgument));
            }

            return new BaseTypeCall(baseExtensionsClassName, string.Join(", ", typeArguments));
        }

        private static Resolution CreateResolution(IParameterSymbol parameter, WellKnownTypes types)
        {
            if (parameter.RefKind == RefKind.Out)
            {
                return OutResolution.Instance;
            }

            return CreateResolution(parameter.Type, parameter.GetAttributes(), types, types.HasCyclicDependencyAttribute(parameter));
        }

        private static Resolution CreateResolution(
            ITypeSymbol typeSymbol,
            ImmutableArray<AttributeData> attributes,
            WellKnownTypes types,
            bool isCyclic = false)
        {
            if (SymbolEqualityComparer.Default.Equals(typeSymbol, types.CancellationToken))
            {
                return CancellationTokenResolution.Instance;
            }

            if (SymbolEqualityComparer.Default.Equals(typeSymbol, types.DiContainer))
            {
                return ContainerResolution.Instance;
            }

            var keyedAttribute = attributes
                .FirstOrDefault(x => SymbolEqualityComparer.Default.Equals(x.AttributeClass, types.KeyedAttribute));

            string? keyTypeName = null;
            if (keyedAttribute is not null && keyedAttribute.ConstructorArguments.Length > 0 && keyedAttribute.ConstructorArguments[0].Value is ITypeSymbol keyTypeSymbol)
            {
                keyTypeName = GeneratorHelpers.FullyQualifyTypeWithoutNullable(keyTypeSymbol);
            }

            // Enumerable check
            var arraySymbol = (typeSymbol as IArrayTypeSymbol)?.ElementType;
            var listGenericType = arraySymbol ?? types.TryGetEnumerableType(typeSymbol);

            if (listGenericType is not null)
            {
                var isListNullable = GeneratorHelpers.IsNullableTypeSymbol(typeSymbol);
                var elementTypeWithNullability = GeneratorHelpers.FullyQualifyTypeWithNullable(listGenericType);
                var elementTypeNoNullable = GeneratorHelpers.FullyQualifyTypeWithoutNullable(listGenericType);
                var isElementNullable = GeneratorHelpers.IsNullableTypeSymbol(listGenericType);

                return new EnumerableResolution(
                    elementTypeNoNullable,
                    new EnumerableInfo(isListNullable, isElementNullable, elementTypeWithNullability, arraySymbol is not null),
                    isCyclic
                );
            }

            // Standard resolution
            var typeName = GeneratorHelpers.FullyQualifyTypeWithoutNullable(typeSymbol);
            var method = "Resolve";
            if (keyTypeName is not null)
            {
                method = GeneratorHelpers.IsNullableTypeSymbol(typeSymbol) ? "ResolveKeyedNullable" : "ResolveKeyed";
            }
            else if (GeneratorHelpers.IsNullableTypeSymbol(typeSymbol))
            {
                method = typeSymbol.IsValueType ? "ResolveNullableValue" : "ResolveNullable";
            }

            return new ServiceResolution(typeName, method, isCyclic, keyTypeName);
        }
    }
}
