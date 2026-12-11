using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ManualDi.Async.Generators
{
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

            var sb = new StringBuilder();
            foreach (var typeParameter in typeParameters)
            {
                var constraints = new List<string>();
                if (typeParameter.HasReferenceTypeConstraint)
                {
                    constraints.Add(typeParameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated
                        ? "class?"
                        : "class");
                }
                if (typeParameter.HasUnmanagedTypeConstraint)
                {
                    constraints.Add("unmanaged");
                }
                else if (typeParameter.HasValueTypeConstraint)
                {
                    constraints.Add("struct");
                }
                if (typeParameter.HasNotNullConstraint)
                {
                    constraints.Add("notnull");
                }

                foreach (var constraintType in typeParameter.ConstraintTypes)
                {
                    constraints.Add(constraintType.ToDisplayString(FullyQualifiedWithNullabilityFormat));
                }

                if (typeParameter.HasConstructorConstraint)
                {
                    constraints.Add("new()");
                }

                if (constraints.Count > 0)
                {
                    sb.Append($" where {FormatMemberName(typeParameter.Name)} : {string.Join(", ", constraints)}");
                }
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
                Accessibility.Internal => "internal",
                Accessibility.Protected => "protected",
                Accessibility.Private => "private",
                Accessibility.Public => "public",
                _ => throw new ArgumentOutOfRangeException(nameof(accessibility), accessibility, null),
            };
        }

        public static Accessibility GetSymbolAccessibility(ISymbol symbol)
        {
            var visibility = symbol.DeclaredAccessibility;
            var currentSymbol = symbol.ContainingType;

            while (currentSymbol is not null)
            {
                var parentVisibility = currentSymbol.DeclaredAccessibility;
                if (parentVisibility < visibility)
                {
                    visibility = parentVisibility;
                }
                currentSymbol = currentSymbol.ContainingType;
            }

            return visibility;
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
            return method is
            {
                Name: "Inject",
                DeclaredAccessibility: Accessibility.Public or Accessibility.Internal,
                IsStatic: false
            };
        }

        /// <summary>
        /// Returns whether <paramref name="method"/> matches the ManualDi <c>Initialize</c> convention.
        /// </summary>
        public static bool IsInitializeMethodCandidate(IMethodSymbol method)
        {
            return method is
            {
                Name: "Initialize",
                DeclaredAccessibility: Accessibility.Public or Accessibility.Internal,
                ReturnsVoid: true,
                IsStatic: false,
                Parameters.Length: 0
            };
        }

        /// <summary>
        /// Selects the <c>Inject</c> method to emit on <paramref name="classSymbol"/>, skipping overrides already invoked virtually by an ancestor.
        /// </summary>
        public static IMethodSymbol? SelectInjectMethod(
            INamedTypeSymbol classSymbol,
            INamedTypeSymbol? attributeSymbol,
            bool walkThroughUnmarkedBases,
            bool hasBaseCall,
            int depth = 0)
        {
            if (depth >= 100)
            {
                return null;
            }

            IMethodSymbol? internalFallback = null;
            foreach (var member in classSymbol.GetMembers())
            {
                if (member is not IMethodSymbol method || !IsInjectMethodCandidate(method))
                {
                    continue;
                }

                // Skip overrides whose base slot is already invoked by an ancestor in the generated base-call chain.
                if (hasBaseCall &&
                    method.IsOverride &&
                    IsInjectOverrideInvokedByAncestor(classSymbol, method, attributeSymbol, walkThroughUnmarkedBases, depth))
                {
                    continue;
                }

                if (method.DeclaredAccessibility == Accessibility.Public)
                {
                    return method;
                }

                internalFallback ??= method;
            }

            return internalFallback;
        }

        /// <summary>
        /// Checks whether an overridden single-signature lifecycle method (<c>Initialize</c> or <c>InitializeAsync</c>) is already invoked virtually by an ancestor.
        /// </summary>
        public static bool IsSingleMethodOverrideInvokedByAncestor(
            INamedTypeSymbol classSymbol,
            IMethodSymbol method,
            INamedTypeSymbol? attributeSymbol,
            INamedTypeSymbol? requiredTaskSymbol = null)
        {
            var overridden = method.OverriddenMethod;
            var currentBase = classSymbol.BaseType;
            int overrideDepth = 0;
            int baseDepth = 0;

            while (overridden is not null && currentBase is not null && overrideDepth++ < 100)
            {
                var targetType = overridden.ContainingType;
                if (targetType is null)
                {
                    return false;
                }

                var ancestor = AdvanceToMatchingInvokedAncestor(
                    ref currentBase,
                    ref baseDepth,
                    targetType,
                    attributeSymbol,
                    walkThroughUnmarkedBases: false,
                    out _);

                if (ancestor is null)
                {
                    return false;
                }

                if (overridden.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal &&
                    (requiredTaskSymbol is null || IsTaskType(overridden.ReturnType, requiredTaskSymbol)))
                {
                    return true;
                }

                overridden = overridden.OverriddenMethod;
            }

            return false;
        }

        private static bool IsTaskType(ITypeSymbol type, INamedTypeSymbol taskSymbol)
        {
            return SymbolEqualityComparer.Default.Equals(type, taskSymbol) ||
                   (type is INamedTypeSymbol named && SymbolEqualityComparer.Default.Equals(named.ConstructedFrom, taskSymbol));
        }

        private static bool IsInjectOverrideInvokedByAncestor(
            INamedTypeSymbol classSymbol,
            IMethodSymbol method,
            INamedTypeSymbol? attributeSymbol,
            bool walkThroughUnmarkedBases,
            int depth)
        {
            var overridden = method.OverriddenMethod;
            var currentBase = classSymbol.BaseType;
            int overrideDepth = 0;
            int baseDepth = 0;

            while (overridden is not null && currentBase is not null && overrideDepth++ < 100)
            {
                var targetType = overridden.ContainingType;
                if (targetType is null)
                {
                    return false;
                }

                var ancestor = AdvanceToMatchingInvokedAncestor(
                    ref currentBase,
                    ref baseDepth,
                    targetType,
                    attributeSymbol,
                    walkThroughUnmarkedBases,
                    out var hasAttribute);

                if (ancestor is null)
                {
                    return false;
                }

                if (hasAttribute)
                {
                    var ancestorHasBaseCall = HasInvokedAncestor(ancestor, attributeSymbol, walkThroughUnmarkedBases);
                    var selectedOnAncestor = SelectInjectMethod(ancestor, attributeSymbol, walkThroughUnmarkedBases, ancestorHasBaseCall, depth + 1);
                    if (SymbolEqualityComparer.Default.Equals(selectedOnAncestor, overridden))
                    {
                        return true;
                    }
                }

                overridden = overridden.OverriddenMethod;
            }

            return false;
        }

        private static INamedTypeSymbol? AdvanceToMatchingInvokedAncestor(
            ref INamedTypeSymbol? currentBase,
            ref int baseDepth,
            INamedTypeSymbol targetType,
            INamedTypeSymbol? attributeSymbol,
            bool walkThroughUnmarkedBases,
            out bool hasAttribute)
        {
            while (currentBase is not null && currentBase.SpecialType != SpecialType.System_Object && baseDepth++ < 100)
            {
                hasAttribute = HasAttribute(currentBase, attributeSymbol);
                if (hasAttribute)
                {
                    if (GetSymbolAccessibility(currentBase) is not (Accessibility.Public or Accessibility.Internal))
                    {
                        currentBase = null;
                        return null;
                    }
                }
                else if (!walkThroughUnmarkedBases)
                {
                    currentBase = null;
                    return null;
                }

                var candidate = currentBase;
                currentBase = currentBase.BaseType;

                if (SymbolEqualityComparer.Default.Equals(candidate, targetType))
                {
                    return candidate;
                }
            }

            hasAttribute = false;
            return null;
        }

        private static bool HasInvokedAncestor(
            INamedTypeSymbol classSymbol,
            INamedTypeSymbol? attributeSymbol,
            bool walkThroughUnmarkedBases)
        {
            var currentBase = classSymbol.BaseType;
            int depth = 0;
            while (currentBase is not null && currentBase.SpecialType != SpecialType.System_Object && depth++ < 100)
            {
                if (HasAttribute(currentBase, attributeSymbol))
                {
                    return GetSymbolAccessibility(currentBase) is Accessibility.Public or Accessibility.Internal;
                }

                if (!walkThroughUnmarkedBases)
                {
                    return false;
                }

                currentBase = currentBase.BaseType;
            }

            return false;
        }
    }
}
