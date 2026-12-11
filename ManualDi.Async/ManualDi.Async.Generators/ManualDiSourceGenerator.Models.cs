namespace ManualDi.Async.Generators
{
    public partial class ManualDiSourceGenerator
    {
        internal enum InjectAsyncKind
        {
            None,
            Task,
            ValueTask
        }

        internal record ClassData(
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
            InjectAsyncKind InjectAsyncKind,
            bool HasInitializeMethod,
            bool HasInitializeAsyncMethod,
            bool IsDisposable,
            BaseTypeCall? BaseTypeCall,
            bool IsSealed,
            EquatableArray<string> BaseTypesAndInterfaces,
            EquatableArray<string> BaseDiTypesAndInterfaces,
            bool HasBaseDi
        );

        internal record RequiredMember(string Name, Resolution Resolution);

        internal record BaseTypeCall(string BaseExtensionsClassName, string TypeArguments);

        internal abstract record Resolution;

        internal sealed record ServiceResolution(string TypeName, string ResolutionMethod, bool IsCyclic, string? KeyTypeName = null) : Resolution;

        internal sealed record EnumerableResolution(string TypeName, EnumerableInfo EnumerableInfo, bool IsCyclic) : Resolution;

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
