using System;
using ManualDi.Generators;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestGeneratorModelEquality
{
    [Test]
    public void Test_DiClassData_Equality()
    {
        var classData1 = CreateDefaultDiClassData();
        var classData2 = CreateDefaultDiClassData();

        Assert.That(classData1, Is.EqualTo(classData2));
        Assert.That(classData1.GetHashCode(), Is.EqualTo(classData2.GetHashCode()));
        Assert.That(classData1 == classData2, Is.True);
    }

    [Test]
    public void Test_DiClassData_Inequality_DifferentFields()
    {
        var baseClassData = CreateDefaultDiClassData();

        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { FileName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ClassName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { Namespace = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { Accessibility = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameters = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameterConstraints = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ObsoleteText = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasInitializeMethod = !baseClassData.HasInitializeMethod }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasInitializeAsyncMethod = !baseClassData.HasInitializeAsyncMethod }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsDisposable = !baseClassData.IsDisposable }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsSealed = !baseClassData.IsSealed }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasBaseDi = !baseClassData.HasBaseDi }));

        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { BaseTypeCall = new BaseTypeCall("Base2", "T") }));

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
    public void Test_InjectableClassData_EqualityAndInequality()
    {
        var data1 = CreateDefaultInjectableClassData();
        var data2 = CreateDefaultInjectableClassData();

        Assert.That(data1, Is.EqualTo(data2));
        Assert.That(data1.GetHashCode(), Is.EqualTo(data2.GetHashCode()));
        Assert.That(data1, Is.Not.EqualTo(data1 with { InjectorClassName = "Diff" }));
        Assert.That(data1, Is.Not.EqualTo(data1 with { IsAbstract = !data1.IsAbstract }));
        Assert.That(data1, Is.Not.EqualTo(data1 with { IsOpenGeneric = !data1.IsOpenGeneric }));
        Assert.That(data1, Is.Not.EqualTo(data1 with { HasUnityPreserve = !data1.HasUnityPreserve }));
    }

    [Test]
    public void Test_AssemblyFlags_Equality()
    {
        var flags1 = new AssemblyFlags(true, false, true);
        var flags2 = new AssemblyFlags(true, false, true);
        var flags3 = new AssemblyFlags(false, false, true);

        Assert.That(flags1, Is.EqualTo(flags2));
        Assert.That(flags1.GetHashCode(), Is.EqualTo(flags2.GetHashCode()));
        Assert.That(flags1, Is.Not.EqualTo(flags3));
    }

    [Test]
    public void Test_RequiredMember_Equality()
    {
        var member1 = new RequiredMember("Prop", new ServiceResolution("Int32", "Resolve", false));
        var member2 = new RequiredMember("Prop", new ServiceResolution("Int32", "Resolve", false));
        var member3 = new RequiredMember("Other", new ServiceResolution("Int32", "Resolve", false));

        Assert.That(member1, Is.EqualTo(member2));
        Assert.That(member1.GetHashCode(), Is.EqualTo(member2.GetHashCode()));
        Assert.That(member1, Is.Not.EqualTo(member3));
    }

    [Test]
    public void Test_BaseTypeCall_Equality()
    {
        var call1 = new BaseTypeCall("Base", "T");
        var call2 = new BaseTypeCall("Base", "T");
        var call3 = new BaseTypeCall("Base2", "T");

        Assert.That(call1, Is.EqualTo(call2));
        Assert.That(call1.GetHashCode(), Is.EqualTo(call2.GetHashCode()));
        Assert.That(call1, Is.Not.EqualTo(call3));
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

        Assert.That(res1, Is.EqualTo(res2));
        Assert.That(res1.GetHashCode(), Is.EqualTo(res2.GetHashCode()));
        Assert.That(res1, Is.Not.EqualTo(res3));
        Assert.That(res1, Is.Not.EqualTo(res4));
        Assert.That(res1, Is.Not.EqualTo(res5));
        Assert.That(res5, Is.EqualTo(res6));
        Assert.That(res5.GetHashCode(), Is.EqualTo(res6.GetHashCode()));
        Assert.That(res5, Is.Not.EqualTo(res7));
    }

    [Test]
    public void Test_Resolution_EnumerableResolution_Equality()
    {
        var info1 = new EnumerableInfo(true, false, "Int32?", false);
        var info2 = new EnumerableInfo(true, false, "Int32?", false);
        var info3 = new EnumerableInfo(false, false, "Int32", false);

        var res1 = new EnumerableResolution("List", info1, false);
        var res2 = new EnumerableResolution("List", info2, false);
        var res3 = new EnumerableResolution("List", info3, false);
        var res4 = new EnumerableResolution("List", info1, true);

        Assert.That(res1, Is.EqualTo(res2));
        Assert.That(res1.GetHashCode(), Is.EqualTo(res2.GetHashCode()));
        Assert.That(res1, Is.Not.EqualTo(res3));
        Assert.That(res1, Is.Not.EqualTo(res4));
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
        EquatableArray<Resolution> defaultArr1 = default;
        EquatableArray<Resolution> defaultArr2 = default;
        var emptyArr1 = new EquatableArray<Resolution>(Array.Empty<Resolution>());
        var emptyArr2 = new EquatableArray<Resolution>(new Resolution[0]);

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
    public void Test_DiClassData_DefaultVsEmptyParameters_Inequality()
    {
        var baseClassData = CreateDefaultDiClassData() with
        {
            ConstructorParameters = default,
            InjectMethodParameters = default
        };

        var emptyParams = new EquatableArray<Resolution>(Array.Empty<Resolution>());

        var withEmptyConstructor = baseClassData with { ConstructorParameters = emptyParams };
        Assert.That(baseClassData, Is.Not.EqualTo(withEmptyConstructor));
        Assert.That(baseClassData.GetHashCode(), Is.Not.EqualTo(withEmptyConstructor.GetHashCode()));

        var withEmptyInject = baseClassData with { InjectMethodParameters = emptyParams };
        Assert.That(baseClassData, Is.Not.EqualTo(withEmptyInject));
        Assert.That(baseClassData.GetHashCode(), Is.Not.EqualTo(withEmptyInject.GetHashCode()));
    }

    private static DiClassData CreateDefaultDiClassData()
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
            Namespace: "TestNamespace",
            Accessibility: "public",
            TypeParameters: "T",
            TypeParameterConstraints: "where T : class",
            ObsoleteText: "",
            ConstructorParameters: constructorParams,
            RequiredMembers: default,
            InjectMethodParameters: injectParams,
            HasInitializeMethod: true,
            HasInitializeAsyncMethod: false,
            IsDisposable: false,
            BaseTypeCall: new BaseTypeCall("BaseExtensions", "T"),
            IsSealed: true,
            BaseTypesAndInterfaces: default,
            BaseDiTypesAndInterfaces: default,
            HasBaseDi: false
        );
    }

    private static InjectableClassData CreateDefaultInjectableClassData()
    {
        var injectParams = new EquatableArray<Resolution>(new Resolution[]
        {
            new ServiceResolution("String", "Resolve", false),
            CancellationTokenResolution.Instance
        });

        return new InjectableClassData(
            FileName: "TestFile_Injector",
            ClassName: "TestClass",
            InjectorClassName: "TestFile_Injector",
            Namespace: "TestNamespace",
            Accessibility: "public",
            TypeParameters: "T",
            TypeParameterConstraints: "where T : class",
            ObsoleteText: "",
            InjectMethodParameters: injectParams,
            BaseTypeCall: new BaseTypeCall("BaseInjector", "T"),
            IsAbstract: false,
            IsOpenGeneric: true,
            HasUnityPreserve: false
        );
    }
}
