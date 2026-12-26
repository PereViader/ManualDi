using System;

namespace ManualDi.Generators
{
    internal sealed record AssemblyFlags(
        bool HasModuleInitializer,
        bool HasUnityPreserve,
        bool HasUnityRuntimeInitialize,
        bool HasGeneratedCode,
        bool HasEditorBrowsable
    );

    /// <summary>
    /// Lightweight projection containing only the names needed to emit <c>ManualDi_Injection_Registration</c>,
    /// decoupling registration caching from injector method details.
    /// </summary>
    internal readonly record struct RegistrationEntry(string ClassName, string InjectorClassName)
        : IComparable<RegistrationEntry>
    {
        public int CompareTo(RegistrationEntry other)
        {
            var classNameComparison = string.CompareOrdinal(ClassName, other.ClassName);
            return classNameComparison != 0
                ? classNameComparison
                : string.CompareOrdinal(InjectorClassName, other.InjectorClassName);
        }
    }

    internal sealed record DiClassData(
        string FileName,
        string ClassName,
        string Accessibility,
        string? TypeParameters,
        string? TypeParameterConstraints,
        bool IsObsolete,
        bool HasGeneratedCode,
        bool HasEditorBrowsable,
        EquatableArray<Resolution> ConstructorParameters,
        EquatableArray<RequiredMember> RequiredMembers,
        EquatableArray<Resolution> InjectMethodParameters,
        bool HasInitializeMethod,
        bool HasInitializeAsyncMethod,
        bool IsDisposable,
        BaseTypeCall? BaseTypeCall,
        bool IsSealed
    );

    internal sealed record InjectableClassData(
        string FileName,
        string ClassName,
        string InjectorClassName,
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
        bool IsCyclic = false,
        string? KeyTypeName = null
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
        bool RequiresElementConversion,
        string ElementTypeWithNullability,
        bool IsArray
    );
}
