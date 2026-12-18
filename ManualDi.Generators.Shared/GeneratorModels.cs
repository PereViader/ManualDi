namespace ManualDi.Generators
{
    internal sealed record AssemblyFlags(
        bool HasModuleInitializer,
        bool HasUnityPreserve,
        bool HasUnityRuntimeInitialize
    );

    internal sealed record DiClassData(
        string FileName,
        string ClassName,
        string? Namespace,
        string Accessibility,
        string? TypeParameters,
        string? TypeParameterConstraints,
        string ObsoleteText,
        EquatableArray<Resolution> ConstructorParameters,
        EquatableArray<RequiredMember> RequiredMembers,
        EquatableArray<Resolution> InjectMethodParameters,
        bool HasInitializeMethod,
        bool HasInitializeAsyncMethod,
        bool IsDisposable,
        BaseTypeCall? BaseTypeCall,
        bool IsSealed,
        EquatableArray<string> BaseTypesAndInterfaces,
        EquatableArray<string> BaseDiTypesAndInterfaces,
        bool HasBaseDi
    );

    internal sealed record InjectableClassData(
        string FileName,
        string ClassName,
        string InjectorClassName,
        string? Namespace,
        string Accessibility,
        string? TypeParameters,
        string? TypeParameterConstraints,
        string ObsoleteText,
        EquatableArray<Resolution> InjectMethodParameters,
        BaseTypeCall? BaseTypeCall,
        bool IsAbstract,
        bool IsOpenGeneric,
        bool HasUnityPreserve
    );

    internal sealed record RequiredMember(string Name, Resolution Resolution);

    internal sealed record BaseTypeCall(string GeneratedClassName, string TypeArguments);

    internal abstract record Resolution;

    internal sealed record ServiceResolution(
        string TypeName,
        string ResolutionMethod,
        bool IsCyclic = false,
        string? KeyTypeName = null
    ) : Resolution;

    internal sealed record EnumerableResolution(
        string TypeName,
        EnumerableInfo EnumerableInfo,
        bool IsCyclic = false
    ) : Resolution;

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

    internal sealed record EnumerableInfo(
        bool IsListNullable,
        bool IsElementNullable,
        string ElementTypeWithNullability,
        bool IsArray
    );
}
