using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ManualDi.Generators
{
    /// <summary>
    /// Caches resolved Roslyn symbol references, compilation flags, display names, and external metadata lookups
    /// for well-known framework and ManualDi types within a compilation.
    /// </summary>
    internal sealed class WellKnownTypes
    {
        private static readonly ConditionalWeakTable<Compilation, WellKnownTypes> SyncCache = new();
        private static readonly ConditionalWeakTable<Compilation, WellKnownTypes> AsyncCache = new();

        public static WellKnownTypes Get(Compilation compilation, GeneratorVariant variant)
        {
            return ReferenceEquals(variant, GeneratorVariant.Async)
                ? AsyncCache.GetValue(compilation, static c => new WellKnownTypes(c, GeneratorVariant.Async))
                : SyncCache.GetValue(compilation, static c => new WellKnownTypes(c, GeneratorVariant.Sync));
        }

        public readonly INamedTypeSymbol? ManualDiAttribute;
        public readonly INamedTypeSymbol? ManualDiInjectableAttribute;
        public readonly INamedTypeSymbol? KeyedAttribute;
        public readonly INamedTypeSymbol? ObsoleteAttribute;
        public readonly INamedTypeSymbol? IAsyncDisposable;
        public readonly INamedTypeSymbol? DiContainer;
        public readonly INamedTypeSymbol? CancellationToken;
        public readonly INamedTypeSymbol? Task;
        public readonly INamedTypeSymbol? CyclicDependencyAttribute;
        public readonly INamedTypeSymbol? RequiredMemberAttribute;
        public readonly INamedTypeSymbol? SetsRequiredMembersAttribute;
        public readonly bool HasUnityPreserve;
        public readonly bool HasUnityRuntimeInitialize;
        public readonly bool HasModuleInitializer;
        public readonly bool HasGeneratedCode;
        public readonly bool HasEditorBrowsable;

        private readonly Compilation _compilation;
        private readonly INamedTypeSymbol? _list;
        private readonly ConcurrentDictionary<INamedTypeSymbol, bool> _externalHasManualDiCache = new(SymbolEqualityComparer.Default);
        private readonly ConcurrentDictionary<INamedTypeSymbol, bool> _externalHasManualDiInjectableCache = new(SymbolEqualityComparer.Default);
        private readonly ConcurrentDictionary<INamedTypeSymbol, bool> _externalHasRequiredMemberCache = new(SymbolEqualityComparer.Default);
        private readonly ConcurrentDictionary<INamedTypeSymbol, INamedTypeSymbol?> _externalBaseDiCache = new(SymbolEqualityComparer.Default);
        private readonly ConcurrentDictionary<INamedTypeSymbol, INamedTypeSymbol?> _externalBaseInjectableCache = new(SymbolEqualityComparer.Default);
        private readonly ConcurrentDictionary<ITypeSymbol, string> _displayStringCache = new(SymbolEqualityComparer.IncludeNullability);
        private readonly ConcurrentDictionary<INamespaceSymbol, string> _namespacePrefixCache = new(SymbolEqualityComparer.Default);

        private WellKnownTypes(Compilation compilation, GeneratorVariant variant)
        {
            _compilation = compilation;
            _list = compilation.GetTypeByMetadataName("System.Collections.Generic.List`1");
            ManualDiAttribute = compilation.GetTypeByMetadataName(variant.ManualDiAttributeMetadataName);
            ManualDiInjectableAttribute = compilation.GetTypeByMetadataName(variant.ManualDiInjectableAttributeMetadataName);
            KeyedAttribute = compilation.GetTypeByMetadataName(variant.KeyedAttributeMetadataName);
            ObsoleteAttribute = compilation.GetTypeByMetadataName("System.ObsoleteAttribute");
            IAsyncDisposable = variant.SupportsAsyncDisposable
                ? compilation.GetTypeByMetadataName("System.IAsyncDisposable")
                : null;
            DiContainer = compilation.GetTypeByMetadataName(variant.DiContainerMetadataName);
            CancellationToken = compilation.GetTypeByMetadataName("System.Threading.CancellationToken");
            Task = variant.SupportsInitializeAsync
                ? compilation.GetTypeByMetadataName("System.Threading.Tasks.Task")
                : null;
            CyclicDependencyAttribute = variant.CyclicDependencyAttributeMetadataName is not null
                ? compilation.GetTypeByMetadataName(variant.CyclicDependencyAttributeMetadataName)
                : null;
            RequiredMemberAttribute = compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.RequiredMemberAttribute");
            SetsRequiredMembersAttribute = compilation.GetTypeByMetadataName("System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute");
            HasUnityPreserve = compilation.GetTypeByMetadataName("UnityEngine.Scripting.PreserveAttribute") is not null;
            HasUnityRuntimeInitialize = compilation.GetTypeByMetadataName("UnityEngine.RuntimeInitializeOnLoadMethodAttribute") is not null;
            HasModuleInitializer = GeneratorHelpers.HasAccessibleType(compilation, "System.Runtime.CompilerServices.ModuleInitializerAttribute");
            HasGeneratedCode = GeneratorHelpers.HasGeneratedCodeAttribute(compilation);
            HasEditorBrowsable = GeneratorHelpers.HasEditorBrowsableAttribute(compilation);
        }

        public string GetFullyQualifiedClassName(INamedTypeSymbol symbol)
        {
            if (symbol.ContainingType is null &&
                !symbol.IsGenericType &&
                SyntaxFacts.GetKeywordKind(symbol.Name) == SyntaxKind.None)
            {
                var ns = symbol.ContainingNamespace;
                if (ns is null || ns.IsGlobalNamespace)
                {
                    return "global::" + symbol.Name;
                }

                if (!_namespacePrefixCache.TryGetValue(ns, out var prefix))
                {
                    prefix = ns.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ".";
                    _namespacePrefixCache.TryAdd(ns, prefix);
                }

                return prefix + symbol.Name;
            }

            return GeneratorHelpers.FullyQualifyTypeWithoutNullable(symbol);
        }

        public string GetFullyQualifiedTypeWithNullable(ITypeSymbol typeSymbol)
        {
            if (_displayStringCache.TryGetValue(typeSymbol, out var cached))
            {
                return cached;
            }

            var formatted = GeneratorHelpers.FullyQualifyTypeWithNullable(typeSymbol);
            _displayStringCache.TryAdd(typeSymbol, formatted);
            return formatted;
        }

        public string GetFullyQualifiedTypeWithoutNullable(ITypeSymbol typeSymbol)
        {
            var nonNullable = GeneratorHelpers.UnwrapNullable(typeSymbol, out _);
            return GetFullyQualifiedTypeWithNullable(nonNullable);
        }

        public ITypeSymbol? TryGetEnumerableType(ITypeSymbol typeSymbol)
        {
            return TryGetEnumerableType(typeSymbol, out _);
        }

        public ITypeSymbol? TryGetEnumerableType(ITypeSymbol typeSymbol, out bool isInvariant)
        {
            if (typeSymbol is INamedTypeSymbol namedTypeSymbol && namedTypeSymbol.IsGenericType)
            {
                var origDef = namedTypeSymbol.OriginalDefinition;
                switch (origDef.SpecialType)
                {
                    case SpecialType.System_Collections_Generic_IEnumerable_T:
                    case SpecialType.System_Collections_Generic_IReadOnlyList_T:
                    case SpecialType.System_Collections_Generic_IReadOnlyCollection_T:
                        isInvariant = false;
                        return namedTypeSymbol.TypeArguments[0];
                    case SpecialType.System_Collections_Generic_IList_T:
                    case SpecialType.System_Collections_Generic_ICollection_T:
                        isInvariant = true;
                        return namedTypeSymbol.TypeArguments[0];
                }

                if (SymbolEqualityComparer.Default.Equals(origDef, _list))
                {
                    isInvariant = true;
                    return namedTypeSymbol.TypeArguments[0];
                }
            }

            isInvariant = false;
            return null;
        }

        public bool IsExternalType(INamedTypeSymbol symbol)
        {
            return !SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, _compilation.Assembly);
        }

        public bool ExternalHasRequiredMemberAttribute(INamedTypeSymbol symbol)
        {
            if (_externalHasRequiredMemberCache.TryGetValue(symbol, out var cached))
            {
                return cached;
            }

            var result = GeneratorHelpers.HasAttribute(symbol, RequiredMemberAttribute);
            _externalHasRequiredMemberCache.TryAdd(symbol, result);
            return result;
        }

        public INamedTypeSymbol? FindAttributedBaseSymbol(INamedTypeSymbol classSymbol, bool isInjectable)
        {
            var attributeSymbol = isInjectable ? ManualDiInjectableAttribute : ManualDiAttribute;
            if (attributeSymbol is null)
            {
                return null;
            }

            var currentBase = classSymbol.BaseType;
            int depth = 0;
            while (currentBase is not null && currentBase.SpecialType != SpecialType.System_Object && depth++ < 100)
            {
                if (IsExternalType(currentBase))
                {
                    return FindExternalAttributedBaseSymbol(currentBase, attributeSymbol, isInjectable);
                }

                if (GeneratorHelpers.HasAttribute(currentBase, attributeSymbol))
                {
                    return currentBase;
                }

                currentBase = currentBase.BaseType;
            }

            return null;
        }

        private INamedTypeSymbol? FindExternalAttributedBaseSymbol(
            INamedTypeSymbol startExternal,
            INamedTypeSymbol attributeSymbol,
            bool isInjectable)
        {
            var baseCache = isInjectable ? _externalBaseInjectableCache : _externalBaseDiCache;
            if (baseCache.TryGetValue(startExternal, out var cached))
            {
                return cached;
            }

            var attrCache = isInjectable ? _externalHasManualDiInjectableCache : _externalHasManualDiCache;
            INamedTypeSymbol? result = null;
            var current = startExternal;
            int depth = 0;
            while (current is not null && current.SpecialType != SpecialType.System_Object && depth++ < 100)
            {
                if (!attrCache.TryGetValue(current, out var hasAttr))
                {
                    hasAttr = GeneratorHelpers.HasAttribute(current, attributeSymbol);
                    attrCache.TryAdd(current, hasAttr);
                }

                if (hasAttr)
                {
                    result = current;
                    break;
                }

                current = current.BaseType;
            }

            baseCache.TryAdd(startExternal, result);
            return result;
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
                if (implementedInterface.SpecialType == SpecialType.System_IDisposable ||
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
