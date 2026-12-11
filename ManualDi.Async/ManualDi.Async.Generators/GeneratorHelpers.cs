using System;
using System.Collections.Generic;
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

        public static string? GetTypeParameterConstraints(INamedTypeSymbol symbol)
        {
            if (symbol.TypeParameters.Length == 0)
            {
                return null;
            }

            var sb = new StringBuilder();
            foreach (var typeParameter in symbol.TypeParameters)
            {
                var constraints = new List<string>();
                if (typeParameter.HasReferenceTypeConstraint)
                {
                    constraints.Add("class");
                }
                if (typeParameter.HasValueTypeConstraint)
                {
                    constraints.Add("struct");
                }
                if (typeParameter.HasNotNullConstraint)
                {
                    constraints.Add("notnull");
                }
                if (typeParameter.HasUnmanagedTypeConstraint)
                {
                    constraints.Add("unmanaged");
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
                if (parentVisibility < symbol.DeclaredAccessibility)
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
            if (typeParameters is null)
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
