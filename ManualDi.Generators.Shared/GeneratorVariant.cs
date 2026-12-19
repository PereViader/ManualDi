namespace ManualDi.Generators
{
    /// <summary>
    /// Captures the behavioral and naming differences between the Sync and Async ManualDi generator variants.
    /// </summary>
    internal sealed class GeneratorVariant
    {
        public static readonly string ToolVersion =
            typeof(GeneratorVariant).Assembly.GetName().Version?.ToString() ?? "1.0.0.0";

        public static readonly GeneratorVariant Sync = new(
            rootNamespace: "ManualDi.Sync",
            toolName: "ManualDi.Sync.Generators",
            supportsAsyncDisposable: false,
            supportsCyclicDependencies: false,
            supportsInitializeAsync: false,
            usesDependsOn: false,
            initializeTakesContainer: true);

        public static readonly GeneratorVariant Async = new(
            rootNamespace: "ManualDi.Async",
            toolName: "ManualDi.Async.Generators",
            supportsAsyncDisposable: true,
            supportsCyclicDependencies: true,
            supportsInitializeAsync: true,
            usesDependsOn: true,
            initializeTakesContainer: false);

        private GeneratorVariant(
            string rootNamespace,
            string toolName,
            bool supportsAsyncDisposable,
            bool supportsCyclicDependencies,
            bool supportsInitializeAsync,
            bool usesDependsOn,
            bool initializeTakesContainer)
        {
            RootNamespace = rootNamespace;
            ToolName = toolName;
            GeneratedCodeAttribute = $"[global::System.CodeDom.Compiler.GeneratedCode(\"{toolName}\", \"{ToolVersion}\")]";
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
        }

        public string RootNamespace { get; }
        public string ToolName { get; }
        public string GeneratedCodeAttribute { get; }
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
    }
}
