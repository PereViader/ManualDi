using Microsoft.CodeAnalysis;

namespace ManualDi.Sync.Generators
{
    internal readonly struct WellKnownTypes(Compilation compilation)
    {
        public readonly INamedTypeSymbol? List = compilation.GetTypeByMetadataName("System.Collections.Generic.List`1");
        public readonly INamedTypeSymbol? IList = compilation.GetTypeByMetadataName("System.Collections.Generic.IList`1");
        public readonly INamedTypeSymbol? IReadOnlyList = compilation.GetTypeByMetadataName("System.Collections.Generic.IReadOnlyList`1");
        public readonly INamedTypeSymbol? IEnumerable = compilation.GetTypeByMetadataName("System.Collections.Generic.IEnumerable`1");
        public readonly INamedTypeSymbol? IReadOnlyCollection = compilation.GetTypeByMetadataName("System.Collections.Generic.IReadOnlyCollection`1");
        public readonly INamedTypeSymbol? ICollection = compilation.GetTypeByMetadataName("System.Collections.Generic.ICollection`1");
        public readonly INamedTypeSymbol? ManualDiAttribute = compilation.GetTypeByMetadataName("ManualDi.Sync.ManualDiAttribute");
        public readonly INamedTypeSymbol? ManualDiInjectableAttribute = compilation.GetTypeByMetadataName("ManualDi.Sync.ManualDiInjectableAttribute");
        public readonly INamedTypeSymbol? KeyedAttribute = compilation.GetTypeByMetadataName("ManualDi.Sync.KeyedAttribute");
        public readonly INamedTypeSymbol? ObsoleteAttribute = compilation.GetTypeByMetadataName("System.ObsoleteAttribute");
        public readonly INamedTypeSymbol? IDisposable = compilation.GetTypeByMetadataName("System.IDisposable");
        public readonly INamedTypeSymbol? DiContainer = compilation.GetTypeByMetadataName("ManualDi.Sync.IDiContainer");
        public readonly INamedTypeSymbol? CancellationToken = compilation.GetTypeByMetadataName("System.Threading.CancellationToken");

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

        public bool IsSymbolObsolete(ISymbol typeSymbol)
        {
            return GeneratorHelpers.HasAttribute(typeSymbol, ObsoleteAttribute);
        }

        public bool IsIDisposable(INamedTypeSymbol namedTypeSymbol)
        {
            foreach (var implementedInterface in namedTypeSymbol.AllInterfaces)
            {
                if (SymbolEqualityComparer.Default.Equals(implementedInterface, IDisposable))
                {
                    return true;
                }
            }
            return false;
        }

        public bool HasManualDiAttribute(INamedTypeSymbol symbol)
        {
            return GeneratorHelpers.HasAttribute(symbol, ManualDiAttribute);
        }

        public bool HasManualDiInjectableAttribute(INamedTypeSymbol symbol)
        {
            return GeneratorHelpers.HasAttribute(symbol, ManualDiInjectableAttribute);
        }
    }
}
