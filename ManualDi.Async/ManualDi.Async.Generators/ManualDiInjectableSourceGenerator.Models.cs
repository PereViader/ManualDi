namespace ManualDi.Async.Generators
{
    public partial class ManualDiInjectableSourceGenerator
    {
        internal record AssemblyFlags(
            bool HasModuleInitializer,
            bool HasUnityPreserve,
            bool HasUnityRuntimeInitialize,
            bool HasGeneratedCode,
            bool HasEditorBrowsable
        );

        internal record ClassData(
            string FileName,
            string ClassName,
            string InjectorClassName,
            string? Namespace,
            string Accessibility,
            string? TypeParameters,
            string? TypeParameterConstraints,
            bool IsObsolete,
            EquatableArray<Resolution> InjectMethodParameters,
            BaseTypeCall? BaseTypeCall,
            bool IsAbstract,
            bool IsOpenGeneric,
            bool HasUnityPreserve,
            bool HasGeneratedCode,
            bool HasEditorBrowsable
        );

        internal record BaseTypeCall(string BaseInjectorClassName, string TypeArguments);

        internal abstract record Resolution;

        internal sealed record ServiceResolution(string TypeName, string ResolutionMethod, string? KeyTypeName = null) : Resolution;

        internal sealed record EnumerableResolution(string TypeName, EnumerableInfo EnumerableInfo) : Resolution;

        internal sealed record RefResolution(string TypeName, Resolution Inner) : Resolution;

        internal sealed record OutResolution : Resolution
        {
            public static readonly OutResolution Instance = new();
        }

        internal sealed record CancellationTokenResolution : Resolution
        {
            public static readonly CancellationTokenResolution Instance = new();
        }

        internal sealed record ContainerResolution : Resolution
        {
            public static readonly ContainerResolution Instance = new();
        }

        internal record EnumerableInfo(bool IsListNullable, bool IsElementNullable, string ElementTypeWithNullability, bool IsArray);
    }
}
