using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ManualDi.Generators
{
    /// <summary>
    /// Shared analyzer implementation for <c>[ManualDi]</c>, <c>[ManualDiInjectable]</c>, <c>[Keyed]</c>,
    /// and <c>[CyclicDependency]</c> diagnostics (<c>MDI001</c>–<c>MDI011</c>).
    /// </summary>
    internal static partial class ManualDiLifecycleAnalyzerCore
    {
        public static void RegisterCompilationStart(AnalysisContext context, GeneratorVariant variant)
        {
            context.RegisterCompilationStartAction(compilationContext =>
            {
                var types = WellKnownTypes.Get(compilationContext.Compilation, variant);
                if (types.ManualDiAttribute is null &&
                    types.ManualDiInjectableAttribute is null &&
                    types.KeyedAttribute is null &&
                    types.CyclicDependencyAttribute is null)
                {
                    return;
                }

                compilationContext.RegisterSymbolAction(
                    symbolContext => AnalyzeNamedType(symbolContext, types, variant),
                    SymbolKind.NamedType);

                if (types.KeyedAttribute is not null || types.CyclicDependencyAttribute is not null)
                {
                    compilationContext.RegisterOperationAction(
                        opContext => AnalyzeOperation(opContext, types),
                        OperationKind.AnonymousFunction,
                        OperationKind.LocalFunction);
                }
            });
        }

        private static void AnalyzeNamedType(SymbolAnalysisContext context, WellKnownTypes types, GeneratorVariant variant)
        {
            if (context.Symbol is not INamedTypeSymbol typeSymbol ||
                typeSymbol.TypeKind == TypeKind.Enum)
            {
                return;
            }

            var isRecord = typeSymbol.TypeKind == TypeKind.Class && typeSymbol.IsRecord;
            var isClass = typeSymbol.TypeKind == TypeKind.Class && !typeSymbol.IsRecord;
            var hasManualDi = isClass && types.HasManualDiAttribute(typeSymbol);
            var hasManualDiInjectable = isClass && types.HasManualDiInjectableAttribute(typeSymbol);
            var isAttributedClass = hasManualDi || hasManualDiInjectable;
            Accessibility? classAccessibility = null;
            var isClassSkipped = false;
            var isSkippedRecord = false;

            if (isRecord &&
                (types.HasManualDiAttribute(typeSymbol) || types.HasManualDiInjectableAttribute(typeSymbol)))
            {
                isClassSkipped = true;
                isSkippedRecord = true;
                context.ReportDiagnostic(Diagnostic.Create(
                    RecordTypeNotSupported,
                    GetPrimaryLocation(typeSymbol),
                    typeSymbol.Name));
            }
            else if (isAttributedClass)
            {
                if (typeSymbol.IsStatic)
                {
                    isClassSkipped = true;
                    context.ReportDiagnostic(Diagnostic.Create(
                        StaticClassNotSupported,
                        GetPrimaryLocation(typeSymbol),
                        typeSymbol.Name));
                }
                else
                {
                    var accessibility = GeneratorHelpers.GetSymbolAccessibility(typeSymbol);
                    classAccessibility = accessibility;
                    if (accessibility is not (Accessibility.Public or Accessibility.Internal))
                    {
                        isClassSkipped = true;
                        context.ReportDiagnostic(Diagnostic.Create(
                            InaccessibleClassSkipped,
                            GetPrimaryLocation(typeSymbol),
                            typeSymbol.Name,
                            GeneratorHelpers.FormatAccessibilityForDiagnostic(accessibility)));
                    }
                }
            }

            var selectedConstructor = hasManualDi && !typeSymbol.IsAbstract && !typeSymbol.IsStatic
                ? GeneratorHelpers.GetBestConstructor(typeSymbol)
                : null;
            var selectedInjectMethod = isAttributedClass && !typeSymbol.IsStatic
                ? GeneratorHelpers.GetInjectMethod(typeSymbol)
                : null;

            AnalyzeMemberAndParameterAttributes(
                context,
                typeSymbol,
                hasManualDi,
                isAttributedClass,
                isClassSkipped,
                isSkippedRecord,
                ref classAccessibility,
                selectedConstructor,
                selectedInjectMethod,
                types);

            if (!isAttributedClass || isClassSkipped)
            {
                return;
            }

            AnalyzeConstructors(context, typeSymbol, hasManualDi, selectedConstructor);
            AnalyzeLifecycleMethods(context, typeSymbol, hasManualDi, selectedInjectMethod, types, variant);
            AnalyzeRequiredMembers(context, typeSymbol, hasManualDi, selectedConstructor, types);
        }

        private static void AnalyzeOperation(OperationAnalysisContext context, WellKnownTypes types)
        {
            IMethodSymbol? method = context.Operation switch
            {
                IAnonymousFunctionOperation anonymous => anonymous.Symbol,
                ILocalFunctionOperation localFunction => localFunction.Symbol,
                _ => null,
            };

            if (method is null)
            {
                return;
            }

            foreach (var parameter in method.Parameters)
            {
                foreach (var attribute in parameter.GetAttributes())
                {
                    if (types.KeyedAttribute is not null &&
                        SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.KeyedAttribute))
                    {
                        ValidateKeyedTypeArgument(context, attribute, parameter);
                    }
                    else if (types.CyclicDependencyAttribute is not null &&
                             SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.CyclicDependencyAttribute))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            InvalidCyclicDependencyPlacement,
                            GeneratorHelpers.GetAttributeLocation(attribute, parameter, context.CancellationToken),
                            parameter.Name,
                            "it is only supported on the selected Inject method of a [ManualDi] type"));
                    }
                }
            }
        }

        private static void AnalyzeMemberAndParameterAttributes(
            SymbolAnalysisContext context,
            INamedTypeSymbol typeSymbol,
            bool hasManualDi,
            bool isAttributedClass,
            bool isClassSkipped,
            bool isSkippedRecord,
            ref Accessibility? classAccessibility,
            IMethodSymbol? selectedConstructor,
            IMethodSymbol? selectedInjectMethod,
            WellKnownTypes types)
        {
            if (types.KeyedAttribute is null && types.CyclicDependencyAttribute is null)
            {
                return;
            }

            if (typeSymbol.TypeKind is not (TypeKind.Interface or TypeKind.Delegate))
            {
                foreach (var constructor in typeSymbol.Constructors)
                {
                    if (constructor.IsStatic || constructor.MethodKind != MethodKind.Constructor)
                    {
                        continue;
                    }

                    AnalyzeConstructorParameterAttributes(
                        context,
                        typeSymbol,
                        constructor,
                        hasManualDi,
                        isSkippedRecord,
                        selectedConstructor,
                        types);
                }
            }

            foreach (var member in typeSymbol.GetMembers())
            {
                switch (member)
                {
                    case IPropertySymbol property:
                        AnalyzePropertyKeyedAttributes(
                            context,
                            typeSymbol,
                            property,
                            hasManualDi,
                            isClassSkipped,
                            ref classAccessibility,
                            selectedConstructor,
                            types);
                        break;

                    case IFieldSymbol field when types.KeyedAttribute is not null:
                        AnalyzeFieldKeyedAttributes(
                            context,
                            typeSymbol,
                            field,
                            hasManualDi,
                            isClassSkipped,
                            ref classAccessibility,
                            selectedConstructor,
                            types);
                        break;

                    case IMethodSymbol { MethodKind: MethodKind.Ordinary } method:
                        AnalyzeMethodParameterAttributes(
                            context,
                            method,
                            hasManualDi,
                            isAttributedClass,
                            isSkippedRecord,
                            selectedInjectMethod,
                            types);
                        break;
                }
            }
        }

        private static void AnalyzePropertyKeyedAttributes(
            SymbolAnalysisContext context,
            INamedTypeSymbol typeSymbol,
            IPropertySymbol property,
            bool hasManualDi,
            bool isClassSkipped,
            ref Accessibility? classAccessibility,
            IMethodSymbol? selectedConstructor,
            WellKnownTypes types)
        {
            if (types.KeyedAttribute is not null)
            {
                foreach (var attribute in property.GetAttributes())
                {
                    if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.KeyedAttribute))
                    {
                        continue;
                    }

                    ValidateKeyedTypeArgument(context, attribute, property);

                    var isAccessibleSettable = !property.IsIndexer &&
                                               property.SetMethod is not null &&
                                               (hasManualDi && isClassSkipped
                                                   ? GeneratorHelpers.IsInternallyAccessible(property.DeclaredAccessibility) &&
                                                     GeneratorHelpers.IsInternallyAccessible(property.SetMethod.DeclaredAccessibility)
                                                   : context.Compilation.IsSymbolAccessibleWithin(property, context.Compilation.Assembly) &&
                                                     context.Compilation.IsSymbolAccessibleWithin(property.SetMethod, context.Compilation.Assembly));

                    ValidateKeyedMemberPlacement(
                        context,
                        typeSymbol,
                        property,
                        property.Type,
                        property.IsStatic,
                        property.IsRequired,
                        isAccessibleSettable,
                        hasManualDi,
                        isClassSkipped,
                        ref classAccessibility,
                        selectedConstructor,
                        types,
                        attribute);
                }
            }

            if (property.IsIndexer)
            {
                foreach (var parameter in property.Parameters)
                {
                    foreach (var attribute in parameter.GetAttributes())
                    {
                        if (types.KeyedAttribute is not null &&
                            SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.KeyedAttribute))
                        {
                            ValidateKeyedTypeArgument(context, attribute, parameter);
                            context.ReportDiagnostic(Diagnostic.Create(
                                InvalidKeyedAttributePlacement,
                                GeneratorHelpers.GetAttributeLocation(attribute, parameter, context.CancellationToken),
                                parameter.Name,
                                "indexer parameters are not resolved by ManualDi"));
                        }
                        else if (types.CyclicDependencyAttribute is not null &&
                                 SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.CyclicDependencyAttribute))
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                InvalidCyclicDependencyPlacement,
                                GeneratorHelpers.GetAttributeLocation(attribute, parameter, context.CancellationToken),
                                parameter.Name,
                                "indexer parameters are not resolved by ManualDi"));
                        }
                    }
                }
            }
        }

        private static void AnalyzeFieldKeyedAttributes(
            SymbolAnalysisContext context,
            INamedTypeSymbol typeSymbol,
            IFieldSymbol field,
            bool hasManualDi,
            bool isClassSkipped,
            ref Accessibility? classAccessibility,
            IMethodSymbol? selectedConstructor,
            WellKnownTypes types)
        {
            foreach (var attribute in field.GetAttributes())
            {
                if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.KeyedAttribute))
                {
                    continue;
                }

                ValidateKeyedTypeArgument(context, attribute, field);

                var isAccessibleSettable = !field.IsReadOnly &&
                                           (hasManualDi && isClassSkipped
                                               ? GeneratorHelpers.IsInternallyAccessible(field.DeclaredAccessibility)
                                               : context.Compilation.IsSymbolAccessibleWithin(field, context.Compilation.Assembly));

                ValidateKeyedMemberPlacement(
                    context,
                    typeSymbol,
                    field,
                    field.Type,
                    field.IsStatic,
                    field.IsRequired,
                    isAccessibleSettable,
                    hasManualDi,
                    isClassSkipped,
                    ref classAccessibility,
                    selectedConstructor,
                    types,
                    attribute);
            }
        }

        private static void ValidateKeyedMemberPlacement(
            SymbolAnalysisContext context,
            INamedTypeSymbol typeSymbol,
            ISymbol member,
            ITypeSymbol memberType,
            bool isStatic,
            bool isRequired,
            bool isAccessibleSettable,
            bool hasManualDi,
            bool isClassSkipped,
            ref Accessibility? classAccessibility,
            IMethodSymbol? selectedConstructor,
            WellKnownTypes types,
            AttributeData attribute)
        {
            string? reason = null;
            if (isStatic || !isRequired)
            {
                reason = "only required settable properties and non-readonly fields are injected by ManualDi";
            }
            else if (!isAccessibleSettable)
            {
                reason = "the member or its setter is not accessible or writable by ManualDi";
            }
            else if (!GeneratorHelpers.IsResolvableMemberType(memberType))
            {
                reason = "the member type cannot be resolved as a generic type argument";
            }
            else if (GeneratorHelpers.IsContainerOrCancellationToken(memberType, types))
            {
                reason = "IDiContainer and CancellationToken types cannot be keyed";
            }
            else if (!hasManualDi)
            {
                if (typeSymbol.TypeKind != TypeKind.Class ||
                    typeSymbol.IsRecord ||
                    typeSymbol.IsStatic ||
                    typeSymbol.IsSealed ||
                    (classAccessibility ??= GeneratorHelpers.GetSymbolAccessibility(typeSymbol)) is not (Accessibility.Public or Accessibility.Internal))
                {
                    reason = $"declaring type '{typeSymbol.Name}' cannot participate in [ManualDi] FromConstructor generation";
                }
            }
            else if (!isClassSkipped &&
                     typeSymbol.IsSealed &&
                     (selectedConstructor is null ||
                      GeneratorHelpers.HasSetsRequiredMembersAttribute(selectedConstructor, types)))
            {
                reason = selectedConstructor is null
                    ? $"sealed type '{typeSymbol.Name}' has no accessible constructor for FromConstructor generation"
                    : $"the selected constructor on sealed type '{typeSymbol.Name}' has [SetsRequiredMembers]";
            }

            if (reason is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    InvalidKeyedAttributePlacement,
                    GeneratorHelpers.GetAttributeLocation(attribute, member, context.CancellationToken),
                    member.Name,
                    reason));
            }
        }

        private static void AnalyzeConstructorParameterAttributes(
            SymbolAnalysisContext context,
            INamedTypeSymbol typeSymbol,
            IMethodSymbol constructor,
            bool hasManualDi,
            bool isSkippedRecord,
            IMethodSymbol? selectedConstructor,
            WellKnownTypes types)
        {
            var isSelectedConstructor = SymbolEqualityComparer.Default.Equals(constructor, selectedConstructor);

            foreach (var parameter in constructor.Parameters)
            {
                foreach (var attribute in parameter.GetAttributes())
                {
                    if (types.KeyedAttribute is not null &&
                        SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.KeyedAttribute))
                    {
                        ValidateKeyedTypeArgument(context, attribute, parameter);

                        string? reason = null;
                        if (!hasManualDi)
                        {
                            reason = isSkippedRecord
                                ? $"record type '{typeSymbol.Name}' is skipped by ManualDi source generation"
                                : $"'{typeSymbol.Name}' is not marked with [ManualDi]";
                        }
                        else if (typeSymbol.IsAbstract)
                        {
                            reason = $"'{typeSymbol.Name}' is abstract and FromConstructor is not generated";
                        }
                        else if (parameter.RefKind == RefKind.Out ||
                                 GeneratorHelpers.IsContainerOrCancellationToken(parameter.Type, types))
                        {
                            reason = "out, IDiContainer, and CancellationToken parameters cannot be keyed";
                        }
                        else if (!isSelectedConstructor)
                        {
                            reason = "this constructor is not selected by ManualDi";
                        }

                        if (reason is not null)
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                InvalidKeyedAttributePlacement,
                                GeneratorHelpers.GetAttributeLocation(attribute, parameter, context.CancellationToken),
                                parameter.Name,
                                reason));
                        }
                    }
                    else if (types.CyclicDependencyAttribute is not null &&
                             SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.CyclicDependencyAttribute))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            InvalidCyclicDependencyPlacement,
                            GeneratorHelpers.GetAttributeLocation(attribute, parameter, context.CancellationToken),
                            parameter.Name,
                            "it is not supported on constructor parameters; move the dependency to Inject"));
                    }
                }
            }
        }

        private static void AnalyzeMethodParameterAttributes(
            SymbolAnalysisContext context,
            IMethodSymbol method,
            bool hasManualDi,
            bool isAttributedClass,
            bool isSkippedRecord,
            IMethodSymbol? selectedInjectMethod,
            WellKnownTypes types)
        {
            var isSelectedInjectMethod = SymbolEqualityComparer.Default.Equals(method, selectedInjectMethod);

            foreach (var parameter in method.Parameters)
            {
                foreach (var attribute in parameter.GetAttributes())
                {
                    if (types.KeyedAttribute is not null &&
                        SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.KeyedAttribute))
                    {
                        ValidateKeyedTypeArgument(context, attribute, parameter);

                        if (isAttributedClass)
                        {
                            string? reason = null;
                            if (hasManualDi && method.Name is "Initialize" or "InitializeAsync")
                            {
                                reason = $"{method.Name} does not resolve dependencies";
                            }
                            else if (method.Name == "Inject")
                            {
                                if (parameter.RefKind == RefKind.Out ||
                                    GeneratorHelpers.IsContainerOrCancellationToken(parameter.Type, types))
                                {
                                    reason = "out, IDiContainer, and CancellationToken parameters cannot be keyed";
                                }
                                else if (!isSelectedInjectMethod &&
                                         !(GeneratorHelpers.IsInjectMethodCandidate(method) && GeneratorHelpers.IsVirtualOrOverride(method)))
                                {
                                    reason = "this Inject method is not selected by ManualDi";
                                }
                            }

                            if (reason is not null)
                            {
                                context.ReportDiagnostic(Diagnostic.Create(
                                    InvalidKeyedAttributePlacement,
                                    GeneratorHelpers.GetAttributeLocation(attribute, parameter, context.CancellationToken),
                                    parameter.Name,
                                    reason));
                            }
                        }
                    }
                    else if (types.CyclicDependencyAttribute is not null &&
                             SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, types.CyclicDependencyAttribute))
                    {
                        string? reason = null;
                        if (!hasManualDi)
                        {
                            reason = isSkippedRecord
                                ? $"record type '{method.ContainingType.Name}' is skipped by ManualDi source generation"
                                : "it is only supported on [ManualDi] types";
                        }
                        else if (method.Name != "Inject")
                        {
                            reason = "it is only supported on the selected Inject method";
                        }
                        else if (parameter.RefKind == RefKind.Out ||
                                 GeneratorHelpers.IsContainerOrCancellationToken(parameter.Type, types))
                        {
                            reason = "it cannot be used on out, IDiContainer, or CancellationToken parameters";
                        }
                        else if (!isSelectedInjectMethod &&
                                 !(GeneratorHelpers.IsInjectMethodCandidate(method) && GeneratorHelpers.IsVirtualOrOverride(method)))
                        {
                            reason = "it is only supported on the selected Inject method";
                        }

                        if (reason is not null)
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                InvalidCyclicDependencyPlacement,
                                GeneratorHelpers.GetAttributeLocation(attribute, parameter, context.CancellationToken),
                                parameter.Name,
                                reason));
                        }
                    }
                }
            }
        }

        private static void ValidateKeyedTypeArgument(
            SymbolAnalysisContext context,
            AttributeData attribute,
            ISymbol targetSymbol)
        {
            if (TryGetInvalidKeyedTypeDisplay(attribute, out var display))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    InvalidKeyedTypeArgument,
                    GeneratorHelpers.GetAttributeLocation(attribute, targetSymbol, context.CancellationToken),
                    display));
            }
        }

        private static void ValidateKeyedTypeArgument(
            OperationAnalysisContext context,
            AttributeData attribute,
            ISymbol targetSymbol)
        {
            if (TryGetInvalidKeyedTypeDisplay(attribute, out var display))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    InvalidKeyedTypeArgument,
                    GeneratorHelpers.GetAttributeLocation(attribute, targetSymbol, context.CancellationToken),
                    display));
            }
        }

        private static bool TryGetInvalidKeyedTypeDisplay(AttributeData attribute, out string display)
        {
            if (attribute.ConstructorArguments.Length != 1)
            {
                display = string.Empty;
                return false;
            }

            var arg = attribute.ConstructorArguments[0];
            if (arg.Kind == TypedConstantKind.Error || (!arg.IsNull && arg.Kind != TypedConstantKind.Type))
            {
                display = string.Empty;
                return false;
            }

            if (arg.Value is not ITypeSymbol keyType)
            {
                display = "null";
                return true;
            }

            if (keyType.TypeKind == TypeKind.Error)
            {
                display = string.Empty;
                return false;
            }

            if (IsValidKeyedTypeArgument(keyType))
            {
                display = string.Empty;
                return false;
            }

            display = keyType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
            return true;
        }

        private static bool IsValidKeyedTypeArgument(ITypeSymbol keyType)
        {
            if (keyType is ITypeParameterSymbol typeParameter)
            {
                return typeParameter.HasValueTypeConstraint || typeParameter.HasUnmanagedTypeConstraint;
            }

            if (keyType is INamedTypeSymbol { IsUnboundGenericType: true })
            {
                return false;
            }

            return keyType.IsValueType &&
                   !keyType.IsRefLikeType &&
                   keyType.SpecialType != SpecialType.System_Void &&
                   keyType.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T;
        }

        private static void AnalyzeConstructors(
            SymbolAnalysisContext context,
            INamedTypeSymbol typeSymbol,
            bool hasManualDi,
            IMethodSymbol? selectedConstructor)
        {
            if (!hasManualDi || typeSymbol.IsAbstract || selectedConstructor is null)
            {
                return;
            }

            var selectedSignature = FormatCallableSignature(typeSymbol, selectedConstructor);
            foreach (var constructor in typeSymbol.Constructors)
            {
                if (constructor.IsStatic ||
                    constructor.MethodKind != MethodKind.Constructor ||
                    !GeneratorHelpers.IsInternallyAccessible(constructor.DeclaredAccessibility) ||
                    SymbolEqualityComparer.Default.Equals(constructor, selectedConstructor))
                {
                    continue;
                }

                context.ReportDiagnostic(Diagnostic.Create(
                    AmbiguousConstructor,
                    GetPrimaryLocation(constructor),
                    FormatCallableSignature(typeSymbol, constructor),
                    typeSymbol.Name,
                    selectedSignature));
            }
        }

        private static void AnalyzeLifecycleMethods(
            SymbolAnalysisContext context,
            INamedTypeSymbol typeSymbol,
            bool hasManualDi,
            IMethodSymbol? selectedInjectMethod,
            WellKnownTypes types,
            GeneratorVariant variant)
        {
            string? selectedInjectSignature = selectedInjectMethod is not null
                ? FormatCallableSignature(typeSymbol, selectedInjectMethod)
                : null;

            foreach (var member in typeSymbol.GetMembers())
            {
                if (member is not IMethodSymbol { MethodKind: MethodKind.Ordinary } method)
                {
                    continue;
                }

                if (method.Name == "Inject")
                {
                    if (GeneratorHelpers.IsInjectMethodCandidate(method))
                    {
                        if (GeneratorHelpers.IsVirtualOrOverride(method))
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                VirtualLifecycleMethodNotSupported,
                                GetPrimaryLocation(method),
                                method.Name,
                                typeSymbol.Name));
                        }
                        else if (selectedInjectMethod is not null &&
                                 !SymbolEqualityComparer.Default.Equals(method, selectedInjectMethod))
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                MultipleInjectMethods,
                                GetPrimaryLocation(method),
                                FormatCallableSignature(typeSymbol, method),
                                typeSymbol.Name,
                                selectedInjectSignature!));
                        }
                    }
                    else if (!IsProtectedAccessibility(method.DeclaredAccessibility))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            SkippedLifecycleMethod,
                            GetPrimaryLocation(method),
                            method.Name,
                            typeSymbol.Name,
                            GetInjectSkipReason(method)));
                    }
                }
                else if (hasManualDi && method.Name == "Initialize")
                {
                    if (GeneratorHelpers.IsInitializeMethodCandidate(method))
                    {
                        if (GeneratorHelpers.IsVirtualOrOverride(method))
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                VirtualLifecycleMethodNotSupported,
                                GetPrimaryLocation(method),
                                method.Name,
                                typeSymbol.Name));
                        }
                    }
                    else if (!IsProtectedAccessibility(method.DeclaredAccessibility))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            SkippedLifecycleMethod,
                            GetPrimaryLocation(method),
                            method.Name,
                            typeSymbol.Name,
                            GetInitializeSkipReason(method)));
                    }
                }
                else if (hasManualDi && method.Name == "InitializeAsync")
                {
                    if (!variant.SupportsInitializeAsync)
                    {
                        if (!IsProtectedAccessibility(method.DeclaredAccessibility))
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                SkippedLifecycleMethod,
                                GetPrimaryLocation(method),
                                method.Name,
                                typeSymbol.Name,
                                "ManualDi.Sync does not support InitializeAsync; use synchronous Initialize() or ManualDi.Async"));
                        }
                    }
                    else if (GeneratorHelpers.IsInitializeAsyncMethodCandidate(method, types))
                    {
                        if (GeneratorHelpers.IsVirtualOrOverride(method))
                        {
                            context.ReportDiagnostic(Diagnostic.Create(
                                VirtualLifecycleMethodNotSupported,
                                GetPrimaryLocation(method),
                                method.Name,
                                typeSymbol.Name));
                        }
                    }
                    else if (!IsProtectedAccessibility(method.DeclaredAccessibility))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            SkippedLifecycleMethod,
                            GetPrimaryLocation(method),
                            method.Name,
                            typeSymbol.Name,
                            GetInitializeAsyncSkipReason(method, types)));
                    }
                }
            }
        }

        private static void AnalyzeRequiredMembers(
            SymbolAnalysisContext context,
            INamedTypeSymbol typeSymbol,
            bool hasManualDi,
            IMethodSymbol? selectedConstructor,
            WellKnownTypes types)
        {
            if (!hasManualDi ||
                typeSymbol.IsAbstract ||
                selectedConstructor is null ||
                GeneratorHelpers.HasSetsRequiredMembersAttribute(selectedConstructor, types))
            {
                return;
            }

            if (!GeneratorHelpers.TryGetRequiredMemberSymbols(
                    typeSymbol,
                    context.Compilation,
                    types,
                    collectValidMembers: false,
                    out _,
                    out var invalidMember) &&
                invalidMember is not null)
            {
                var location = SymbolEqualityComparer.Default.Equals(invalidMember.ContainingType, typeSymbol)
                    ? GetPrimaryLocation(invalidMember)
                    : GetPrimaryLocation(typeSymbol);

                context.ReportDiagnostic(Diagnostic.Create(
                    FromConstructorSkippedDueToRequiredMember,
                    location,
                    typeSymbol.Name,
                    invalidMember.Name));
            }
        }

        private static bool IsProtectedAccessibility(Accessibility accessibility)
        {
            return accessibility is Accessibility.Protected or Accessibility.ProtectedAndInternal;
        }

        private static string? TryGetCommonSkipReason(IMethodSymbol method)
        {
            if (method.IsStatic)
            {
                return "static methods are not supported";
            }

            if (method.DeclaredAccessibility == Accessibility.Private)
            {
                return "private methods are not accessible; make it public or internal";
            }

            if (method.IsGenericMethod)
            {
                return "generic methods are not supported";
            }

            return null;
        }

        private static string GetInjectSkipReason(IMethodSymbol method)
        {
            return TryGetCommonSkipReason(method) ??
                   $"it returns '{method.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}'; Inject must return void";
        }

        private static string GetInitializeSkipReason(IMethodSymbol method)
        {
            var common = TryGetCommonSkipReason(method);
            if (common is not null)
            {
                return common;
            }

            if (!method.ReturnsVoid)
            {
                return $"it returns '{method.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}'; Initialize must return void";
            }

            return "Initialize must take no parameters";
        }

        private static string GetInitializeAsyncSkipReason(IMethodSymbol method, WellKnownTypes types)
        {
            var common = TryGetCommonSkipReason(method);
            if (common is not null)
            {
                return common;
            }

            if (!types.IsTask(method.ReturnType))
            {
                return $"it returns '{method.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}'; InitializeAsync must return Task";
            }

            return "InitializeAsync must accept a single by-value CancellationToken parameter";
        }

        private static string FormatCallableSignature(INamedTypeSymbol typeSymbol, IMethodSymbol method)
        {
            var name = method.MethodKind == MethodKind.Constructor ? typeSymbol.Name : method.Name;
            if (method.Parameters.Length == 0)
            {
                return name + "()";
            }

            var sb = new StringBuilder();
            sb.Append(name);
            sb.Append('(');
            for (int i = 0; i < method.Parameters.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                var param = method.Parameters[i];
                switch (param.RefKind)
                {
                    case RefKind.Ref:
                        sb.Append("ref ");
                        break;
                    case RefKind.Out:
                        sb.Append("out ");
                        break;
                    case RefKind.In:
                        sb.Append("in ");
                        break;
                }

                sb.Append(param.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
            }

            sb.Append(')');
            return sb.ToString();
        }

        private static Location GetPrimaryLocation(ISymbol symbol)
        {
            return symbol.Locations.Length > 0 ? symbol.Locations[0] : Location.None;
        }
    }
}
