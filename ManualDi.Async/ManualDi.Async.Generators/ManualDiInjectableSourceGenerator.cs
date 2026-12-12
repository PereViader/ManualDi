using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace ManualDi.Async.Generators
{
    [Generator]
    public partial class ManualDiInjectableSourceGenerator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var classData = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    "ManualDi.Async.ManualDiInjectableAttribute",
                    GeneratorHelpers.IsValidClassSyntax,
                    GetClassData)
                .Where(x => x is not null);

            context.RegisterSourceOutput(classData, static (spc, data) => GenerateInjector(spc, data!));

            var assemblyFlags = context.CompilationProvider.Select(static (compilation, _) =>
            {
                var moduleInitializerSymbol = compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.ModuleInitializerAttribute");
                var hasModuleInitializer = moduleInitializerSymbol is not null && compilation.IsSymbolAccessibleWithin(moduleInitializerSymbol, compilation.Assembly);

                return new AssemblyFlags(
                    HasModuleInitializer: hasModuleInitializer,
                    HasUnityPreserve: compilation.GetTypeByMetadataName("UnityEngine.Scripting.PreserveAttribute") is not null,
                    HasUnityRuntimeInitialize: compilation.GetTypeByMetadataName("UnityEngine.RuntimeInitializeOnLoadMethodAttribute") is not null
                );
            });

            var registrationData = assemblyFlags.Combine(classData.Collect());
            context.RegisterSourceOutput(registrationData, static (spc, tuple) => GenerateRegistration(spc, tuple.Left, tuple.Right!));
        }

        private static ClassData? GetClassData(GeneratorAttributeSyntaxContext context, CancellationToken ct)
        {
            if (context.TargetSymbol is not INamedTypeSymbol symbol)
            {
                return null;
            }

            var wellKnownTypes = new WellKnownTypes(context.SemanticModel.Compilation);
            if (!GeneratorHelpers.IsFirstAttributedDeclaration(symbol, context.TargetNode, wellKnownTypes.ManualDiInjectableAttribute, ct))
            {
                return null;
            }

            var accessibility = GeneratorHelpers.GetSymbolAccessibility(symbol);
            if (accessibility is not (Accessibility.Public or Accessibility.Internal))
            {
                return null;
            }

            var className = GeneratorHelpers.FullyQualifyTypeWithoutNullable(symbol);
            var injectorClassName = GeneratorHelpers.FormatGeneratedTypeName(className, "_Injector");
            var fileName = injectorClassName;

            var allTypeParameters = GeneratorHelpers.GetAllTypeParameters(symbol);
            var typeParameters = allTypeParameters.Length > 0
                ? string.Join(", ", allTypeParameters.Select(x => GeneratorHelpers.FormatMemberName(x.Name)))
                : null;

            var obsoleteText = wellKnownTypes.IsSymbolObsolete(symbol) ? "[global::System.Obsolete]\r\n" : "";
            var injectParameters = GetInjectMethodParameters(symbol, wellKnownTypes);
            var baseTypeCall = GetBaseInjectableCall(symbol, wellKnownTypes);
            var typeParameterConstraints = GeneratorHelpers.GetTypeParameterConstraints(allTypeParameters);
            var hasUnityPreserve = context.SemanticModel.Compilation.GetTypeByMetadataName("UnityEngine.Scripting.PreserveAttribute") is not null;

            return new ClassData(
                FileName: fileName,
                ClassName: className,
                InjectorClassName: injectorClassName,
                Namespace: symbol.ContainingNamespace.IsGlobalNamespace ? null : symbol.ContainingNamespace.ToDisplayString(),
                Accessibility: GeneratorHelpers.GetAccessibilityString(accessibility),
                TypeParameters: typeParameters,
                TypeParameterConstraints: typeParameterConstraints,
                ObsoleteText: obsoleteText,
                InjectMethodParameters: injectParameters,
                BaseTypeCall: baseTypeCall,
                IsAbstract: symbol.IsAbstract,
                IsOpenGeneric: allTypeParameters.Length > 0,
                HasUnityPreserve: hasUnityPreserve
            );
        }

        private static EquatableArray<Resolution> GetInjectMethodParameters(INamedTypeSymbol classSymbol, WellKnownTypes types)
        {
            var injectMethod = classSymbol
                .GetMembers()
                .OfType<IMethodSymbol>()
                .Where(x => x is { Name: "Inject", DeclaredAccessibility: Accessibility.Public or Accessibility.Internal, IsStatic: false, IsGenericMethod: false })
                .OrderByDescending(x => x.DeclaredAccessibility)
                .FirstOrDefault();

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

        private static BaseTypeCall? GetBaseInjectableCall(INamedTypeSymbol symbol, WellKnownTypes types)
        {
            var currentBase = symbol.BaseType;
            int depth = 0;
            while (currentBase != null && depth++ < 100)
            {
                if (currentBase.SpecialType == SpecialType.System_Object)
                {
                    return null;
                }

                if (types.HasManualDiInjectableAttribute(currentBase))
                {
                    var accessibility = GeneratorHelpers.GetSymbolAccessibility(currentBase);
                    if (accessibility is not (Accessibility.Public or Accessibility.Internal))
                    {
                        return null;
                    }

                    var baseClassName = GeneratorHelpers.FullyQualifyTypeWithoutNullable(currentBase.OriginalDefinition);
                    var baseInjectorClassName = GeneratorHelpers.FormatGeneratedTypeName(baseClassName, "_Injector");
                    var allBaseTypeArguments = GeneratorHelpers.GetAllTypeArguments(currentBase);
                    var typeArguments = new List<string>(allBaseTypeArguments.Length);
                    foreach (var typeArgument in allBaseTypeArguments)
                    {
                        typeArguments.Add(GeneratorHelpers.FullyQualifyTypeWithNullable(typeArgument));
                    }

                    return new BaseTypeCall(baseInjectorClassName, string.Join(", ", typeArguments));
                }

                currentBase = currentBase.BaseType;
            }

            return null;
        }

        private static Resolution CreateResolution(IParameterSymbol parameter, WellKnownTypes types)
        {
            if (parameter.RefKind == RefKind.Out)
            {
                return OutResolution.Instance;
            }

            var resolution = CreateResolution(parameter.Type, parameter.GetAttributes(), types);
            if (parameter.RefKind == RefKind.Ref)
            {
                return new RefResolution(GeneratorHelpers.FullyQualifyTypeWithNullable(parameter.Type), resolution);
            }

            return resolution;
        }

        private static Resolution CreateResolution(ITypeSymbol typeSymbol, System.Collections.Immutable.ImmutableArray<AttributeData> attributes, WellKnownTypes types)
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
            var arraySymbol = typeSymbol is IArrayTypeSymbol { Rank: 1 } arrayType ? arrayType.ElementType : null;
            var listGenericType = arraySymbol ?? types.TryGetEnumerableType(typeSymbol);

            if (listGenericType is not null)
            {
                var isListNullable = GeneratorHelpers.IsNullableTypeSymbol(typeSymbol);
                var elementTypeWithNullability = GeneratorHelpers.FullyQualifyTypeWithNullable(listGenericType);
                var elementTypeNoNullable = GeneratorHelpers.FullyQualifyTypeWithoutNullable(listGenericType);
                var isElementNullable = GeneratorHelpers.IsNullableTypeSymbol(listGenericType);

                return new EnumerableResolution(
                    elementTypeNoNullable,
                    new EnumerableInfo(isListNullable, isElementNullable, elementTypeWithNullability, arraySymbol is not null)
                );
            }

            // Standard resolution
            var typeName = GeneratorHelpers.FullyQualifyTypeWithoutNullable(typeSymbol);
            var method = "Resolve";
            if (keyTypeName is not null)
            {
                if (GeneratorHelpers.IsNullableTypeSymbol(typeSymbol))
                {
                    method = typeSymbol.IsValueType
                        ? "ResolveKeyedNullableValue"
                        : typeSymbol.IsReferenceType
                            ? "ResolveKeyedNullable"
                            : "ResolveKeyedNullableUnconstrained";
                }
                else
                {
                    method = "ResolveKeyed";
                }
            }
            else if (GeneratorHelpers.IsNullableTypeSymbol(typeSymbol))
            {
                method = typeSymbol.IsValueType
                    ? "ResolveNullableValue"
                    : typeSymbol.IsReferenceType
                        ? "ResolveNullable"
                        : "ResolveNullableUnconstrained";
            }

            return new ServiceResolution(typeName, method, keyTypeName);
        }
    }
}
