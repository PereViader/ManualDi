namespace ManualDi.Generators
{
    /// <summary>
    /// Captures the behavioral and naming differences between the Sync and Async ManualDi generator variants.
    /// </summary>
    internal sealed class GeneratorVariant
    {
        public static readonly GeneratorVariant Sync = new(
            rootNamespace: "ManualDi.Sync",
            supportsAsyncDisposable: false,
            supportsCyclicDependencies: false,
            supportsInitializeAsync: false,
            usesDependsOn: false,
            initializeTakesContainer: true,
            emitDefaultBlankLineSpaces: false);

        public static readonly GeneratorVariant Async = new(
            rootNamespace: "ManualDi.Async",
            supportsAsyncDisposable: true,
            supportsCyclicDependencies: true,
            supportsInitializeAsync: true,
            usesDependsOn: true,
            initializeTakesContainer: false,
            emitDefaultBlankLineSpaces: true);

        private GeneratorVariant(
            string rootNamespace,
            bool supportsAsyncDisposable,
            bool supportsCyclicDependencies,
            bool supportsInitializeAsync,
            bool usesDependsOn,
            bool initializeTakesContainer,
            bool emitDefaultBlankLineSpaces)
        {
            RootNamespace = rootNamespace;
            GlobalNamespacePrefix = $"global::{rootNamespace}.";
            ManualDiAttributeMetadataName = $"{rootNamespace}.ManualDiAttribute";
            ManualDiInjectableAttributeMetadataName = $"{rootNamespace}.ManualDiInjectableAttribute";
            KeyedAttributeMetadataName = $"{rootNamespace}.KeyedAttribute";
            CyclicDependencyAttributeMetadataName = supportsCyclicDependencies ? $"{rootNamespace}.CyclicDependencyAttribute" : null;
            DiContainerMetadataName = $"{rootNamespace}.IDiContainer";
            SupportsAsyncDisposable = supportsAsyncDisposable;
            SupportsCyclicDependencies = supportsCyclicDependencies;
            SupportsInitializeAsync = supportsInitializeAsync;
            UsesDependsOn = usesDependsOn;
            InitializeTakesContainer = initializeTakesContainer;
            EmitDefaultBlankLineSpaces = emitDefaultBlankLineSpaces;
        }

        public string RootNamespace { get; }
        public string GlobalNamespacePrefix { get; }
        public string ManualDiAttributeMetadataName { get; }
        public string ManualDiInjectableAttributeMetadataName { get; }
        public string KeyedAttributeMetadataName { get; }
        public string? CyclicDependencyAttributeMetadataName { get; }
        public string DiContainerMetadataName { get; }
        public bool SupportsAsyncDisposable { get; }
        public bool SupportsCyclicDependencies { get; }
        public bool SupportsInitializeAsync { get; }
        public bool UsesDependsOn { get; }
        public bool InitializeTakesContainer { get; }
        public bool EmitDefaultBlankLineSpaces { get; }
    }
}
