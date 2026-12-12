using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ManualDi.Async.Generators
{
    internal sealed record DiagnosticInfo(
        string MethodName,
        string ClassName,
        bool HasLocation,
        string FilePath,
        TextSpan TextSpan,
        LinePositionSpan LineSpan)
    {
        public static DiagnosticInfo Create(IMethodSymbol method, INamedTypeSymbol classSymbol)
        {
            var location = method.Locations.Length > 0 ? method.Locations[0] : Location.None;
            var hasLocation = location != Location.None;
            var lineSpan = hasLocation ? location.GetLineSpan() : default;
            return new DiagnosticInfo(
                MethodName: method.Name,
                ClassName: classSymbol.Name,
                HasLocation: hasLocation,
                FilePath: lineSpan.Path ?? string.Empty,
                TextSpan: hasLocation ? location.SourceSpan : default,
                LineSpan: lineSpan.Span);
        }

        public Diagnostic ToDiagnostic()
        {
            var location = HasLocation
                ? Location.Create(FilePath, TextSpan, LineSpan)
                : Location.None;

            return Diagnostic.Create(
                GeneratorHelpers.VirtualLifecycleMethodNotSupported,
                location,
                MethodName,
                ClassName);
        }
    }

    internal static class GeneratorHelpers
    {
#pragma warning disable RS2008
        public static readonly DiagnosticDescriptor VirtualLifecycleMethodNotSupported = new DiagnosticDescriptor(
            id: "MDI001",
            title: "ManualDi lifecycle methods cannot be virtual, abstract, or override",
            messageFormat: "Method '{0}' on '{1}' cannot be virtual, abstract, or override. Use non-virtual methods instead.",
            category: "ManualDi",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);
#pragma warning restore RS2008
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
        /// Returns whether <paramref name="method"/> is declared <c>virtual</c>, <c>abstract</c>, or <c>override</c>.
        /// </summary>
        public static bool IsVirtualOrOverride(IMethodSymbol method)
        {
            return method.IsVirtual || method.IsAbstract || method.IsOverride;
        }

        /// <summary>
        /// Selects the non-virtual <c>Inject</c> method to emit on <paramref name="classSymbol"/> and records diagnostics for any virtual, abstract, or override <c>Inject</c> candidates.
        /// </summary>
        public static IMethodSymbol? SelectInjectMethod(
            INamedTypeSymbol classSymbol,
            ref List<DiagnosticInfo>? diagnostics)
        {
            IMethodSymbol? publicMethod = null;
            IMethodSymbol? internalFallback = null;
            foreach (var member in classSymbol.GetMembers())
            {
                if (member is not IMethodSymbol method || !IsInjectMethodCandidate(method))
                {
                    continue;
                }

                if (IsVirtualOrOverride(method))
                {
                    diagnostics ??= new List<DiagnosticInfo>();
                    diagnostics.Add(DiagnosticInfo.Create(method, classSymbol));
                    continue;
                }

                if (method.DeclaredAccessibility == Accessibility.Public)
                {
                    publicMethod ??= method;
                }
                else
                {
                    internalFallback ??= method;
                }
            }

            return publicMethod ?? internalFallback;
        }
    }
}
