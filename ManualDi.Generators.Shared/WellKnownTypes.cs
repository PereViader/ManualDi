using Microsoft.CodeAnalysis;

namespace ManualDi.Generators
{
    /// <summary>
    /// Caches resolved Roslyn symbol references for well-known framework and ManualDi types within a compilation.
    /// </summary>
    internal readonly struct WellKnownTypes(Compilation compilation, GeneratorVariant variant)
    {
        public readonly INamedTypeSymbol? List = compilation.GetTypeByMetadataName("System.Collections.Generic.List`1");
        public readonly INamedTypeSymbol? IList = compilation.GetTypeByMetadataName("System.Collections.Generic.IList`1");
        public readonly INamedTypeSymbol? IReadOnlyList = compilation.GetTypeByMetadataName("System.Collections.Generic.IReadOnlyList`1");
        public readonly INamedTypeSymbol? IEnumerable = compilation.GetTypeByMetadataName("System.Collections.Generic.IEnumerable`1");
        public readonly INamedTypeSymbol? IReadOnlyCollection = compilation.GetTypeByMetadataName("System.Collections.Generic.IReadOnlyCollection`1");
        public readonly INamedTypeSymbol? ICollection = compilation.GetTypeByMetadataName("System.Collections.Generic.ICollection`1");
        public readonly INamedTypeSymbol? ManualDiAttribute = compilation.GetTypeByMetadataName(variant.ManualDiAttributeMetadataName);
        public readonly INamedTypeSymbol? ManualDiInjectableAttribute = compilation.GetTypeByMetadataName(variant.ManualDiInjectableAttributeMetadataName);
        public readonly INamedTypeSymbol? KeyedAttribute = compilation.GetTypeByMetadataName(variant.KeyedAttributeMetadataName);
        public readonly INamedTypeSymbol? ObsoleteAttribute = compilation.GetTypeByMetadataName("System.ObsoleteAttribute");
        public readonly INamedTypeSymbol? IDisposable = compilation.GetTypeByMetadataName("System.IDisposable");
        public readonly INamedTypeSymbol? IAsyncDisposable = variant.SupportsAsyncDisposable
            ? compilation.GetTypeByMetadataName("System.IAsyncDisposable")
            : null;
        public readonly INamedTypeSymbol? DiContainer = compilation.GetTypeByMetadataName(variant.DiContainerMetadataName);
        public readonly INamedTypeSymbol? CancellationToken = compilation.GetTypeByMetadataName("System.Threading.CancellationToken");
        public readonly INamedTypeSymbol? Task = variant.SupportsInitializeAsync
            ? compilation.GetTypeByMetadataName("System.Threading.Tasks.Task")
            : null;
        public readonly INamedTypeSymbol? CyclicDependencyAttribute = variant.CyclicDependencyAttributeMetadataName is not null
            ? compilation.GetTypeByMetadataName(variant.CyclicDependencyAttributeMetadataName)
            : null;

        public ITypeSymbol? TryGetEnumerableType(ITypeSymbol typeSymbol)
        {
            if (typeSymbol is INamedTypeSymbol namedTypeSymbol)
            {
                if (SymbolEqualityComparer.Default.Equals(namedTypeSymbol.OriginalDefinition, List) ||
                    SymbolEqualityComparer.Default.Equals(namedTypeSymbol.OriginalDefinition, IReadOnlyList) ||
                    SymbolEqualityComparer.Default.Equals(namedTypeSymbol.OriginalDefinition, IList) ||
                    SymbolEqualityComparer.Default.Equals(namedTypeSymbol.OriginalDefinition, ICollection) ||
                    SymbolEqualityComparer.Default.Equals(namedTypeSymbol.OriginalDefinition, IReadOnlyCollection) ||
                    SymbolEqualityComparer.Default.Equals(namedTypeSymbol.OriginalDefinition, IEnumerable))
                {
                    return namedTypeSymbol.TypeArguments[0];
                }
            }
            return null;
        }

        public bool HasManualDiAttribute(INamedTypeSymbol symbol)
        {
            return GeneratorHelpers.HasAttribute(symbol, ManualDiAttribute);
        }

        public bool HasManualDiInjectableAttribute(INamedTypeSymbol symbol)
        {
            return GeneratorHelpers.HasAttribute(symbol, ManualDiInjectableAttribute);
        }

        public bool IsSymbolObsolete(ISymbol typeSymbol)
        {
            return GeneratorHelpers.HasAttribute(typeSymbol, ObsoleteAttribute);
        }

        public bool IsDisposable(INamedTypeSymbol namedTypeSymbol)
        {
            foreach (var implementedInterface in namedTypeSymbol.AllInterfaces)
            {
                if (SymbolEqualityComparer.Default.Equals(implementedInterface, IDisposable) ||
                    (IAsyncDisposable is not null && SymbolEqualityComparer.Default.Equals(implementedInterface, IAsyncDisposable)))
                {
                    return true;
                }
            }
            return false;
        }

        public bool HasCyclicDependencyAttribute(IParameterSymbol parameter)
        {
            return GeneratorHelpers.HasAttribute(parameter, CyclicDependencyAttribute);
        }

        public bool IsTask(ITypeSymbol type)
        {
            if (Task is null || type.TypeKind != TypeKind.Class || type.SpecialType != SpecialType.None)
            {
                return false;
            }

            var current = type;
            while (current is not null && current.SpecialType == SpecialType.None)
            {
                if (SymbolEqualityComparer.Default.Equals(current, Task))
                {
                    return true;
                }

                current = current.BaseType;
            }

            return false;
        }
    }
}
