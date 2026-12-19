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

        public static bool HasSetsRequiredMembersAttribute(IMethodSymbol method, Compilation compilation)
        {
            if (method.GetAttributes().Length == 0)
            {
                return false;
            }

            var attributeSymbol = compilation.GetTypeByMetadataName("System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute");
            return HasAttribute(method, attributeSymbol);
        }

        public static bool TryGetRequiredMemberSymbols(
            INamedTypeSymbol classSymbol,
            Compilation compilation,
            bool collectValidMembers,
            out List<ISymbol>? validMembers,
            out ISymbol? invalidMember)
        {
            HashSet<IPropertySymbol>? overriddenProperties = null;
            HashSet<string>? derivedMemberNames = null;
            List<List<ISymbol>>? membersByLevel = null;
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

                    if (!HasAttribute(current, requiredMemberAttribute))
                    {
                        current = current.BaseType;
                        continue;
                    }
                }

                bool hasBaseType = current.BaseType is not null && current.BaseType.SpecialType != SpecialType.System_Object;
                List<ISymbol>? levelMembers = null;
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

        public const string ToolName = "ManualDi.Async.Generators";

        public static readonly string ToolVersion =
            typeof(GeneratorHelpers).Assembly.GetName().Version?.ToString() ?? "1.0.0.0";

        public static readonly string GeneratedCodeAttribute =
            $"[global::System.CodeDom.Compiler.GeneratedCode(\"{ToolName}\", \"{ToolVersion}\")]";

        public const string EditorBrowsableNeverAttribute =
            "[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]";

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

        /// <summary>
        /// Appends <c>[GeneratedCode]</c> and <c>[EditorBrowsable(EditorBrowsableState.Never)]</c> attributes when available in the target compilation.
        /// </summary>
        public static void AppendGeneratedCodeAttributes(
            StringBuilder sb,
            string indent,
            bool hasGeneratedCode,
            bool hasEditorBrowsable)
        {
            if (hasGeneratedCode)
            {
                sb.Append(indent);
                sb.AppendLine(GeneratedCodeAttribute);
            }

            if (hasEditorBrowsable)
            {
                sb.Append(indent);
                sb.AppendLine(EditorBrowsableNeverAttribute);
            }
        }

        /// <summary>
        /// Appends optional method attributes (<c>[MethodImpl(AggressiveInlining)]</c>, <c>[EditorBrowsable(Never)]</c>, and <c>[Obsolete]</c>) using <paramref name="indent"/>.
        /// </summary>
        public static void AppendMethodAttributes(
            StringBuilder sb,
            string indent,
            bool hasEditorBrowsable,
            bool isObsolete,
            bool aggressiveInlining = false)
        {
            if (aggressiveInlining)
            {
                sb.Append(indent);
                sb.AppendLine("[global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]");
            }

            if (hasEditorBrowsable)
            {
                sb.Append(indent);
                sb.AppendLine(EditorBrowsableNeverAttribute);
            }

            if (isObsolete)
            {
                sb.Append(indent);
                sb.AppendLine("[global::System.Obsolete]");
            }
        }
    }
}
