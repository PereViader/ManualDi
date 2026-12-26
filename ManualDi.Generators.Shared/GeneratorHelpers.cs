using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ManualDi.Generators
{
    /// <summary>
    /// Transient metadata extracted from an attributed target class for downstream generator pipelines.
    /// </summary>
    internal readonly struct TargetClassHeader(
        INamedTypeSymbol symbol,
        WellKnownTypes wellKnownTypes,
        string className,
        string fileName,
        string accessibility,
        string? typeParameters,
        string? typeParameterConstraints,
        bool isObsolete,
        bool hasGeneratedCode,
        bool hasEditorBrowsable,
        bool isOpenGeneric)
    {
        public readonly INamedTypeSymbol Symbol = symbol;
        public readonly WellKnownTypes WellKnownTypes = wellKnownTypes;
        public readonly string ClassName = className;
        public readonly string FileName = fileName;
        public readonly string Accessibility = accessibility;
        public readonly string? TypeParameters = typeParameters;
        public readonly string? TypeParameterConstraints = typeParameterConstraints;
        public readonly bool IsObsolete = isObsolete;
        public readonly bool HasGeneratedCode = hasGeneratedCode;
        public readonly bool HasEditorBrowsable = hasEditorBrowsable;
        public readonly bool IsOpenGeneric = isOpenGeneric;
    }

    /// <summary>
    /// Shared Roslyn syntax, symbol, resolution, and formatting helpers used by ManualDi generators and analyzers.
    /// </summary>
    internal static class GeneratorHelpers
    {
        public static bool IsValidClassSyntax(SyntaxNode node, CancellationToken ct)
        {
            if (node is not ClassDeclarationSyntax classDeclarationSyntax)
            {
                return false;
            }

            if (classDeclarationSyntax.Modifiers.Any(SyntaxKind.StaticKeyword))
            {
                return false;
            }

            return true;
        }

        public static bool IsFirstAttributedDeclaration(
            INamedTypeSymbol symbol,
            SyntaxNode targetNode,
            INamedTypeSymbol? attributeSymbol,
            CancellationToken ct)
        {
            foreach (var attribute in symbol.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeSymbol))
                {
                    continue;
                }

                var declaringNode = attribute.ApplicationSyntaxReference?.GetSyntax(ct).Parent?.Parent;
                if (declaringNode is not null)
                {
                    return declaringNode == targetNode;
                }
            }

            return true;
        }

        public static bool CheckFirstDeclarationAndObsolete(
            INamedTypeSymbol symbol,
            SyntaxNode targetNode,
            INamedTypeSymbol? attributeSymbol,
            INamedTypeSymbol? obsoleteAttributeSymbol,
            CancellationToken ct,
            out bool isObsolete)
        {
            var isFirst = true;
            var foundFirst = false;
            isObsolete = false;

            foreach (var attribute in symbol.GetAttributes())
            {
                var attrClass = attribute.AttributeClass;
                if (!foundFirst && SymbolEqualityComparer.Default.Equals(attrClass, attributeSymbol))
                {
                    var declaringNode = attribute.ApplicationSyntaxReference?.GetSyntax(ct).Parent?.Parent;
                    if (declaringNode is not null)
                    {
                        isFirst = declaringNode == targetNode;
                        foundFirst = true;
                        if (!isFirst)
                        {
                            return false;
                        }
                    }
                }
                else if (obsoleteAttributeSymbol is not null &&
                         SymbolEqualityComparer.Default.Equals(attrClass, obsoleteAttributeSymbol))
                {
                    isObsolete = true;
                }
            }

            return isFirst;
        }

        public static bool TryGetTargetClassHeader(
            GeneratorAttributeSyntaxContext context,
            GeneratorVariant variant,
            bool isInjectable,
            string generatedClassSuffix,
            CancellationToken ct,
            out TargetClassHeader header)
        {
            if (context.TargetSymbol is not INamedTypeSymbol symbol || symbol.IsStatic)
            {
                header = default;
                return false;
            }

            var compilation = context.SemanticModel.Compilation;
            var wellKnownTypes = WellKnownTypes.Get(compilation, variant);
            var targetAttribute = isInjectable ? wellKnownTypes.ManualDiInjectableAttribute : wellKnownTypes.ManualDiAttribute;
            if (!CheckFirstDeclarationAndObsolete(symbol, context.TargetNode, targetAttribute, wellKnownTypes.ObsoleteAttribute, ct, out var isObsolete))
            {
                header = default;
                return false;
            }

            var accessibility = GetSymbolAccessibility(symbol);
            if (accessibility is not (Accessibility.Public or Accessibility.Internal))
            {
                header = default;
                return false;
            }

            var className = wellKnownTypes.GetFullyQualifiedClassName(symbol);
            var fileName = FormatGeneratedTypeName(className, generatedClassSuffix);
            var allTypeParameters = GetAllTypeParameters(symbol);
            var typeParameters = allTypeParameters.Length > 0
                ? string.Join(", ", allTypeParameters.Select(x => FormatMemberName(x.Name)))
                : null;
            var typeParameterConstraints = GetTypeParameterConstraints(allTypeParameters);

            header = new TargetClassHeader(
                symbol: symbol,
                wellKnownTypes: wellKnownTypes,
                className: className,
                fileName: fileName,
                accessibility: GetAccessibilityString(accessibility),
                typeParameters: typeParameters,
                typeParameterConstraints: typeParameterConstraints,
                isObsolete: isObsolete,
                hasGeneratedCode: wellKnownTypes.HasGeneratedCode,
                hasEditorBrowsable: wellKnownTypes.HasEditorBrowsable,
                isOpenGeneric: allTypeParameters.Length > 0);
            return true;
        }

        [ThreadStatic]
        private static StringBuilder? _cachedStringBuilder;

        public static StringBuilder AcquireStringBuilder(int initialCapacity = 1024)
        {
            var sb = _cachedStringBuilder;
            if (sb is not null)
            {
                _cachedStringBuilder = null;
                sb.Clear();
                return sb;
            }

            return new StringBuilder(initialCapacity);
        }

        public static string ReleaseStringBuilder(StringBuilder sb)
        {
            var result = sb.ToString();
            if (sb.Capacity <= 16384)
            {
                sb.Clear();
                _cachedStringBuilder = sb;
            }
            return result;
        }

        private static readonly SymbolDisplayFormat FullyQualifiedWithNullabilityFormat =
            SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
                SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
                SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

        public static string FormatGeneratedTypeName(string className, string suffix)
        {
            var startIndex = className.StartsWith("global::", StringComparison.Ordinal) ? 8 : 0;
            var sb = AcquireStringBuilder(className.Length - startIndex + 20);
            sb.Append("ManualDi_");
            for (int i = startIndex; i < className.Length; i++)
            {
                var c = className[i];
                switch (c)
                {
                    case '.':
                    case '<':
                    case ',':
                    case ':':
                        sb.Append('_');
                        break;
                    case '>':
                    case ' ':
                    case '@':
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }
            sb.Append(suffix);
            return ReleaseStringBuilder(sb);
        }

        public static ImmutableArray<ITypeParameterSymbol> GetAllTypeParameters(INamedTypeSymbol symbol)
        {
            if (symbol.ContainingType is null)
            {
                return symbol.TypeParameters;
            }

            var chain = GetGenericTypeChain(symbol);
            if (chain is null)
            {
                return ImmutableArray<ITypeParameterSymbol>.Empty;
            }

            var result = ImmutableArray.CreateBuilder<ITypeParameterSymbol>();
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                result.AddRange(chain[i].TypeParameters);
            }

            return result.ToImmutable();
        }

        public static ImmutableArray<ITypeSymbol> GetAllTypeArguments(INamedTypeSymbol symbol)
        {
            if (symbol.ContainingType is null)
            {
                return symbol.TypeArguments;
            }

            var chain = GetGenericTypeChain(symbol);
            if (chain is null)
            {
                return ImmutableArray<ITypeSymbol>.Empty;
            }

            var result = ImmutableArray.CreateBuilder<ITypeSymbol>();
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                result.AddRange(chain[i].TypeArguments);
            }

            return result.ToImmutable();
        }

        private static List<INamedTypeSymbol>? GetGenericTypeChain(INamedTypeSymbol symbol)
        {
            List<INamedTypeSymbol>? chain = null;
            var current = symbol;
            while (current is not null)
            {
                if (current.TypeParameters.Length > 0)
                {
                    chain ??= new List<INamedTypeSymbol>();
                    chain.Add(current);
                }
                current = current.ContainingType;
            }

            return chain;
        }

        public static string? GetTypeParameterConstraints(INamedTypeSymbol symbol)
        {
            return GetTypeParameterConstraints(GetAllTypeParameters(symbol));
        }

        public static string? GetTypeParameterConstraints(ImmutableArray<ITypeParameterSymbol> typeParameters)
        {
            if (typeParameters.Length == 0)
            {
                return null;
            }

            StringBuilder? sb = null;
            foreach (var typeParameter in typeParameters)
            {
                var hasConstraint = false;

                if (typeParameter.HasReferenceTypeConstraint)
                {
                    AppendConstraint(ref sb, typeParameter.Name, ref hasConstraint,
                        typeParameter.ReferenceTypeConstraintNullableAnnotation != NullableAnnotation.NotAnnotated
                            ? "class?"
                            : "class");
                }

                if (typeParameter.HasUnmanagedTypeConstraint)
                {
                    AppendConstraint(ref sb, typeParameter.Name, ref hasConstraint, "unmanaged");
                }
                else if (typeParameter.HasValueTypeConstraint)
                {
                    AppendConstraint(ref sb, typeParameter.Name, ref hasConstraint, "struct");
                }

                if (typeParameter.HasNotNullConstraint)
                {
                    AppendConstraint(ref sb, typeParameter.Name, ref hasConstraint, "notnull");
                }

                var constraintTypes = typeParameter.ConstraintTypes;
                var constraintNullableAnnotations = typeParameter.ConstraintNullableAnnotations;
                for (int i = 0; i < constraintTypes.Length; i++)
                {
                    var constraintType = constraintTypes[i];
                    var formatted = constraintType.ToDisplayString(FullyQualifiedWithNullabilityFormat);
                    AppendConstraint(ref sb, typeParameter.Name, ref hasConstraint, formatted);
                    if (i < constraintNullableAnnotations.Length &&
                        !formatted.EndsWith("?", StringComparison.Ordinal))
                    {
                        var annotation = constraintNullableAnnotations[i];
                        if (annotation == NullableAnnotation.Annotated ||
                            (annotation == NullableAnnotation.None && constraintType.IsReferenceType))
                        {
                            sb!.Append('?');
                        }
                    }
                }

                if (typeParameter.HasConstructorConstraint)
                {
                    AppendConstraint(ref sb, typeParameter.Name, ref hasConstraint, "new()");
                }
            }

            return sb?.ToString();
        }

        private static void AppendConstraint(ref StringBuilder? sb, string typeParameterName, ref bool hasConstraint, string constraint)
        {
            sb ??= new StringBuilder();
            if (!hasConstraint)
            {
                sb.Append(" where ");
                sb.Append(FormatMemberName(typeParameterName));
                sb.Append(" : ");
                hasConstraint = true;
            }
            else
            {
                sb.Append(", ");
            }
            sb.Append(constraint);
        }

        public static string FormatTypeArguments(ImmutableArray<ITypeSymbol> typeArguments, WellKnownTypes types)
        {
            if (typeArguments.Length == 0)
            {
                return string.Empty;
            }

            if (typeArguments.Length == 1)
            {
                return types.GetFullyQualifiedTypeWithNullable(typeArguments[0]);
            }

            var sb = AcquireStringBuilder(64);
            for (int i = 0; i < typeArguments.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(types.GetFullyQualifiedTypeWithNullable(typeArguments[i]));
            }
            return ReleaseStringBuilder(sb);
        }

        public static ITypeSymbol UnwrapNullable(ITypeSymbol typeSymbol, out bool isNullable)
        {
            if (typeSymbol.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
                typeSymbol is INamedTypeSymbol namedTypeSymbol)
            {
                isNullable = true;
                return namedTypeSymbol.TypeArguments[0];
            }

            if (typeSymbol.NullableAnnotation == NullableAnnotation.Annotated)
            {
                isNullable = true;
                return typeSymbol.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
            }

            isNullable = false;
            return typeSymbol;
        }

        public static string FullyQualifyTypeWithoutNullable(ITypeSymbol? typeSymbol)
        {
            if (typeSymbol is null)
            {
                return string.Empty;
            }

            var nonNullableType = GetNonNullableType(typeSymbol);
            if (nonNullableType is not null)
            {
                return nonNullableType.ToDisplayString(FullyQualifiedWithNullabilityFormat);
            }

            return typeSymbol.ToDisplayString(FullyQualifiedWithNullabilityFormat);
        }

        public static bool IsNullableTypeSymbol(ITypeSymbol? typeSymbol)
        {
            if (typeSymbol is null)
            {
                return false;
            }

            return typeSymbol.NullableAnnotation is NullableAnnotation.Annotated ||
                   typeSymbol.OriginalDefinition.SpecialType is SpecialType.System_Nullable_T;
        }

        public static ITypeSymbol? GetNonNullableType(ITypeSymbol? typeSymbol)
        {
            if (typeSymbol is null)
            {
                return null;
            }

            if (typeSymbol.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
                typeSymbol is INamedTypeSymbol namedTypeSymbol)
            {
                return namedTypeSymbol.TypeArguments[0];
            }

            if (typeSymbol.NullableAnnotation == NullableAnnotation.Annotated)
            {
                return typeSymbol.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
            }

            return null;
        }

        public static string FullyQualifyTypeWithNullable(ITypeSymbol typeSymbol)
        {
            return typeSymbol.ToDisplayString(FullyQualifiedWithNullabilityFormat);
        }

        public static string GetAccessibilityString(Accessibility accessibility)
        {
            return accessibility switch
            {
                Accessibility.Internal or Accessibility.ProtectedOrInternal => "internal",
                Accessibility.Protected => "protected",
                Accessibility.Private => "private",
                Accessibility.Public => "public",
                _ => throw new ArgumentOutOfRangeException(nameof(accessibility), accessibility, null),
            };
        }

        public static string FormatAccessibilityForDiagnostic(Accessibility accessibility)
        {
            return accessibility switch
            {
                Accessibility.Private => "private",
                Accessibility.ProtectedAndInternal => "private protected",
                Accessibility.Protected => "protected",
                Accessibility.Internal => "internal",
                Accessibility.ProtectedOrInternal => "protected internal",
                Accessibility.Public => "public",
                _ => "inaccessible",
            };
        }

        public static bool IsInternallyAccessible(Accessibility accessibility)
        {
            return accessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;
        }

        public static IMethodSymbol? GetBestConstructor(INamedTypeSymbol classSymbol)
        {
            IMethodSymbol? constructor = null;
            foreach (var c in classSymbol.Constructors)
            {
                if (c.IsStatic || c.MethodKind != MethodKind.Constructor)
                {
                    continue;
                }

                if (c.DeclaredAccessibility is Accessibility.Public)
                {
                    return c;
                }

                if (IsInternallyAccessible(c.DeclaredAccessibility) &&
                    (constructor is null || c.DeclaredAccessibility > constructor.DeclaredAccessibility))
                {
                    constructor = c;
                }
            }

            return constructor;
        }

        public static bool HasSetsRequiredMembersAttribute(IMethodSymbol method, WellKnownTypes types)
        {
            if (method.GetAttributes().Length == 0)
            {
                return false;
            }

            return HasAttribute(method, types.SetsRequiredMembersAttribute);
        }

        public static bool TryGetRequiredMemberSymbols(
            INamedTypeSymbol classSymbol,
            Compilation compilation,
            WellKnownTypes types,
            bool collectValidMembers,
            out List<ISymbol>? validMembers,
            out ISymbol? invalidMember)
        {
            HashSet<IPropertySymbol>? overriddenProperties = null;
            List<List<ISymbol>>? membersByLevel = null;

            var current = classSymbol;
            int depth = 0;
            while (current is not null && current.SpecialType != SpecialType.System_Object && depth++ < 100)
            {
                if (types.IsExternalType(current) && !types.ExternalHasRequiredMemberAttribute(current))
                {
                    current = current.BaseType;
                    continue;
                }

                bool isBaseLevel = depth > 1;
                List<ISymbol>? levelMembers = null;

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
                            if ((isBaseLevel && IsHiddenByDerivedMember(classSymbol, current, prop.Name)) ||
                                prop.IsIndexer ||
                                prop.SetMethod is null ||
                                !compilation.IsSymbolAccessibleWithin(prop, compilation.Assembly) ||
                                !compilation.IsSymbolAccessibleWithin(prop.SetMethod, compilation.Assembly) ||
                                !IsResolvableMemberType(prop.Type))
                            {
                                validMembers = null;
                                invalidMember = prop;
                                return false;
                            }

                            if (collectValidMembers)
                            {
                                levelMembers ??= new List<ISymbol>();
                                levelMembers.Add(prop);
                            }
                        }
                    }
                    else if (member is IFieldSymbol field && field.IsRequired)
                    {
                        if ((isBaseLevel && IsHiddenByDerivedMember(classSymbol, current, field.Name)) ||
                            field.IsReadOnly ||
                            !compilation.IsSymbolAccessibleWithin(field, compilation.Assembly) ||
                            !IsResolvableMemberType(field.Type))
                        {
                            validMembers = null;
                            invalidMember = field;
                            return false;
                        }

                        if (collectValidMembers)
                        {
                            levelMembers ??= new List<ISymbol>();
                            levelMembers.Add(field);
                        }
                    }
                }

                if (levelMembers is not null)
                {
                    membersByLevel ??= new List<List<ISymbol>>();
                    membersByLevel.Add(levelMembers);
                }

                current = current.BaseType;
            }

            invalidMember = null;
            if (membersByLevel is null)
            {
                validMembers = null;
                return true;
            }

            validMembers = new List<ISymbol>();
            for (int i = membersByLevel.Count - 1; i >= 0; i--)
            {
                validMembers.AddRange(membersByLevel[i]);
            }

            return true;
        }

        private static bool IsHiddenByDerivedMember(
            INamedTypeSymbol classSymbol,
            INamedTypeSymbol declaringBase,
            string memberName)
        {
            var derived = classSymbol;
            int depth = 0;
            while (derived is not null && !SymbolEqualityComparer.Default.Equals(derived, declaringBase) && depth++ < 100)
            {
                foreach (var member in derived.GetMembers(memberName))
                {
                    if (!member.IsStatic &&
                        !member.IsImplicitlyDeclared &&
                        member.DeclaredAccessibility != Accessibility.Private &&
                        member is IPropertySymbol or IFieldSymbol or IEventSymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary })
                    {
                        return true;
                    }
                }

                derived = derived.BaseType;
            }

            return false;
        }

        public static bool IsContainerOrCancellationToken(ITypeSymbol typeSymbol, WellKnownTypes types)
        {
            return (types.CancellationToken is not null && SymbolEqualityComparer.Default.Equals(typeSymbol, types.CancellationToken)) ||
                   (types.DiContainer is not null && SymbolEqualityComparer.Default.Equals(typeSymbol, types.DiContainer));
        }

        public static bool IsEnumerableType(ITypeSymbol typeSymbol, WellKnownTypes types)
        {
            return typeSymbol is IArrayTypeSymbol { Rank: 1 } ||
                   types.TryGetEnumerableType(typeSymbol) is not null;
        }

        public static Location GetAttributeLocation(AttributeData attribute, ISymbol fallbackSymbol, CancellationToken cancellationToken = default)
        {
            var syntaxLocation = attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation();
            if (syntaxLocation is not null)
            {
                return syntaxLocation;
            }

            return fallbackSymbol.Locations.Length > 0 ? fallbackSymbol.Locations[0] : Location.None;
        }

        public static IMethodSymbol? GetInjectMethod(INamedTypeSymbol classSymbol)
        {
            IMethodSymbol? injectMethod = null;
            foreach (var member in classSymbol.GetMembers("Inject"))
            {
                if (member is IMethodSymbol method &&
                    IsInjectMethodCandidate(method) &&
                    !IsVirtualOrOverride(method) &&
                    (injectMethod is null || method.DeclaredAccessibility > injectMethod.DeclaredAccessibility))
                {
                    injectMethod = method;
                    if (injectMethod.DeclaredAccessibility == Accessibility.Public)
                    {
                        break;
                    }
                }
            }

            return injectMethod;
        }

        public static EquatableArray<Resolution> GetInjectMethodParameters(
            INamedTypeSymbol classSymbol,
            WellKnownTypes types,
            bool checkCyclic)
        {
            var injectMethod = GetInjectMethod(classSymbol);
            if (injectMethod is null)
            {
                return default;
            }

            var injectParams = injectMethod.Parameters;
            if (injectParams.Length == 0)
            {
                return Array.Empty<Resolution>();
            }

            var parameters = new Resolution[injectParams.Length];
            for (int i = 0; i < injectParams.Length; i++)
            {
                parameters[i] = CreateResolution(injectParams[i], types, checkCyclic);
            }

            return parameters;
        }

        public static BaseTypeCall? CreateBaseTypeCall(INamedTypeSymbol? baseSymbol, string generatedClassSuffix, WellKnownTypes types)
        {
            if (baseSymbol is null)
            {
                return null;
            }

            var accessibility = GetSymbolAccessibility(baseSymbol);
            if (accessibility is not (Accessibility.Public or Accessibility.Internal))
            {
                return null;
            }

            var baseClassName = types.GetFullyQualifiedTypeWithoutNullable(baseSymbol.OriginalDefinition);
            var generatedClassName = FormatGeneratedTypeName(baseClassName, generatedClassSuffix);
            var allBaseTypeArguments = GetAllTypeArguments(baseSymbol);
            return new BaseTypeCall(generatedClassName, FormatTypeArguments(allBaseTypeArguments, types));
        }

        public static Resolution CreateResolution(
            IParameterSymbol parameter,
            WellKnownTypes types,
            bool checkCyclic)
        {
            if (parameter.RefKind == RefKind.Out)
            {
                return OutResolution.Instance;
            }

            var resolution = CreateResolution(parameter.Type, parameter.GetAttributes(), types, checkCyclic);
            if (parameter.RefKind == RefKind.Ref)
            {
                return new RefResolution(types.GetFullyQualifiedTypeWithNullable(parameter.Type), resolution);
            }

            return resolution;
        }

        public static Resolution CreateResolution(
            ITypeSymbol typeSymbol,
            ImmutableArray<AttributeData> attributes,
            WellKnownTypes types,
            bool checkCyclic = false)
        {
            if (typeSymbol.TypeKind == TypeKind.Struct &&
                SymbolEqualityComparer.Default.Equals(typeSymbol, types.CancellationToken))
            {
                return CancellationTokenResolution.Instance;
            }

            if (typeSymbol.TypeKind == TypeKind.Interface &&
                SymbolEqualityComparer.Default.Equals(typeSymbol, types.DiContainer))
            {
                return ContainerResolution.Instance;
            }

            string? keyTypeName = null;
            bool isCyclic = false;
            if (!attributes.IsEmpty)
            {
                foreach (var attribute in attributes)
                {
                    var attrClass = attribute.AttributeClass;
                    if (keyTypeName is null && SymbolEqualityComparer.Default.Equals(attrClass, types.KeyedAttribute))
                    {
                        if (attribute.ConstructorArguments.Length > 0 && attribute.ConstructorArguments[0].Value is ITypeSymbol keyTypeSymbol)
                        {
                            keyTypeName = types.GetFullyQualifiedTypeWithoutNullable(keyTypeSymbol);
                        }
                        if (!checkCyclic)
                        {
                            break;
                        }
                    }
                    else if (checkCyclic && !isCyclic && SymbolEqualityComparer.Default.Equals(attrClass, types.CyclicDependencyAttribute))
                    {
                        isCyclic = true;
                        if (keyTypeName is not null)
                        {
                            break;
                        }
                    }
                }
            }

            // Enumerable check
            var arraySymbol = typeSymbol is IArrayTypeSymbol { Rank: 1 } arrayType ? arrayType.ElementType : null;
            var isInvariant = false;
            var listGenericType = arraySymbol ?? types.TryGetEnumerableType(typeSymbol, out isInvariant);

            if (listGenericType is not null)
            {
                UnwrapNullable(typeSymbol, out var isListNullable);
                var elementTypeWithNullability = types.GetFullyQualifiedTypeWithNullable(listGenericType);
                var elementNonNullable = UnwrapNullable(listGenericType, out var isElementNullable);
                var elementTypeNoNullable = types.GetFullyQualifiedTypeWithNullable(elementNonNullable);
                var requiresElementConversion = isElementNullable && (isInvariant || !elementNonNullable.IsReferenceType);

                return new EnumerableResolution(
                    elementTypeNoNullable,
                    new EnumerableInfo(isListNullable, requiresElementConversion, elementTypeWithNullability, arraySymbol is not null),
                    isCyclic,
                    keyTypeName
                );
            }

            // Standard resolution
            var nonNullableType = UnwrapNullable(typeSymbol, out var isNullable);
            var typeName = types.GetFullyQualifiedTypeWithNullable(nonNullableType);
            var method = keyTypeName is not null
                ? (isNullable ? "ResolveKeyedNullable" : "ResolveKeyed")
                : (isNullable ? "ResolveNullable" : "Resolve");

            return new ServiceResolution(typeName, method, isCyclic, keyTypeName);
        }

        public static Accessibility GetSymbolAccessibility(ISymbol symbol)
        {
            var visibility = NormalizeAccessibility(symbol.DeclaredAccessibility);
            var currentSymbol = symbol.ContainingType;

            while (currentSymbol is not null)
            {
                var parentVisibility = NormalizeAccessibility(currentSymbol.DeclaredAccessibility);
                if (parentVisibility < visibility)
                {
                    visibility = parentVisibility;
                }
                currentSymbol = currentSymbol.ContainingType;
            }

            return visibility;
        }

        private static Accessibility NormalizeAccessibility(Accessibility accessibility)
        {
            // Top-level static generated classes cannot expose protected internal members; emit internal instead.
            return accessibility == Accessibility.ProtectedOrInternal
                ? Accessibility.Internal
                : accessibility;
        }

        public static bool HasAttribute(ISymbol symbol, INamedTypeSymbol? attributeSymbol)
        {
            if (attributeSymbol is null)
            {
                return false;
            }

            foreach (var attribute in symbol.GetAttributes())
            {
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeSymbol))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsResolvableMemberType(ITypeSymbol type)
        {
            return type.TypeKind is not (TypeKind.Pointer or TypeKind.FunctionPointer) && !type.IsRefLikeType;
        }

        public static string FormatMemberName(string name)
        {
            return SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;
        }

        public static string GetDefaultImplTypeParameterName(string? typeParameters)
        {
            if (typeParameters is null || !typeParameters.Contains("TDefaultImpl"))
            {
                return "TDefaultImpl";
            }

            var existing = new HashSet<string>(StringComparer.Ordinal);
            foreach (var part in typeParameters.Split(','))
            {
                existing.Add(part.Trim());
            }

            var candidate = "TDefaultImpl";
            int suffix = 0;
            while (existing.Contains(candidate))
            {
                candidate = $"TDefaultImpl_{suffix++}";
            }

            return candidate;
        }

        /// <summary>
        /// Returns whether <paramref name="method"/> matches the ManualDi <c>Inject</c> convention.
        /// </summary>
        public static bool IsInjectMethodCandidate(IMethodSymbol method)
        {
            return method is { Name: "Inject", ReturnsVoid: true, IsStatic: false, IsGenericMethod: false } &&
                   IsInternallyAccessible(method.DeclaredAccessibility);
        }

        /// <summary>
        /// Returns whether <paramref name="method"/> matches the ManualDi <c>Initialize</c> convention.
        /// </summary>
        public static bool IsInitializeMethodCandidate(IMethodSymbol method)
        {
            return method is
            {
                Name: "Initialize",
                ReturnsVoid: true,
                IsStatic: false,
                IsGenericMethod: false,
                Parameters.Length: 0
            } && IsInternallyAccessible(method.DeclaredAccessibility);
        }

        /// <summary>
        /// Returns whether <paramref name="method"/> is declared <c>virtual</c>, <c>abstract</c>, or <c>override</c>.
        /// </summary>
        public static bool IsVirtualOrOverride(IMethodSymbol method)
        {
            return method.IsVirtual || method.IsAbstract || method.IsOverride;
        }

        /// <summary>
        /// Returns whether <paramref name="method"/> matches the ManualDi <c>InitializeAsync</c> convention.
        /// </summary>
        public static bool IsInitializeAsyncMethodCandidate(IMethodSymbol method, WellKnownTypes types)
        {
            return method is
            {
                Name: "InitializeAsync",
                IsStatic: false,
                IsGenericMethod: false,
                Parameters.Length: 1
            } && IsInternallyAccessible(method.DeclaredAccessibility)
              && method.Parameters[0].RefKind == RefKind.None
              && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, types.CancellationToken)
              && types.IsTask(method.ReturnType);
        }

        /// <summary>
        /// Returns whether the metadata type named <paramref name="fullyQualifiedMetadataName"/> exists and is accessible from <paramref name="compilation"/>.
        /// </summary>
        public static bool HasAccessibleType(Compilation compilation, string fullyQualifiedMetadataName)
        {
            var symbol = compilation.GetTypeByMetadataName(fullyQualifiedMetadataName);
            return symbol is not null && compilation.IsSymbolAccessibleWithin(symbol, compilation.Assembly);
        }

        /// <summary>
        /// Returns whether <see cref="System.CodeDom.Compiler.GeneratedCodeAttribute"/> is defined and accessible in <paramref name="compilation"/>.
        /// </summary>
        public static bool HasGeneratedCodeAttribute(Compilation compilation)
        {
            return HasAccessibleType(compilation, "System.CodeDom.Compiler.GeneratedCodeAttribute");
        }

        /// <summary>
        /// Returns whether <see cref="System.ComponentModel.EditorBrowsableAttribute"/> and <see cref="System.ComponentModel.EditorBrowsableState"/> are defined and accessible in <paramref name="compilation"/>.
        /// </summary>
        public static bool HasEditorBrowsableAttribute(Compilation compilation)
        {
            return HasAccessibleType(compilation, "System.ComponentModel.EditorBrowsableAttribute") &&
                   HasAccessibleType(compilation, "System.ComponentModel.EditorBrowsableState");
        }
    }
}
