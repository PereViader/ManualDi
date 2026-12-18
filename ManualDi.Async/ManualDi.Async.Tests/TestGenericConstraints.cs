using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ManualDi.Async.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NUnit.Framework;

namespace ManualDi.Async.Tests
{
    public class TestGenericConstraints
    {
        // --- Compile-time & Runtime types for real generator integration ---

        public interface IConstraintService { }

        public class ConstraintServiceImpl : IConstraintService { }

        [ManualDi]
        public class RuntimeUnmanaged<T> where T : unmanaged
        {
            public string Value { get; }
            public RuntimeUnmanaged(string value) => Value = value;
        }

        [ManualDi]
        public class RuntimeNullableClass<T> where T : class?
        {
            public T? Injected { get; private set; }
            public void Inject(T value) => Injected = value;
        }

        [ManualDi]
        public class RuntimeNullableInterface<T> where T : IConstraintService?
        {
            public IConstraintService? Injected { get; private set; }
            public void Inject(IConstraintService value) => Injected = value;
        }

        [ManualDi]
        public class RuntimeNullableValueBase<T>
        {
            public object? BaseInjected { get; private set; }
            public void Inject(object value) => BaseInjected = value;
        }

        [ManualDi]
        public class RuntimeNullableValueDerived : RuntimeNullableValueBase<int?>
        {
            public string? DerivedInjected { get; private set; }
            public void Inject(string value) => DerivedInjected = value;
        }

        [ManualDi]
        public sealed class RuntimeNullableValueSealedDerived : RuntimeNullableValueBase<int?>
        {
            public string? DerivedInjected { get; private set; }
            public void Inject(string value) => DerivedInjected = value;
        }

        [ManualDiInjectable]
        public class RuntimeInjectableUnmanaged<T> where T : unmanaged
        {
            public object? Injected { get; private set; }
            public void Inject(object value) => Injected = value;
        }

        [ManualDiInjectable]
        public class RuntimeInjectableUnmanagedDerived : RuntimeInjectableUnmanaged<int>
        {
            public string? DerivedInjected { get; private set; }
            public void Inject(string value) => DerivedInjected = value;
        }

        [ManualDiInjectable]
        public class RuntimeInjectableBase<T>
        {
            public object? BaseInjected { get; private set; }
            public void Inject(object value) => BaseInjected = value;
        }

        [ManualDiInjectable]
        public class RuntimeInjectableNullableValueDerived : RuntimeInjectableBase<int?>
        {
            public string? DerivedInjected { get; private set; }
            public void Inject(string value) => DerivedInjected = value;
        }

