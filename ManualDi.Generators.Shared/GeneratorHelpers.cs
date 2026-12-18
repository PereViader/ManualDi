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
        string? @namespace,
        string accessibility,
        string? typeParameters,
        string? typeParameterConstraints,
        string obsoleteText,
        bool isOpenGeneric)
    {
        public readonly INamedTypeSymbol Symbol = symbol;
        public readonly WellKnownTypes WellKnownTypes = wellKnownTypes;
        public readonly string ClassName = className;
        public readonly string FileName = fileName;
        public readonly string? Namespace = @namespace;
        public readonly string Accessibility = accessibility;
        public readonly string? TypeParameters = typeParameters;
        public readonly string? TypeParameterConstraints = typeParameterConstraints;
        public readonly string ObsoleteText = obsoleteText;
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

        public static bool TryGetTargetClassHeader(
            GeneratorAttributeSyntaxContext context,
            GeneratorVariant variant,
            bool isInjectable,
            string generatedClassSuffix,
            CancellationToken ct,
            out TargetClassHeader header)
        {
            if (context.TargetSymbol is not INamedTypeSymbol symbol)
            {
                header = default;
                return false;
            }

            var wellKnownTypes = new WellKnownTypes(context.SemanticModel.Compilation, variant);
            var targetAttribute = isInjectable ? wellKnownTypes.ManualDiInjectableAttribute : wellKnownTypes.ManualDiAttribute;
            if (!IsFirstAttributedDeclaration(symbol, context.TargetNode, targetAttribute, ct))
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

            var className = FullyQualifyTypeWithoutNullable(symbol);
            var fileName = FormatGeneratedTypeName(className, generatedClassSuffix);
            var allTypeParameters = GetAllTypeParameters(symbol);
            var typeParameters = allTypeParameters.Length > 0
                ? string.Join(", ", allTypeParameters.Select(x => FormatMemberName(x.Name)))
                : null;
            var obsoleteText = wellKnownTypes.IsSymbolObsolete(symbol) ? "[global::System.Obsolete]\r\n" : "";
            var typeParameterConstraints = GetTypeParameterConstraints(allTypeParameters);
            var @namespace = symbol.ContainingNamespace.IsGlobalNamespace ? null : symbol.ContainingNamespace.ToDisplayString();

            header = new TargetClassHeader(
                symbol: symbol,
                wellKnownTypes: wellKnownTypes,
                className: className,
                fileName: fileName,
                @namespace: @namespace,
                accessibility: GetAccessibilityString(accessibility),
                typeParameters: typeParameters,
                typeParameterConstraints: typeParameterConstraints,
                obsoleteText: obsoleteText,
                isOpenGeneric: allTypeParameters.Length > 0);
            return true;
        }

        private static readonly SymbolDisplayFormat FullyQualifiedWithNullabilityFormat =
            SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
                SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
                SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

        public static string FormatGeneratedTypeName(string className, string suffix)
        {
            var startIndex = className.StartsWith("global::", StringComparison.Ordinal) ? 8 : 0;
            var sb = new StringBuilder("ManualDi_", className.Length - startIndex + 20);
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
            return sb.ToString();
        }

        public static ImmutableArray<ITypeParameterSymbol> GetAllTypeParameters(INamedTypeSymbol symbol)
        {
            if (symbol.ContainingType is null)
            {
                return symbol.TypeParameters;
            }

            var chain = new List<INamedTypeSymbol>();
            var current = symbol;
            while (current is not null)
            {
                if (current.TypeParameters.Length > 0)
                {
                    chain.Add(current);
                }
                current = current.ContainingType;
            }

            if (chain.Count == 0)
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

            var chain = new List<INamedTypeSymbol>();
            var current = symbol;
            while (current is not null)
            {
                if (current.TypeArguments.Length > 0)
                {
                    chain.Add(current);
                }
                current = current.ContainingType;
            }

            if (chain.Count == 0)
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

        public static string FormatTypeArguments(ImmutableArray<ITypeSymbol> typeArguments)
        {
            if (typeArguments.Length == 0)
            {
                return string.Empty;
            }

            if (typeArguments.Length == 1)
            {
                return FullyQualifyTypeWithNullable(typeArguments[0]);
            }

            var sb = new StringBuilder();
            for (int i = 0; i < typeArguments.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(FullyQualifyTypeWithNullable(typeArguments[i]));
            }
            return sb.ToString();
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

        public static bool IsInternallyAccessible(Accessibility accessibility)
        {
            return accessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;
        }

        public static IMethodSymbol? GetInjectMethod(INamedTypeSymbol classSymbol)
        {
            IMethodSymbol? injectMethod = null;
            foreach (var member in classSymbol.GetMembers())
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

            var parameters = new List<Resolution>(injectMethod.Parameters.Length);
            foreach (var parameter in injectMethod.Parameters)
            {
                parameters.Add(CreateResolution(parameter, types, checkCyclic));
            }

            return parameters;
        }

        public static INamedTypeSymbol? FindAttributedBaseSymbol(INamedTypeSymbol classSymbol, INamedTypeSymbol? attributeSymbol)
        {
            if (attributeSymbol is null)
            {
                return null;
            }

            var currentBase = classSymbol.BaseType;
            int depth = 0;
            while (currentBase is not null && currentBase.SpecialType != SpecialType.System_Object && depth++ < 100)
            {
                if (HasAttribute(currentBase, attributeSymbol))
                {
                    return currentBase;
                }

                currentBase = currentBase.BaseType;
            }

            return null;
        }

        public static BaseTypeCall? CreateBaseTypeCall(INamedTypeSymbol? baseSymbol, string generatedClassSuffix)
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

            var baseClassName = FullyQualifyTypeWithoutNullable(baseSymbol.OriginalDefinition);
            var generatedClassName = FormatGeneratedTypeName(baseClassName, generatedClassSuffix);
            var allBaseTypeArguments = GetAllTypeArguments(baseSymbol);
            return new BaseTypeCall(generatedClassName, FormatTypeArguments(allBaseTypeArguments));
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

            var isCyclic = checkCyclic && types.HasCyclicDependencyAttribute(parameter);
            var resolution = CreateResolution(parameter.Type, parameter.GetAttributes(), types, isCyclic);
            if (parameter.RefKind == RefKind.Ref)
            {
                return new RefResolution(FullyQualifyTypeWithNullable(parameter.Type), resolution);
            }

            return resolution;
        }

        public static Resolution CreateResolution(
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

            string? keyTypeName = null;
            foreach (var attribute in attributes)
            {
                if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.KeyedAttribute))
                {
                    if (attribute.ConstructorArguments.Length > 0 && attribute.ConstructorArguments[0].Value is ITypeSymbol keyTypeSymbol)
                    {
                        keyTypeName = FullyQualifyTypeWithoutNullable(keyTypeSymbol);
                    }
                    break;
                }
            }

            // Enumerable check
            var arraySymbol = typeSymbol is IArrayTypeSymbol { Rank: 1 } arrayType ? arrayType.ElementType : null;
            var listGenericType = arraySymbol ?? types.TryGetEnumerableType(typeSymbol);

            if (listGenericType is not null)
            {
                var isListNullable = IsNullableTypeSymbol(typeSymbol);
                var elementTypeWithNullability = FullyQualifyTypeWithNullable(listGenericType);
                var elementTypeNoNullable = FullyQualifyTypeWithoutNullable(listGenericType);
                var isElementNullable = IsNullableTypeSymbol(listGenericType);

                return new EnumerableResolution(
                    elementTypeNoNullable,
                    new EnumerableInfo(isListNullable, isElementNullable, elementTypeWithNullability, arraySymbol is not null),
                    isCyclic
                );
            }

            // Standard resolution
            var typeName = FullyQualifyTypeWithoutNullable(typeSymbol);
            var isNullable = IsNullableTypeSymbol(typeSymbol);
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
    }
}
