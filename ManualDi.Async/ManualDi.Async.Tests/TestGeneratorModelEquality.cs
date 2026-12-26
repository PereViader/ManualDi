using System;
using ManualDi.Generators;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestGeneratorModelEquality
{
    [Test]
    public void Test_ClassData_Equality()
    {
        var classData1 = CreateDefaultClassData();
        var classData2 = CreateDefaultClassData();

        Assert.That(classData1, Is.EqualTo(classData2));
        Assert.That(classData1.GetHashCode(), Is.EqualTo(classData2.GetHashCode()));
        Assert.That(classData1 == classData2, Is.True);
    }

    [Test]
    public void Test_ClassData_Inequality_DifferentFields()
    {
        var baseClassData = CreateDefaultClassData();

        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { FileName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ClassName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { Accessibility = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameters = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameterConstraints = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsObsolete = !baseClassData.IsObsolete }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasGeneratedCode = !baseClassData.HasGeneratedCode }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasEditorBrowsable = !baseClassData.HasEditorBrowsable }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasInitializeMethod = !baseClassData.HasInitializeMethod }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasInitializeAsyncMethod = !baseClassData.HasInitializeAsyncMethod }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsDisposable = !baseClassData.IsDisposable }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsSealed = !baseClassData.IsSealed }));

        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { BaseTypeCall = new BaseTypeCall("Base2", "T") }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { BaseTypeCall = null }));

        var diffConstructorParams = new EquatableArray<Resolution>(new Resolution[]
        {
            new ServiceResolution("Int32", "Resolve", false)
        });
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ConstructorParameters = diffConstructorParams }));

        var diffInjectParams = new EquatableArray<Resolution>(new Resolution[]
        {
            new ServiceResolution("Int32", "Resolve", false)
        });
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { InjectMethodParameters = diffInjectParams }));

        var diffRequiredMembers = new EquatableArray<RequiredMember>(new RequiredMember[]
        {
            new RequiredMember("Prop", new ServiceResolution("Int32", "Resolve", false))
        });
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { RequiredMembers = diffRequiredMembers }));
    }

    [Test]
    public void Test_RequiredMember_Equality()
    {
        var member1 = new RequiredMember("Prop", new ServiceResolution("Int32", "Resolve", false));
        var member2 = new RequiredMember("Prop", new ServiceResolution("Int32", "Resolve", false));
        var member3 = new RequiredMember("Other", new ServiceResolution("Int32", "Resolve", false));
        var member4 = new RequiredMember("Prop", new ServiceResolution("String", "Resolve", false));

        Assert.That(member1, Is.EqualTo(member2));
        Assert.That(member1.GetHashCode(), Is.EqualTo(member2.GetHashCode()));
        Assert.That(member1, Is.Not.EqualTo(member3));
        Assert.That(member1, Is.Not.EqualTo(member4));
    }

    [Test]
    public void Test_BaseTypeCall_Equality()
    {
        var call1 = new BaseTypeCall("Base", "T");
        var call2 = new BaseTypeCall("Base", "T");
        var call3 = new BaseTypeCall("Base2", "T");
        var call4 = new BaseTypeCall("Base", "U");

        Assert.That(call1, Is.EqualTo(call2));
        Assert.That(call1.GetHashCode(), Is.EqualTo(call2.GetHashCode()));
        Assert.That(call1, Is.Not.EqualTo(call3));
        Assert.That(call1, Is.Not.EqualTo(call4));
    }

    [Test]
    public void Test_Resolution_ServiceResolution_Equality()
    {
        var res1 = new ServiceResolution("Int32", "Resolve", false);
        var res2 = new ServiceResolution("Int32", "Resolve", false);
        var res3 = new ServiceResolution("String", "Resolve", false);
        var res4 = new ServiceResolution("Int32", "Resolve", true);
        var res5 = new ServiceResolution("Int32", "ResolveKeyed", false, "KeyA");
        var res6 = new ServiceResolution("Int32", "ResolveKeyed", false, "KeyA");
        var res7 = new ServiceResolution("Int32", "ResolveKeyed", false, "KeyB");
        var res8 = new ServiceResolution("Int32", "ResolveNullable", false);

        Assert.That(res1, Is.EqualTo(res2));
        Assert.That(res1.GetHashCode(), Is.EqualTo(res2.GetHashCode()));
        Assert.That(res1, Is.Not.EqualTo(res3));
        Assert.That(res1, Is.Not.EqualTo(res4));
        Assert.That(res1, Is.Not.EqualTo(res5));
        Assert.That(res1, Is.Not.EqualTo(res8));
        Assert.That(res5, Is.EqualTo(res6));
        Assert.That(res5.GetHashCode(), Is.EqualTo(res6.GetHashCode()));
        Assert.That(res5, Is.Not.EqualTo(res7));
    }

    [Test]
    public void Test_Resolution_EnumerableResolution_Equality()
    {
        var info1 = new EnumerableInfo(true, false, "Int32?", false);
        var info2 = new EnumerableInfo(true, false, "Int32?", false);
        var infoDiffListNullable = info1 with { IsListNullable = false };
        var infoDiffRequiresElementConversion = info1 with { RequiresElementConversion = true };
        var infoDiffElementType = info1 with { ElementTypeWithNullability = "String?" };
        var infoDiffIsArray = info1 with { IsArray = true };

        var res1 = new EnumerableResolution("List", info1, false);
        var res2 = new EnumerableResolution("List", info2, false);
        var res4 = new EnumerableResolution("List", info1, true);
        var res5 = new EnumerableResolution("List", info1, false, "KeyA");
        var res6 = new EnumerableResolution("List", info2, false, "KeyA");
        var res7 = new EnumerableResolution("List", info1, false, "KeyB");

        Assert.That(res1, Is.EqualTo(res2));
        Assert.That(res1.GetHashCode(), Is.EqualTo(res2.GetHashCode()));
        Assert.That(res1, Is.Not.EqualTo(res1 with { TypeName = "Other" }));
        Assert.That(res1, Is.Not.EqualTo(new EnumerableResolution("List", infoDiffListNullable, false)));
        Assert.That(res1, Is.Not.EqualTo(new EnumerableResolution("List", infoDiffRequiresElementConversion, false)));
        Assert.That(res1, Is.Not.EqualTo(new EnumerableResolution("List", infoDiffElementType, false)));
        Assert.That(res1, Is.Not.EqualTo(new EnumerableResolution("List", infoDiffIsArray, false)));
        Assert.That(res1, Is.Not.EqualTo(res4));
        Assert.That(res1, Is.Not.EqualTo(res5));
        Assert.That(res5, Is.EqualTo(res6));
        Assert.That(res5.GetHashCode(), Is.EqualTo(res6.GetHashCode()));
        Assert.That(res5, Is.Not.EqualTo(res7));
    }

    [Test]
    public void Test_Resolution_RefResolution_Equality()
    {
        var inner1 = new ServiceResolution("Int32", "Resolve", false);
        var inner2 = new ServiceResolution("String", "Resolve", false);

        var res1 = new RefResolution("int", inner1);
        var res2 = new RefResolution("int", inner1);
        var res3 = new RefResolution("string", inner1);
        var res4 = new RefResolution("int", inner2);

        Assert.That(res1, Is.EqualTo(res2));
        Assert.That(res1.GetHashCode(), Is.EqualTo(res2.GetHashCode()));
        Assert.That(res1, Is.Not.EqualTo(res3));
        Assert.That(res1, Is.Not.EqualTo(res4));
    }

    [Test]
    public void Test_Singleton_Resolutions_Equality()
    {
        Assert.That(OutResolution.Instance, Is.EqualTo(new OutResolution()));
        Assert.That(CancellationTokenResolution.Instance, Is.EqualTo(new CancellationTokenResolution()));
        Assert.That(ContainerResolution.Instance, Is.EqualTo(new ContainerResolution()));

        Assert.That(OutResolution.Instance, Is.Not.EqualTo(CancellationTokenResolution.Instance));
        Assert.That(CancellationTokenResolution.Instance, Is.Not.EqualTo(ContainerResolution.Instance));
    }

    [Test]
    public void Test_EquatableArray_Equality()
    {
        var res1 = new ServiceResolution("Int32", "Resolve", false);
        var res2 = new ServiceResolution("String", "Resolve", false);

        var arr1 = new EquatableArray<Resolution>(new Resolution[] { res1, res2 });
        var arr2 = new EquatableArray<Resolution>(new Resolution[] { res1, res2 });
        var arrDifferentOrder = new EquatableArray<Resolution>(new Resolution[] { res2, res1 });
        var arrDifferentElement = new EquatableArray<Resolution>(new Resolution[] { res1 });

        Assert.That(arr1, Is.EqualTo(arr2));
        Assert.That(arr1.GetHashCode(), Is.EqualTo(arr2.GetHashCode()));
        Assert.That(arr1, Is.Not.EqualTo(arrDifferentOrder));
        Assert.That(arr1, Is.Not.EqualTo(arrDifferentElement));
    }

    [Test]
    public void Test_EquatableArray_DefaultVsEmpty_EqualityAndHashCode()
    {
        AssertEquatableArrayDefaultVsEmpty<Resolution>();
        AssertEquatableArrayDefaultVsEmpty<RequiredMember>();
        AssertEquatableArrayDefaultVsEmpty<string>();
        AssertEquatableArrayDefaultVsEmpty<RegistrationEntry>();
    }

    private static void AssertEquatableArrayDefaultVsEmpty<T>() where T : IEquatable<T>
    {
        EquatableArray<T> defaultArr1 = default;
        EquatableArray<T> defaultArr2 = default;
        var emptyArr1 = new EquatableArray<T>(Array.Empty<T>());
        var emptyArr2 = new EquatableArray<T>(new T[0]);

        Assert.That(defaultArr1.HasValue, Is.False);
        Assert.That(defaultArr1.Count, Is.EqualTo(0));
        Assert.That(emptyArr1.HasValue, Is.True);
        Assert.That(emptyArr1.Count, Is.EqualTo(0));

        // default vs default
        Assert.That(defaultArr1.Equals(defaultArr2), Is.True);
        Assert.That(defaultArr1 == defaultArr2, Is.True);
        Assert.That(defaultArr1 != defaultArr2, Is.False);
        Assert.That(defaultArr1.Equals((object)defaultArr2), Is.True);
        Assert.That(defaultArr1.GetHashCode(), Is.EqualTo(defaultArr2.GetHashCode()));

        // empty vs empty
        Assert.That(emptyArr1.Equals(emptyArr2), Is.True);
        Assert.That(emptyArr1 == emptyArr2, Is.True);
        Assert.That(emptyArr1 != emptyArr2, Is.False);
        Assert.That(emptyArr1.Equals((object)emptyArr2), Is.True);
        Assert.That(emptyArr1.GetHashCode(), Is.EqualTo(emptyArr2.GetHashCode()));

        // default vs empty (both directions)
        Assert.That(defaultArr1.Equals(emptyArr1), Is.False);
        Assert.That(emptyArr1.Equals(defaultArr1), Is.False);
        Assert.That(defaultArr1 == emptyArr1, Is.False);
        Assert.That(emptyArr1 == defaultArr1, Is.False);
        Assert.That(defaultArr1 != emptyArr1, Is.True);
        Assert.That(emptyArr1 != defaultArr1, Is.True);
        Assert.That(defaultArr1.Equals((object)emptyArr1), Is.False);
        Assert.That(emptyArr1.Equals((object)defaultArr1), Is.False);
        Assert.That(defaultArr1.GetHashCode(), Is.Not.EqualTo(emptyArr1.GetHashCode()));
    }

    [Test]
    public void Test_ClassData_DefaultVsEmptyParameters_Inequality()
    {
        var baseClassData = CreateDefaultClassData() with
        {
            ConstructorParameters = default,
            RequiredMembers = default,
            InjectMethodParameters = default
        };

        var emptyParams = new EquatableArray<Resolution>(Array.Empty<Resolution>());
        var emptyRequired = new EquatableArray<RequiredMember>(Array.Empty<RequiredMember>());

        var withEmptyConstructor = baseClassData with { ConstructorParameters = emptyParams };
        Assert.That(baseClassData, Is.Not.EqualTo(withEmptyConstructor));
        Assert.That(baseClassData.GetHashCode(), Is.Not.EqualTo(withEmptyConstructor.GetHashCode()));

        var withEmptyRequired = baseClassData with { RequiredMembers = emptyRequired };
        Assert.That(baseClassData, Is.Not.EqualTo(withEmptyRequired));
        Assert.That(baseClassData.GetHashCode(), Is.Not.EqualTo(withEmptyRequired.GetHashCode()));

        var withEmptyInject = baseClassData with { InjectMethodParameters = emptyParams };
        Assert.That(baseClassData, Is.Not.EqualTo(withEmptyInject));
        Assert.That(baseClassData.GetHashCode(), Is.Not.EqualTo(withEmptyInject.GetHashCode()));
    }

    [Test]
    public void Test_Injectable_AssemblyFlags_Equality()
    {
        var flags1 = new AssemblyFlags(true, false, true, true, true);
        var flags2 = new AssemblyFlags(true, false, true, true, true);

        Assert.That(flags1, Is.EqualTo(flags2));
        Assert.That(flags1.GetHashCode(), Is.EqualTo(flags2.GetHashCode()));
        Assert.That(flags1 == flags2, Is.True);

        Assert.That(flags1, Is.Not.EqualTo(flags1 with { HasModuleInitializer = false }));
        Assert.That(flags1, Is.Not.EqualTo(flags1 with { HasUnityPreserve = true }));
        Assert.That(flags1, Is.Not.EqualTo(flags1 with { HasUnityRuntimeInitialize = false }));
        Assert.That(flags1, Is.Not.EqualTo(flags1 with { HasGeneratedCode = false }));
        Assert.That(flags1, Is.Not.EqualTo(flags1 with { HasEditorBrowsable = false }));
    }

    [Test]
    public void Test_Injectable_ClassData_Equality()
    {
        var classData1 = CreateDefaultInjectableClassData();
        var classData2 = CreateDefaultInjectableClassData();

        Assert.That(classData1, Is.EqualTo(classData2));
        Assert.That(classData1.GetHashCode(), Is.EqualTo(classData2.GetHashCode()));
        Assert.That(classData1 == classData2, Is.True);
    }

    [Test]
    public void Test_Injectable_ClassData_Inequality_DifferentFields()
    {
        var baseClassData = CreateDefaultInjectableClassData();

        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { FileName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ClassName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { InjectorClassName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { Accessibility = "internal" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameters = "U" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameters = null }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameterConstraints = "where T : struct" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameterConstraints = null }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsObsolete = !baseClassData.IsObsolete }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsAbstract = !baseClassData.IsAbstract }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsOpenGeneric = !baseClassData.IsOpenGeneric }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasUnityPreserve = !baseClassData.HasUnityPreserve }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasGeneratedCode = !baseClassData.HasGeneratedCode }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasEditorBrowsable = !baseClassData.HasEditorBrowsable }));

        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { BaseTypeCall = new BaseTypeCall("Base2Injector", "T") }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { BaseTypeCall = null }));

        var diffInjectParams = new EquatableArray<Resolution>(new Resolution[]
        {
            new ServiceResolution("Int32", "Resolve")
        });
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { InjectMethodParameters = diffInjectParams }));
    }

    [Test]
    public void Test_Injectable_ClassData_DefaultVsEmptyParameters_Inequality()
    {
        var baseClassData = CreateDefaultInjectableClassData() with
        {
            InjectMethodParameters = default
        };

        var emptyParams = new EquatableArray<Resolution>(Array.Empty<Resolution>());
        var withEmptyInject = baseClassData with { InjectMethodParameters = emptyParams };

        Assert.That(baseClassData, Is.Not.EqualTo(withEmptyInject));
        Assert.That(baseClassData.GetHashCode(), Is.Not.EqualTo(withEmptyInject.GetHashCode()));
    }

    [Test]
    public void Test_Injectable_RegistrationEntry_Equality_And_Comparison()
    {
        var entry1 = new RegistrationEntry("global::TestNs.A", "ManualDi_TestNs_A_Injector");
        var entry2 = new RegistrationEntry("global::TestNs.A", "ManualDi_TestNs_A_Injector");
        var entryDiffClass = new RegistrationEntry("global::TestNs.B", "ManualDi_TestNs_A_Injector");
        var entryDiffInjector = new RegistrationEntry("global::TestNs.A", "ManualDi_TestNs_B_Injector");

        Assert.That(entry1, Is.EqualTo(entry2));
        Assert.That(entry1 == entry2, Is.True);
        Assert.That(entry1.GetHashCode(), Is.EqualTo(entry2.GetHashCode()));
        Assert.That(entry1, Is.Not.EqualTo(entryDiffClass));
        Assert.That(entry1, Is.Not.EqualTo(entryDiffInjector));

        Assert.That(entry1.CompareTo(entry2), Is.EqualTo(0));
        Assert.That(entry1.CompareTo(entryDiffClass), Is.LessThan(0));
        Assert.That(entryDiffClass.CompareTo(entry1), Is.GreaterThan(0));
        Assert.That(entry1.CompareTo(entryDiffInjector), Is.LessThan(0));
        Assert.That(entryDiffInjector.CompareTo(entry1), Is.GreaterThan(0));

        var arr1 = new EquatableArray<RegistrationEntry>(new[] { entry1, entryDiffClass });
        var arr2 = new EquatableArray<RegistrationEntry>(new[] { entry2, entryDiffClass });
        var arrReordered = new EquatableArray<RegistrationEntry>(new[] { entryDiffClass, entry1 });

        Assert.That(arr1, Is.EqualTo(arr2));
        Assert.That(arr1.GetHashCode(), Is.EqualTo(arr2.GetHashCode()));
        Assert.That(arr1, Is.Not.EqualTo(arrReordered));
    }

    private static DiClassData CreateDefaultClassData()
    {
        var constructorParams = new EquatableArray<Resolution>(new Resolution[]
        {
            new ServiceResolution("String", "Resolve", false),
            ContainerResolution.Instance
        });

        var injectParams = new EquatableArray<Resolution>(new Resolution[]
        {
            CancellationTokenResolution.Instance
        });

        return new DiClassData(
            FileName: "TestFile",
            ClassName: "TestClass",
            Accessibility: "public",
            TypeParameters: "T",
            TypeParameterConstraints: "where T : class",
            IsObsolete: false,
            HasGeneratedCode: true,
            HasEditorBrowsable: true,
            ConstructorParameters: constructorParams,
            RequiredMembers: default,
            InjectMethodParameters: injectParams,
            HasInitializeMethod: true,
            HasInitializeAsyncMethod: false,
            IsDisposable: false,
            BaseTypeCall: new BaseTypeCall("BaseExtensions", "T"),
            IsSealed: true
        );
    }

    private static InjectableClassData CreateDefaultInjectableClassData()
    {
        var injectParams = new EquatableArray<Resolution>(new Resolution[]
        {
            CancellationTokenResolution.Instance
        });

        return new InjectableClassData(
            FileName: "TestInjector",
            ClassName: "TestClass",
            InjectorClassName: "TestInjector",
            Accessibility: "public",
            TypeParameters: "T",
            TypeParameterConstraints: "where T : class",
            IsObsolete: false,
            InjectMethodParameters: injectParams,
            BaseTypeCall: new BaseTypeCall("Base_Injector", "T"),
            IsAbstract: false,
            IsOpenGeneric: true,
            HasUnityPreserve: false,
            HasGeneratedCode: true,
            HasEditorBrowsable: true
        );
    }
}
