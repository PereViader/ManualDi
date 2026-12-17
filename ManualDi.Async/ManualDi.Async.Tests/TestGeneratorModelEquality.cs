using System;
using NUnit.Framework;
using ManualDi.Async.Generators;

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

        // Let's verify each field modification changes equality and hash code
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { FileName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ClassName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { Accessibility = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameters = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameterConstraints = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ObsoleteText = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasInitializeMethod = !baseClassData.HasInitializeMethod }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasInitializeAsyncMethod = !baseClassData.HasInitializeAsyncMethod }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsDisposable = !baseClassData.IsDisposable }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsSealed = !baseClassData.IsSealed }));
        
        // BaseTypeCall modification
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { BaseTypeCall = new ManualDiSourceGenerator.BaseTypeCall("Base2", "T") }));
        
        // ConstructorParameters modification
        var diffConstructorParams = new EquatableArray<ManualDiSourceGenerator.Resolution>(new ManualDiSourceGenerator.Resolution[]
        {
            new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false)
        });
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ConstructorParameters = diffConstructorParams }));

        // InjectMethodParameters modification
        var diffInjectParams = new EquatableArray<ManualDiSourceGenerator.Resolution>(new ManualDiSourceGenerator.Resolution[]
        {
            new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false)
        });
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { InjectMethodParameters = diffInjectParams }));

        // RequiredMembers modification
        var diffRequiredMembers = new EquatableArray<ManualDiSourceGenerator.RequiredMember>(new ManualDiSourceGenerator.RequiredMember[]
        {
            new ManualDiSourceGenerator.RequiredMember("Prop", new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false))
        });
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { RequiredMembers = diffRequiredMembers }));
    }

    [Test]
    public void Test_RequiredMember_Equality()
    {
        var member1 = new ManualDiSourceGenerator.RequiredMember("Prop", new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false));
        var member2 = new ManualDiSourceGenerator.RequiredMember("Prop", new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false));
        var member3 = new ManualDiSourceGenerator.RequiredMember("Other", new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false));

        Assert.That(member1, Is.EqualTo(member2));
        Assert.That(member1.GetHashCode(), Is.EqualTo(member2.GetHashCode()));
        Assert.That(member1, Is.Not.EqualTo(member3));
    }

    [Test]
    public void Test_BaseTypeCall_Equality()
    {
        var call1 = new ManualDiSourceGenerator.BaseTypeCall("Base", "T");
        var call2 = new ManualDiSourceGenerator.BaseTypeCall("Base", "T");
        var call3 = new ManualDiSourceGenerator.BaseTypeCall("Base2", "T");

        Assert.That(call1, Is.EqualTo(call2));
        Assert.That(call1.GetHashCode(), Is.EqualTo(call2.GetHashCode()));
        Assert.That(call1, Is.Not.EqualTo(call3));
    }

    [Test]
    public void Test_Resolution_ServiceResolution_Equality()
    {
        var res1 = new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false);
        var res2 = new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false);
        var res3 = new ManualDiSourceGenerator.ServiceResolution("String", "Resolve", false);
        var res4 = new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", true);
        var res5 = new ManualDiSourceGenerator.ServiceResolution("Int32", "ResolveKeyed", false, "KeyA");
        var res6 = new ManualDiSourceGenerator.ServiceResolution("Int32", "ResolveKeyed", false, "KeyA");
        var res7 = new ManualDiSourceGenerator.ServiceResolution("Int32", "ResolveKeyed", false, "KeyB");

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
        var info1 = new ManualDiSourceGenerator.EnumerableInfo(true, false, "Int32?", false);
        var info2 = new ManualDiSourceGenerator.EnumerableInfo(true, false, "Int32?", false);
        var info3 = new ManualDiSourceGenerator.EnumerableInfo(false, false, "Int32", false);

        var res1 = new ManualDiSourceGenerator.EnumerableResolution("List", info1, false);
        var res2 = new ManualDiSourceGenerator.EnumerableResolution("List", info2, false);
        var res3 = new ManualDiSourceGenerator.EnumerableResolution("List", info3, false);
        var res4 = new ManualDiSourceGenerator.EnumerableResolution("List", info1, true);

        Assert.That(res1, Is.EqualTo(res2));
        Assert.That(res1.GetHashCode(), Is.EqualTo(res2.GetHashCode()));
        Assert.That(res1, Is.Not.EqualTo(res3));
        Assert.That(res1, Is.Not.EqualTo(res4));
    }

    [Test]
    public void Test_Resolution_RefResolution_Equality()
    {
        var inner1 = new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false);
        var inner2 = new ManualDiSourceGenerator.ServiceResolution("String", "Resolve", false);

        var res1 = new ManualDiSourceGenerator.RefResolution("int", inner1);
        var res2 = new ManualDiSourceGenerator.RefResolution("int", inner1);
        var res3 = new ManualDiSourceGenerator.RefResolution("string", inner1);
        var res4 = new ManualDiSourceGenerator.RefResolution("int", inner2);

        Assert.That(res1, Is.EqualTo(res2));
        Assert.That(res1.GetHashCode(), Is.EqualTo(res2.GetHashCode()));
        Assert.That(res1, Is.Not.EqualTo(res3));
        Assert.That(res1, Is.Not.EqualTo(res4));
    }

    [Test]
    public void Test_Singleton_Resolutions_Equality()
    {
        Assert.That(ManualDiSourceGenerator.OutResolution.Instance, Is.EqualTo(new ManualDiSourceGenerator.OutResolution()));
        Assert.That(ManualDiSourceGenerator.CancellationTokenResolution.Instance, Is.EqualTo(new ManualDiSourceGenerator.CancellationTokenResolution()));
        Assert.That(ManualDiSourceGenerator.ContainerResolution.Instance, Is.EqualTo(new ManualDiSourceGenerator.ContainerResolution()));

        Assert.That(ManualDiSourceGenerator.OutResolution.Instance, Is.Not.EqualTo(ManualDiSourceGenerator.CancellationTokenResolution.Instance));
        Assert.That(ManualDiSourceGenerator.CancellationTokenResolution.Instance, Is.Not.EqualTo(ManualDiSourceGenerator.ContainerResolution.Instance));
    }

    [Test]
    public void Test_EquatableArray_Equality()
    {
        var res1 = new ManualDiSourceGenerator.ServiceResolution("Int32", "Resolve", false);
        var res2 = new ManualDiSourceGenerator.ServiceResolution("String", "Resolve", false);

        var arr1 = new EquatableArray<ManualDiSourceGenerator.Resolution>(new ManualDiSourceGenerator.Resolution[] { res1, res2 });
        var arr2 = new EquatableArray<ManualDiSourceGenerator.Resolution>(new ManualDiSourceGenerator.Resolution[] { res1, res2 });
        var arrDifferentOrder = new EquatableArray<ManualDiSourceGenerator.Resolution>(new ManualDiSourceGenerator.Resolution[] { res2, res1 });
        var arrDifferentElement = new EquatableArray<ManualDiSourceGenerator.Resolution>(new ManualDiSourceGenerator.Resolution[] { res1 });

        Assert.That(arr1, Is.EqualTo(arr2));
        Assert.That(arr1.GetHashCode(), Is.EqualTo(arr2.GetHashCode()));
        Assert.That(arr1, Is.Not.EqualTo(arrDifferentOrder));
        Assert.That(arr1, Is.Not.EqualTo(arrDifferentElement));
    }

    [Test]
    public void Test_EquatableArray_DefaultVsEmpty_EqualityAndHashCode()
    {
        EquatableArray<ManualDiSourceGenerator.Resolution> defaultArr1 = default;
        EquatableArray<ManualDiSourceGenerator.Resolution> defaultArr2 = default;
        var emptyArr1 = new EquatableArray<ManualDiSourceGenerator.Resolution>(Array.Empty<ManualDiSourceGenerator.Resolution>());
        var emptyArr2 = new EquatableArray<ManualDiSourceGenerator.Resolution>(new ManualDiSourceGenerator.Resolution[0]);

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
            InjectMethodParameters = default
        };

        var emptyParams = new EquatableArray<ManualDiSourceGenerator.Resolution>(Array.Empty<ManualDiSourceGenerator.Resolution>());

        var withEmptyConstructor = baseClassData with { ConstructorParameters = emptyParams };
        Assert.That(baseClassData, Is.Not.EqualTo(withEmptyConstructor));
        Assert.That(baseClassData.GetHashCode(), Is.Not.EqualTo(withEmptyConstructor.GetHashCode()));

        var withEmptyInject = baseClassData with { InjectMethodParameters = emptyParams };
        Assert.That(baseClassData, Is.Not.EqualTo(withEmptyInject));
        Assert.That(baseClassData.GetHashCode(), Is.Not.EqualTo(withEmptyInject.GetHashCode()));
    }

    private ManualDiSourceGenerator.ClassData CreateDefaultClassData()
    {
        var constructorParams = new EquatableArray<ManualDiSourceGenerator.Resolution>(new ManualDiSourceGenerator.Resolution[]
        {
            new ManualDiSourceGenerator.ServiceResolution("String", "Resolve", false),
            ManualDiSourceGenerator.ContainerResolution.Instance
        });

        var injectParams = new EquatableArray<ManualDiSourceGenerator.Resolution>(new ManualDiSourceGenerator.Resolution[]
        {
            ManualDiSourceGenerator.CancellationTokenResolution.Instance
        });

        return new ManualDiSourceGenerator.ClassData(
            FileName: "TestFile",
            ClassName: "TestClass",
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
            BaseTypeCall: new ManualDiSourceGenerator.BaseTypeCall("BaseExtensions", "T"),
            IsSealed: true
        );
    }

    [Test]
    public void Test_InjectableClassData_Equality()
    {
        var classData1 = CreateDefaultInjectableClassData();
        var classData2 = CreateDefaultInjectableClassData();

        Assert.That(classData1, Is.EqualTo(classData2));
        Assert.That(classData1.GetHashCode(), Is.EqualTo(classData2.GetHashCode()));
        Assert.That(classData1 == classData2, Is.True);
    }

    [Test]
    public void Test_InjectableClassData_Inequality_DifferentFields()
    {
        var baseClassData = CreateDefaultInjectableClassData();

        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { FileName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ClassName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { InjectorClassName = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { Accessibility = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameters = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { TypeParameterConstraints = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { ObsoleteText = "Diff" }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsAbstract = !baseClassData.IsAbstract }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { IsOpenGeneric = !baseClassData.IsOpenGeneric }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { HasUnityPreserve = !baseClassData.HasUnityPreserve }));
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with
        {
            BaseTypeCall = new ManualDiInjectableSourceGenerator.BaseTypeCall("Base2_Injector", "T")
        }));

        var diffInjectParams = new EquatableArray<ManualDiInjectableSourceGenerator.Resolution>(new ManualDiInjectableSourceGenerator.Resolution[]
        {
            new ManualDiInjectableSourceGenerator.ServiceResolution("Int32", "Resolve")
        });
        Assert.That(baseClassData, Is.Not.EqualTo(baseClassData with { InjectMethodParameters = diffInjectParams }));
    }

    private ManualDiInjectableSourceGenerator.ClassData CreateDefaultInjectableClassData()
    {
        var injectParams = new EquatableArray<ManualDiInjectableSourceGenerator.Resolution>(new ManualDiInjectableSourceGenerator.Resolution[]
        {
            ManualDiInjectableSourceGenerator.CancellationTokenResolution.Instance
        });

        return new ManualDiInjectableSourceGenerator.ClassData(
            FileName: "TestInjector",
            ClassName: "TestClass",
            InjectorClassName: "TestInjector",
            Accessibility: "public",
            TypeParameters: "T",
            TypeParameterConstraints: "where T : class",
            ObsoleteText: "",
            InjectMethodParameters: injectParams,
            BaseTypeCall: new ManualDiInjectableSourceGenerator.BaseTypeCall("Base_Injector", "T"),
            IsAbstract: false,
            IsOpenGeneric: true,
            HasUnityPreserve: false
        );
    }
}
