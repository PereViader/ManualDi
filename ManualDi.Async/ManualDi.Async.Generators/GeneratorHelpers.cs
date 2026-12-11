using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ManualDi.Async.Generators
{
    internal static class GeneratorHelpers
    {
        // C# 11 SyntaxKind.FileKeyword (8449) is unavailable in Roslyn 4.3.0 used for Unity compatibility.
        private const SyntaxKind FileKeyword = (SyntaxKind)8449;
        private static readonly Func<INamedTypeSymbol, bool>? s_isFileLocal = CreateIsFileLocalAccessor();

        private static Func<INamedTypeSymbol, bool>? CreateIsFileLocalAccessor()
        {
            // INamedTypeSymbol.IsFileLocal was added in Roslyn 4.4; cache an open delegate so Roslyn 4.3 compiles cleanly while newer hosts detect file-local types with no reflection overhead per symbol.
            var property = typeof(INamedTypeSymbol).GetProperty("IsFileLocal", BindingFlags.Instance | BindingFlags.Public)
                ?? typeof(ITypeSymbol).GetProperty("IsFileLocal", BindingFlags.Instance | BindingFlags.Public);
            if (property?.GetGetMethod() is { } getMethod && property.PropertyType == typeof(bool))
            {
                return (Func<INamedTypeSymbol, bool>)Delegate.CreateDelegate(typeof(Func<INamedTypeSymbol, bool>), getMethod);
            }

            return null;
        }

        private static bool IsFileLocal(INamedTypeSymbol symbol)
        {
            return s_isFileLocal is not null && s_isFileLocal(symbol);
        }

        public static bool IsValidClassSyntax(SyntaxNode node, CancellationToken ct)
        {
            if (node is not ClassDeclarationSyntax classDeclarationSyntax)
            {
                return false;
            }

            foreach (var modifier in classDeclarationSyntax.Modifiers)
            {
                if (modifier.IsKind(SyntaxKind.StaticKeyword) || modifier.IsKind(FileKeyword))
                {
                    return false;
                }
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
                if (member is IMethodSymbol { Name: "Inject", IsStatic: false } method &&
                    IsInternallyAccessible(method.DeclaredAccessibility) &&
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

        public static Accessibility GetSymbolAccessibility(ISymbol symbol)
        {
            if (symbol is INamedTypeSymbol namedType && IsFileLocal(namedType))
            {
                return Accessibility.Private;
            }

            var visibility = NormalizeAccessibility(symbol.DeclaredAccessibility);
            var currentSymbol = symbol.ContainingType;

            while (currentSymbol is not null)
            {
                if (IsFileLocal(currentSymbol))
                {
                    return Accessibility.Private;
                }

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
    }
}