        [Test]
        public async Task Runtime_UnmanagedConstraint_BindsAndResolves()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("42");
                b.Bind<RuntimeUnmanaged<int>>().Default().FromConstructor();
            }).Build(default);

            var resolved = container.Resolve<RuntimeUnmanaged<int>>();
            Assert.That(resolved.Value, Is.EqualTo("42"));
        }

        [Test]
        public async Task Runtime_NullableClassAndInterfaceConstraints_BindAndInject()
        {
            var impl = new ConstraintServiceImpl();
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
                b.Bind<IConstraintService>().FromInstance(impl);
                b.Bind<RuntimeNullableClass<string?>>().Default().FromConstructor();
                b.Bind<RuntimeNullableInterface<IConstraintService?>>().Default().FromConstructor();
            }).Build(default);

            Assert.That(container.Resolve<RuntimeNullableClass<string?>>().Injected, Is.EqualTo("hello"));
            Assert.That(container.Resolve<RuntimeNullableInterface<IConstraintService?>>().Injected, Is.SameAs(impl));
        }

        [Test]
        public async Task Runtime_NullableValueTypeBaseArgument_InjectsBaseAndDerived()
        {
            var baseDep = new object();
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(baseDep);
                b.Bind<string>().FromInstance("derived");
                b.Bind<RuntimeNullableValueDerived>().Default().FromConstructor();
                b.Bind<RuntimeNullableValueSealedDerived>().Default().FromConstructor();
            }).Build(default);

            var derived = container.Resolve<RuntimeNullableValueDerived>();
            Assert.That(derived.BaseInjected, Is.SameAs(baseDep));
            Assert.That(derived.DerivedInjected, Is.EqualTo("derived"));

            var sealedDerived = container.Resolve<RuntimeNullableValueSealedDerived>();
            Assert.That(sealedDerived.BaseInjected, Is.SameAs(baseDep));
            Assert.That(sealedDerived.DerivedInjected, Is.EqualTo("derived"));
        }

        [Test]
        public async Task Runtime_Injectable_UnmanagedAndNullableValueTypeBase_InjectsBaseAndDerived()
        {
            var baseDep = new object();
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(baseDep);
                b.Bind<string>().FromInstance("inj");
            }).Build(default);

            var unmanagedDerived = new RuntimeInjectableUnmanagedDerived();
            ManualDiInjector.Inject(unmanagedDerived, container);
            Assert.That(unmanagedDerived.Injected, Is.SameAs(baseDep));
            Assert.That(unmanagedDerived.DerivedInjected, Is.EqualTo("inj"));

            var nullableDerived = new RuntimeInjectableNullableValueDerived();
            ManualDiInjector.Inject(nullableDerived, container);
            Assert.That(nullableDerived.BaseInjected, Is.SameAs(baseDep));
            Assert.That(nullableDerived.DerivedInjected, Is.EqualTo("inj"));
        }

        // --- Generator tests for ManualDiSourceGenerator & ManualDiInjectableSourceGenerator ---

        [Test]
        public void Generator_UnmanagedConstraint_EmitsValidConstraintWithoutStruct()
        {
            const string sharedTypes = """
                using System;
                using ManualDi.Async;

                namespace TestNamespace
                {
                    [ManualDi]
                    [ManualDiInjectable]
                    public class UnmanagedOnly<T> where T : unmanaged
                    {
                        public UnmanagedOnly(object x) { }
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public sealed class SealedUnmanaged<T> where T : unmanaged, IComparable<T>
                    {
                        public SealedUnmanaged(object x) { }
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedUnmanaged : UnmanagedOnly<int>
                    {
                        public DerivedUnmanaged(object x) : base(x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class StructOnly<T> where T : struct, IComparable<T>
                    {
                        public StructOnly(object x) { }
                        public void Inject(object x) { }
                    }
                """;

            const string diCaller = """
                    public static class Caller
                    {
                        public static void Call(DiContainerBindings b)
                        {
                            b.Bind<UnmanagedOnly<int>>().Default().FromConstructor();
                            b.Bind<SealedUnmanaged<int>>().Default().FromConstructor();
                            b.Bind<DerivedUnmanaged>().Default().FromConstructor();
                            b.Bind<StructOnly<int>>().Default().FromConstructor();
                        }
                    }
                }
                """;

            const string injCaller = """
                    public static class Caller
                    {
                        public static void Call(IDiContainer c)
                        {
                            ManualDi_TestNamespace_UnmanagedOnly_T_Injector.Inject<int>(new UnmanagedOnly<int>(new object()), c);
                            ManualDi_TestNamespace_SealedUnmanaged_T_Injector.Inject<int>(new SealedUnmanaged<int>(new object()), c);
                            ManualDi_TestNamespace_DerivedUnmanaged_Injector.Inject(new DerivedUnmanaged(new object()), c);
                            ManualDi_TestNamespace_StructOnly_T_Injector.Inject<int>(new StructOnly<int>(new object()), c);
                        }
                    }
                }
                """;

            var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(sharedTypes + "\n" + diCaller);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));
            var allDiCode = string.Join("\n", diCode);
            Assert.That(allDiCode, Does.Contain("where T : unmanaged"));
            Assert.That(allDiCode, Does.Not.Contain("struct, unmanaged"));
            Assert.That(allDiCode, Does.Not.Contain("unmanaged, struct"));
            Assert.That(allDiCode, Does.Contain("where T : struct, global::System.IComparable<T>"));

            var (injCode, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(sharedTypes + "\n" + injCaller);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics: " + string.Join("\n", injDiagnostics));
            var allInjCode = string.Join("\n", injCode);
            Assert.That(allInjCode, Does.Contain("where T : unmanaged"));
            Assert.That(allInjCode, Does.Not.Contain("struct, unmanaged"));
            Assert.That(allInjCode, Does.Not.Contain("unmanaged, struct"));
            Assert.That(allInjCode, Does.Contain("where T : struct, global::System.IComparable<T>"));
        }

        [Test]
        public void Generator_NullableClassConstraint_PreservesQuestionMark()
        {
            const string sharedTypes = """
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public interface IFoo { }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableClassOnly<T> where T : class?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableClassWithNew<T> where T : class?, new()
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableClassWithInterface<T> where T : class?, IFoo?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NonNullableClass<T> where T : class
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedNullableClass : NullableClassOnly<string?>
                    {
                    }
                """;

            const string diCaller = """
                    public static class Caller
                    {
                        public static void Call(DiContainerBindings b)
                        {
                            b.Bind<NullableClassOnly<string?>>().Default().FromConstructor();
                            b.Bind<NullableClassWithNew<object?>>().Default().FromConstructor();
                            b.Bind<NullableClassWithInterface<IFoo?>>().Default().FromConstructor();
                            b.Bind<NonNullableClass<string>>().Default().FromConstructor();
                            b.Bind<DerivedNullableClass>().Default().FromConstructor();
                        }
                    }
                }
                """;

            const string injCaller = """
                    public static class Caller
                    {
                        public static void Call(IDiContainer c)
                        {
                            ManualDi_TestNamespace_NullableClassOnly_T_Injector.Inject<string?>(new NullableClassOnly<string?>(), c);
                            ManualDi_TestNamespace_NullableClassWithNew_T_Injector.Inject<object?>(new NullableClassWithNew<object?>(), c);
                            ManualDi_TestNamespace_NullableClassWithInterface_T_Injector.Inject<IFoo?>(new NullableClassWithInterface<IFoo?>(), c);
                            ManualDi_TestNamespace_NonNullableClass_T_Injector.Inject<string>(new NonNullableClass<string>(), c);
                            ManualDi_TestNamespace_DerivedNullableClass_Injector.Inject(new DerivedNullableClass(), c);
                        }
                    }
                }
                """;

            var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(sharedTypes + "\n" + diCaller);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));
            var allDiCode = string.Join("\n", diCode);
            Assert.That(allDiCode, Does.Contain("where T : class?"));
            Assert.That(allDiCode, Does.Contain("where T : class?, new()"));
            Assert.That(allDiCode, Does.Contain("where T : class?, global::TestNamespace.IFoo?"));

            var (injCode, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(sharedTypes + "\n" + injCaller);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics: " + string.Join("\n", injDiagnostics));
            var allInjCode = string.Join("\n", injCode);
            Assert.That(allInjCode, Does.Contain("where T : class?"));
            Assert.That(allInjCode, Does.Contain("where T : class?, new()"));
            Assert.That(allInjCode, Does.Contain("where T : class?, global::TestNamespace.IFoo?"));
        }

        [Test]
        public void Generator_NullableTypeConstraints_PreservesNullabilityAndGlobalPrefix()
        {
            const string sharedTypes = """
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public interface IFoo { }
                    public interface IGenericFoo<T> { }
                    public class BaseConstraint { }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableInterface<T> where T : IFoo?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableBaseClass<T> where T : BaseConstraint?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableGenericInterface<T> where T : IGenericFoo<string?>?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableTypeParamRef<T, U> where U : class where T : U?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableTypeParamUnconstrained<T, U> where T : U?
                    {
                        public void Inject(object x) { }
                    }
                """;

            const string diCaller = """
                    public static class Caller
                    {
                        public static void Call(DiContainerBindings b)
                        {
                            b.Bind<NullableInterface<IFoo?>>().Default().FromConstructor();
                            b.Bind<NullableBaseClass<BaseConstraint?>>().Default().FromConstructor();
                            b.Bind<NullableGenericInterface<IGenericFoo<string?>?>>().Default().FromConstructor();
                            b.Bind<NullableTypeParamRef<string?, string>>().Default().FromConstructor();
                            b.Bind<NullableTypeParamUnconstrained<string?, string>>().Default().FromConstructor();
                        }
                    }
                }
                """;

            const string injCaller = """
                    public static class Caller
                    {
                        public static void Call(IDiContainer c)
                        {
                            ManualDi_TestNamespace_NullableInterface_T_Injector.Inject<IFoo?>(new NullableInterface<IFoo?>(), c);
                            ManualDi_TestNamespace_NullableBaseClass_T_Injector.Inject<BaseConstraint?>(new NullableBaseClass<BaseConstraint?>(), c);
                            ManualDi_TestNamespace_NullableGenericInterface_T_Injector.Inject<IGenericFoo<string?>?>(new NullableGenericInterface<IGenericFoo<string?>?>(), c);
                            ManualDi_TestNamespace_NullableTypeParamRef_T_U_Injector.Inject<string?, string>(new NullableTypeParamRef<string?, string>(), c);
                            ManualDi_TestNamespace_NullableTypeParamUnconstrained_T_U_Injector.Inject<string?, string>(new NullableTypeParamUnconstrained<string?, string>(), c);
                        }
                    }
                }
                """;

            var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(sharedTypes + "\n" + diCaller);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));
            var allDiCode = string.Join("\n", diCode);
            Assert.That(allDiCode, Does.Contain("where T : global::TestNamespace.IFoo?"));
            Assert.That(allDiCode, Does.Contain("where T : global::TestNamespace.BaseConstraint?"));
            Assert.That(allDiCode, Does.Contain("where T : global::TestNamespace.IGenericFoo<string?>?"));
            Assert.That(allDiCode, Does.Contain("where T : U?"));

            var (injCode, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(sharedTypes + "\n" + injCaller);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics: " + string.Join("\n", injDiagnostics));
            var allInjCode = string.Join("\n", injCode);
            Assert.That(allInjCode, Does.Contain("where T : global::TestNamespace.IFoo?"));
            Assert.That(allInjCode, Does.Contain("where T : global::TestNamespace.BaseConstraint?"));
            Assert.That(allInjCode, Does.Contain("where T : global::TestNamespace.IGenericFoo<string?>?"));
            Assert.That(allInjCode, Does.Contain("where T : U?"));
        }

        [Test]
        public void Generator_NullableBaseTypeArguments_PreservesNullableInBaseCalls()
        {
            const string sharedTypes = """
                using ManualDi.Async;

                namespace TestNamespace
                {
                    [ManualDi]
                    [ManualDiInjectable]
                    public class Base<T>
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedNullableInt : Base<int?>
                    {
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public sealed class SealedDerivedNullableInt : Base<int?>
                    {
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedGenericNullableStruct<T> : Base<T?> where T : struct
                    {
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class BaseNullableRef<T> where T : class?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedNullableString : BaseNullableRef<string?>
                    {
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class MultiBase<T1, T2> where T2 : class?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedMulti : MultiBase<int?, string?>
                    {
                    }

                    public class Outer<TOuter>
                    {
                        [ManualDi]
                        [ManualDiInjectable]
                        public class NestedBase<TInner>
                        {
                            public void Inject(object x) { }
                        }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedFromNestedNullable : Outer<int?>.NestedBase<double?>
                    {
                    }
                """;

            const string diCaller = """
                    public static class Caller
                    {
                        public static void Call(DiContainerBindings b)
                        {
                            b.Bind<DerivedNullableInt>().Default().FromConstructor();
                            b.Bind<SealedDerivedNullableInt>().Default().FromConstructor();
                            b.Bind<DerivedGenericNullableStruct<int>>().Default().FromConstructor();
                            b.Bind<DerivedNullableString>().Default().FromConstructor();
                            b.Bind<DerivedMulti>().Default().FromConstructor();
                            b.Bind<DerivedFromNestedNullable>().Default().FromConstructor();
                        }
                    }
                }
                """;

            const string injCaller = """
                    public static class Caller
                    {
                        public static void Call(IDiContainer c)
                        {
                            ManualDi_TestNamespace_DerivedNullableInt_Injector.Inject(new DerivedNullableInt(), c);
                            ManualDi_TestNamespace_SealedDerivedNullableInt_Injector.Inject(new SealedDerivedNullableInt(), c);
                            ManualDi_TestNamespace_DerivedGenericNullableStruct_T_Injector.Inject<int>(new DerivedGenericNullableStruct<int>(), c);
                            ManualDi_TestNamespace_DerivedNullableString_Injector.Inject(new DerivedNullableString(), c);
                            ManualDi_TestNamespace_DerivedMulti_Injector.Inject(new DerivedMulti(), c);
                            ManualDi_TestNamespace_DerivedFromNestedNullable_Injector.Inject(new DerivedFromNestedNullable(), c);
                        }
                    }
                }
                """;

            var (_, diDiagnostics) = GeneratorTestHelper.Generate(sharedTypes + "\n" + diCaller);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));

            var (_, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(sharedTypes + "\n" + injCaller);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics: " + string.Join("\n", injDiagnostics));
        }

        [Test]
        public void Generator_EdgeCases_KeywordTypeParamsIntermediateBaseNotNullAndNullableDisable()
        {
            const string sharedTypes = """
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public interface IFoo { }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class KeywordConstraints<@event, @class, @int>
                        where @event : unmanaged
                        where @class : class?
                        where @int : IFoo?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NotNullAndUnconstrained<TNotNull, TPlain> where TNotNull : notnull, IFoo
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDiInjectable]
                    public class InjectableGenericBase<T>
                    {
                        public void Inject(object x) { }
                    }

                    public class UnattributedMiddle : InjectableGenericBase<int?>
                    {
                    }

                    [ManualDiInjectable]
                    public class InjectableLeafOverMiddle : UnattributedMiddle
                    {
                    }

                #nullable disable
                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableDisabledClassConstraint<T> where T : class
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableDisabledBase<T>
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class NullableDisabledDerived : NullableDisabledBase<int?>
                    {
                    }
                #nullable restore
                """;

            const string diCaller = """
                    public static class Caller
                    {
                        public static void Call(DiContainerBindings b)
                        {
                            b.Bind<KeywordConstraints<int, string?, IFoo?>>().Default().FromConstructor();
                            b.Bind<NotNullAndUnconstrained<IFoo, int>>().Default().FromConstructor();
                            b.Bind<NullableDisabledClassConstraint<string>>().Default().FromConstructor();
                            b.Bind<NullableDisabledDerived>().Default().FromConstructor();
                        }
                    }
                }
                """;

            const string injCaller = """
                    public static class Caller
                    {
                        public static void Call(IDiContainer c)
                        {
                            ManualDi_TestNamespace_KeywordConstraints_event_class_int_Injector.Inject<int, string?, IFoo?>(new KeywordConstraints<int, string?, IFoo?>(), c);
                            ManualDi_TestNamespace_NotNullAndUnconstrained_TNotNull_TPlain_Injector.Inject<IFoo, int>(new NotNullAndUnconstrained<IFoo, int>(), c);
                            ManualDi_TestNamespace_InjectableLeafOverMiddle_Injector.Inject(new InjectableLeafOverMiddle(), c);
                            ManualDi_TestNamespace_NullableDisabledClassConstraint_T_Injector.Inject<string>(new NullableDisabledClassConstraint<string>(), c);
                            ManualDi_TestNamespace_NullableDisabledDerived_Injector.Inject(new NullableDisabledDerived(), c);
                        }
                    }
                }
                """;

            var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(sharedTypes + "\n" + diCaller);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));
            var allDiCode = string.Join("\n", diCode);
            Assert.That(allDiCode, Does.Contain("where @event : unmanaged where @class : class? where @int : global::TestNamespace.IFoo?"));
            Assert.That(allDiCode, Does.Contain("where TNotNull : notnull, global::TestNamespace.IFoo"));
            Assert.That(allDiCode, Does.Not.Contain("where TPlain"));

            var (injCode, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(sharedTypes + "\n" + injCaller);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics: " + string.Join("\n", injDiagnostics));
            var allInjCode = string.Join("\n", injCode);
            Assert.That(allInjCode, Does.Contain("where @event : unmanaged where @class : class? where @int : global::TestNamespace.IFoo?"));
            Assert.That(allInjCode, Does.Contain("where TNotNull : notnull, global::TestNamespace.IFoo"));
            Assert.That(allInjCode, Does.Not.Contain("where TPlain"));
        }

        [Test]
        public void Generator_ObliviousNullableDisableAndComplexConstraints_NoDiagnostics()
        {
            const string sharedTypes = """
                using System;
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public interface IFoo { }
                    public class GenericBase<T> { }

                #nullable disable
                    [ManualDi]
                    [ManualDiInjectable]
                    public class ObliviousClass<T> where T : class
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class ObliviousInterface<T> where T : IFoo
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class ObliviousEnum<T> where T : Enum
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class ObliviousDelegate<T> where T : Delegate
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class ObliviousTypeParamUnconstrained<T, U> where T : U
                    {
                        public void Inject(object x) { }
                    }
                #nullable restore

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedFromObliviousClass : ObliviousClass<string?> { }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedFromObliviousInterface : ObliviousInterface<IFoo?> { }

                    public class OuterConstrained<TOuter> where TOuter : class?
                    {
                        [ManualDi]
                        [ManualDiInjectable]
                        public class InnerConstrained<TInner> where TInner : unmanaged
                        {
                            public void Inject(object x) { }
                        }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedFromOuterInner : OuterConstrained<string?>.InnerConstrained<int> { }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class KeywordAsConstraint<T, @event> where @event : class where T : @event?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class ComplexConstraintTypes<T1, T2, T3>
                        where T1 : GenericBase<int?>?
                        where T2 : IEquatable<int?>
                        where T3 : GenericBase<string?>
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class UnmanagedWithNullableParam<T> where T : unmanaged
                    {
                        public UnmanagedWithNullableParam(object? value) { }
                        public void Inject(object? value) { }
                    }
                """;

            const string diCaller = """
                    public static class Caller
                    {
                        public static void Call(DiContainerBindings b)
                        {
                            b.Bind<ObliviousClass<string?>>().Default().FromConstructor();
                            b.Bind<ObliviousClass<string>>().Default().FromConstructor();
                            b.Bind<ObliviousInterface<IFoo?>>().Default().FromConstructor();
                            b.Bind<ObliviousInterface<IFoo>>().Default().FromConstructor();
                            b.Bind<ObliviousEnum<DayOfWeek>>().Default().FromConstructor();
                            b.Bind<ObliviousDelegate<Action?>>().Default().FromConstructor();
                            b.Bind<ObliviousTypeParamUnconstrained<string?, string?>>().Default().FromConstructor();
                            b.Bind<ObliviousTypeParamUnconstrained<int, int>>().Default().FromConstructor();
                            b.Bind<DerivedFromObliviousClass>().Default().FromConstructor();
                            b.Bind<DerivedFromObliviousInterface>().Default().FromConstructor();
                            b.Bind<OuterConstrained<string?>.InnerConstrained<int>>().Default().FromConstructor();
                            b.Bind<DerivedFromOuterInner>().Default().FromConstructor();
                            b.Bind<KeywordAsConstraint<string?, string>>().Default().FromConstructor();
                            b.Bind<UnmanagedWithNullableParam<int>>().Default().FromConstructor();
                        }
                    }
                }
                """;

            const string injCaller = """
                    public static class Caller
                    {
                        public static void Call(IDiContainer c)
                        {
                            ManualDi_TestNamespace_ObliviousClass_T_Injector.Inject<string?>(new ObliviousClass<string?>(), c);
                            ManualDi_TestNamespace_ObliviousInterface_T_Injector.Inject<IFoo?>(new ObliviousInterface<IFoo?>(), c);
                            ManualDi_TestNamespace_ObliviousEnum_T_Injector.Inject<DayOfWeek>(new ObliviousEnum<DayOfWeek>(), c);
                            ManualDi_TestNamespace_ObliviousDelegate_T_Injector.Inject<Action?>(new ObliviousDelegate<Action?>(), c);
                            ManualDi_TestNamespace_ObliviousTypeParamUnconstrained_T_U_Injector.Inject<string?, string?>(new ObliviousTypeParamUnconstrained<string?, string?>(), c);
                            ManualDi_TestNamespace_ObliviousTypeParamUnconstrained_T_U_Injector.Inject<int, int>(new ObliviousTypeParamUnconstrained<int, int>(), c);
                            ManualDi_TestNamespace_DerivedFromObliviousClass_Injector.Inject(new DerivedFromObliviousClass(), c);
                            ManualDi_TestNamespace_DerivedFromObliviousInterface_Injector.Inject(new DerivedFromObliviousInterface(), c);
                            ManualDi_TestNamespace_OuterConstrained_TOuter_InnerConstrained_TInner_Injector.Inject<string?, int>(new OuterConstrained<string?>.InnerConstrained<int>(), c);
                            ManualDi_TestNamespace_DerivedFromOuterInner_Injector.Inject(new DerivedFromOuterInner(), c);
                            ManualDi_TestNamespace_KeywordAsConstraint_T_event_Injector.Inject<string?, string>(new KeywordAsConstraint<string?, string>(), c);
                            ManualDi_TestNamespace_UnmanagedWithNullableParam_T_Injector.Inject<int>(new UnmanagedWithNullableParam<int>(null), c);
                        }
                    }
                }
                """;

            var (_, diDiagnostics) = GeneratorTestHelper.Generate(sharedTypes + "\n" + diCaller);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics:\n" + string.Join("\n", diDiagnostics));

            var (_, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(sharedTypes + "\n" + injCaller);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics:\n" + string.Join("\n", injDiagnostics));
        }

        [Test]
        public void Generator_CrossAssemblyMetadataBaseClasses_PreservesNullableAndConstraints()
        {
            var baseReferences = AppDomain.CurrentDomain
                .GetAssemblies()
                .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location) && !a.Location.Contains("ManualDi.Async.Tests.dll"))
                .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
                .ToList();
            baseReferences.Add(MetadataReference.CreateFromFile(typeof(IDiContainer).Assembly.Location));

            const string externalCode = """
                using ManualDi.Async;

                namespace ExternalNs
                {
                    [ManualDi]
                    [ManualDiInjectable]
                    public class ExternalBase<T>
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class ExternalNullableClassBase<T> where T : class?
                    {
                        public void Inject(object x) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class ExternalUnmanagedBase<T> where T : unmanaged
                    {
                        public void Inject(object x) { }
                    }
                }
                """;

            var externalCompilation = CSharpCompilation.Create(
                "ExternalAsm",
                [CSharpSyntaxTree.ParseText(SourceText.From(externalCode, Encoding.UTF8))],
                baseReferences,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                    .WithNullableContextOptions(NullableContextOptions.Enable));

            var extDriver = CSharpGeneratorDriver.Create(
                new ManualDiSourceGenerator().AsSourceGenerator(),
                new ManualDiInjectableSourceGenerator().AsSourceGenerator());
            extDriver.RunGeneratorsAndUpdateCompilation(externalCompilation, out var extOutputCompilation, out var extGenDiagnostics);
            Assert.That(extGenDiagnostics, Is.Empty);

            using var ms = new MemoryStream();
            var emitResult = extOutputCompilation.Emit(ms);
            Assert.That(emitResult.Success, Is.True, "External assembly emit failed:\n" + string.Join("\n", emitResult.Diagnostics));
            ms.Position = 0;

            var consumerReferences = baseReferences.ToList();
            consumerReferences.Add(MetadataReference.CreateFromStream(ms));

            const string consumerCode = """
                using ManualDi.Async;
                using ExternalNs;

                namespace ConsumerNs
                {
                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedExternalNullableInt : ExternalBase<int?> { }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedExternalNullableString : ExternalNullableClassBase<string?> { }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class DerivedExternalUnmanaged : ExternalUnmanagedBase<int> { }

                    public static class Caller
                    {
                        public static void Call(DiContainerBindings b, IDiContainer c)
                        {
                            b.Bind<DerivedExternalNullableInt>().Default().FromConstructor();
                            b.Bind<DerivedExternalNullableString>().Default().FromConstructor();
                            b.Bind<DerivedExternalUnmanaged>().Default().FromConstructor();
                            ManualDi_ConsumerNs_DerivedExternalNullableInt_Injector.Inject(new DerivedExternalNullableInt(), c);
                            ManualDi_ConsumerNs_DerivedExternalNullableString_Injector.Inject(new DerivedExternalNullableString(), c);
                            ManualDi_ConsumerNs_DerivedExternalUnmanaged_Injector.Inject(new DerivedExternalUnmanaged(), c);
                        }
                    }
                }
                """;

            var consumerCompilation = CSharpCompilation.Create(
                "ConsumerAsm",
                [CSharpSyntaxTree.ParseText(SourceText.From(consumerCode, Encoding.UTF8))],
                consumerReferences,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                    .WithNullableContextOptions(NullableContextOptions.Enable));

            var consumerDriver = CSharpGeneratorDriver.Create(
                new ManualDiSourceGenerator().AsSourceGenerator(),
                new ManualDiInjectableSourceGenerator().AsSourceGenerator());
            consumerDriver.RunGeneratorsAndUpdateCompilation(consumerCompilation, out var consumerOutput, out var consumerGenDiagnostics);
            Assert.That(consumerGenDiagnostics, Is.Empty);

            var diagnostics = consumerOutput.GetDiagnostics();
            Assert.That(diagnostics, Is.Empty, "Cross-assembly diagnostics:\n" + string.Join("\n", diagnostics));
        }
    }
}
