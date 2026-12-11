using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace ManualDi.Sync.Tests
{
    [TestFixture]
    public class TestParameterResolutionEdgeCases
    {
        public struct KeyA { }
        public struct KeyB { }
        public interface IMarker { }
        public struct MarkerStruct : IMarker { }
        public class MarkerClass : IMarker { }

        // --- Runtime test types ---

        [ManualDi]
        public class KeyedNullableValueService
        {
            public int? Primary { get; }
            public int? Missing { get; }
            public int? InjectedPrimary { get; private set; }
            public int? InjectedMissing { get; private set; }

            public KeyedNullableValueService(
                [Keyed(typeof(KeyA))] int? primary,
                [Keyed(typeof(KeyB))] int? missing)
            {
                Primary = primary;
                Missing = missing;
            }

            public void Inject(
                [Keyed(typeof(KeyA))] int? primary,
                [Keyed(typeof(KeyB))] int? missing)
            {
                InjectedPrimary = primary;
                InjectedMissing = missing;
            }
        }

        [ManualDi]
        public class UnconstrainedGenericNullableService<T>
        {
            public T? Value { get; }
            public T? KeyedValue { get; }
            public T? InjectedValue { get; private set; }

            public UnconstrainedGenericNullableService(
                T? value,
                [Keyed(typeof(KeyA))] T? keyedValue)
            {
                Value = value;
                KeyedValue = keyedValue;
            }

            public void Inject(T? value)
            {
                InjectedValue = value;
            }
        }

        [ManualDi]
        public class InterfaceConstrainedGenericNullableService<T> where T : IMarker
        {
            public T? Value { get; }

            public InterfaceConstrainedGenericNullableService(T? value)
            {
                Value = value;
            }
        }

        [ManualDi]
        public class MultiDimArrayService
        {
            public int[,] Matrix { get; }
            public int[,]? OptionalMatrix { get; }
            public int[,]? InjectedMatrix { get; private set; }

            public MultiDimArrayService(int[,] matrix, [Keyed(typeof(KeyA))] int[,]? optionalMatrix)
            {
                Matrix = matrix;
                OptionalMatrix = optionalMatrix;
            }

            public void Inject(int[,] matrix)
            {
                InjectedMatrix = matrix;
            }
        }

        [ManualDi]
        public class RefParameterService
        {
            public int CtorInt { get; }
            public IEnumerable<string> CtorItems { get; }
            public int InjectedInt { get; private set; }
            public IReadOnlyList<string> InjectedItems { get; private set; } = Array.Empty<string>();
            public bool HasContainer { get; private set; }

            public RefParameterService(ref int value, ref IEnumerable<string> items)
            {
                CtorInt = value;
                value = -1;
                CtorItems = items;
            }

            public void Inject(ref int value, ref IReadOnlyList<string> items, ref IDiContainer container)
            {
                InjectedInt = value;
                InjectedItems = items;
                HasContainer = container is not null;
            }
        }

        [ManualDi]
        public class RefWithRequiredMemberService
        {
            public int CtorInt { get; }
            public required string RequiredProp { get; init; }

            public RefWithRequiredMemberService(ref int value)
            {
                CtorInt = value;
            }
        }

        [ManualDi]
        public class GenericMethodsIgnoredService
        {
            public bool GenericInjectCalled { get; private set; }
            public bool GenericInitCalled { get; private set; }
            public bool NonGenericInitCalled { get; private set; }

            public void Inject<T>(T value)
            {
                GenericInjectCalled = true;
            }

            public void Initialize<T>()
            {
                GenericInitCalled = true;
            }

            public void Initialize()
            {
                NonGenericInitCalled = true;
            }
        }

        [ManualDiInjectable]
        public class InjectableEdgeCaseTarget
        {
            public int? KeyedInt { get; private set; }
            public int? MissingKeyedInt { get; private set; }
            public int[,]? Matrix { get; private set; }
            public long RefLong { get; private set; }

            public void Inject(
                [Keyed(typeof(KeyA))] int? keyedInt,
                [Keyed(typeof(KeyB))] int? missingKeyedInt,
                int[,] matrix,
                ref long refLong)
            {
                KeyedInt = keyedInt;
                MissingKeyedInt = missingKeyedInt;
                Matrix = matrix;
                RefLong = refLong;
                refLong = -1;
            }
        }

        [ManualDiInjectable]
        public class InjectableGenericMethodIgnoredTarget
        {
            public bool GenericInjectCalled { get; private set; }

            public void Inject<T>(T value)
            {
                GenericInjectCalled = true;
            }
        }

        // --- Runtime tests ---

        [Test]
        public void Runtime_KeyedNullableValueType_ResolvesBoundAndMissing()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<int, KeyA>().FromInstance(42);
                b.Bind<KeyedNullableValueService>().Default().FromConstructor();
            }).Build();

            var service = container.Resolve<KeyedNullableValueService>();
            Assert.That(service.Primary, Is.EqualTo(42));
            Assert.That(service.Missing, Is.Null);
            Assert.That(service.InjectedPrimary, Is.EqualTo(42));
            Assert.That(service.InjectedMissing, Is.Null);
        }

        [Test]
        public void Runtime_UnconstrainedGenericNullable_ResolvesBoundAndMissingForValueAndRefTypes()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("bound");
                b.BindKeyed<int, KeyA>().FromInstance(7);
                b.Bind<UnconstrainedGenericNullableService<string>>().Default().FromConstructor();
                b.Bind<UnconstrainedGenericNullableService<int>>().Default().FromConstructor();
                b.Bind<UnconstrainedGenericNullableService<double>>().Default().FromConstructor();
                b.Bind<InterfaceConstrainedGenericNullableService<MarkerStruct>>().Default().FromConstructor();
                b.Bind<InterfaceConstrainedGenericNullableService<MarkerClass>>().Default().FromConstructor();
            }).Build();

            var strSvc = container.Resolve<UnconstrainedGenericNullableService<string>>();
            Assert.That(strSvc.Value, Is.EqualTo("bound"));
            Assert.That(strSvc.KeyedValue, Is.Null);
            Assert.That(strSvc.InjectedValue, Is.EqualTo("bound"));

            var intSvc = container.Resolve<UnconstrainedGenericNullableService<int>>();
            Assert.That(intSvc.Value, Is.EqualTo(7));
            Assert.That(intSvc.KeyedValue, Is.EqualTo(7));
            Assert.That(intSvc.InjectedValue, Is.EqualTo(7));

            var doubleSvc = container.Resolve<UnconstrainedGenericNullableService<double>>();
            Assert.That(doubleSvc.Value, Is.EqualTo(0d));
            Assert.That(doubleSvc.KeyedValue, Is.EqualTo(0d));
            Assert.That(doubleSvc.InjectedValue, Is.EqualTo(0d));

            var markerStructSvc = container.Resolve<InterfaceConstrainedGenericNullableService<MarkerStruct>>();
            Assert.That(markerStructSvc.Value, Is.EqualTo(default(MarkerStruct)));

            var markerClassSvc = container.Resolve<InterfaceConstrainedGenericNullableService<MarkerClass>>();
            Assert.That(markerClassSvc.Value, Is.Null);
        }

        [Test]
        public void Runtime_MultiDimensionalArray_ResolvesAsSingleService()
        {
            var matrix = new int[,] { { 1, 2 }, { 3, 4 } };

            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int[,]>().FromInstance(matrix);
                b.Bind<MultiDimArrayService>().Default().FromConstructor();
            }).Build();

            var service = container.Resolve<MultiDimArrayService>();
            Assert.That(service.Matrix, Is.SameAs(matrix));
            Assert.That(service.OptionalMatrix, Is.Null);
            Assert.That(service.InjectedMatrix, Is.SameAs(matrix));
        }

        [Test]
        public void Runtime_RefParameters_ResolvesInConstructorInjectAndWithRequiredMembers()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(123);
                b.Bind<string>().FromInstance("a");
                b.Bind<string>().FromInstance("b");
                b.Bind<RefParameterService>().Default().FromConstructor();
                b.Bind<RefWithRequiredMemberService>().Default().FromConstructor();
            }).Build();

            var service = container.Resolve<RefParameterService>();
            Assert.That(service.CtorInt, Is.EqualTo(123));
            Assert.That(service.CtorItems, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(service.InjectedInt, Is.EqualTo(123));
            Assert.That(service.InjectedItems, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(service.HasContainer, Is.True);

            var withReq = container.Resolve<RefWithRequiredMemberService>();
            Assert.That(withReq.CtorInt, Is.EqualTo(123));
            Assert.That(withReq.RequiredProp, Is.EqualTo("a"));
        }

        [Test]
        public void Runtime_GenericInjectAndInitialize_AreIgnored()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<GenericMethodsIgnoredService>().Default().FromConstructor();
            }).Build();

            var service = container.Resolve<GenericMethodsIgnoredService>();
            Assert.That(service.GenericInjectCalled, Is.False);
            Assert.That(service.GenericInitCalled, Is.False);
            Assert.That(service.NonGenericInitCalled, Is.True);
        }

        [Test]
        public void Runtime_ManualDiInjectable_EdgeCasesWork()
        {
            var matrix = new int[,] { { 5, 6 } };

            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<int, KeyA>().FromInstance(99);
                b.Bind<int[,]>().FromInstance(matrix);
                b.Bind<long>().FromInstance(77L);
            }).Build();

            var target = new InjectableEdgeCaseTarget();
            ManualDiInjector.Inject(target, container);

            Assert.That(target.KeyedInt, Is.EqualTo(99));
            Assert.That(target.MissingKeyedInt, Is.Null);
            Assert.That(target.Matrix, Is.SameAs(matrix));
            Assert.That(target.RefLong, Is.EqualTo(77L));

            var ignoredTarget = new InjectableGenericMethodIgnoredTarget();
            ManualDiInjector.Inject(ignoredTarget, container);
            Assert.That(ignoredTarget.GenericInjectCalled, Is.False);
        }

        // --- Generator compilation tests ---

        [Test]
        public void Generator_AllIssue162Patterns_CompileWithZeroDiagnostics()
        {
            const string code = """
                using System.Collections.Generic;
                using System.Threading;
                using ManualDi.Sync;

                namespace TestNamespace
                {
                    public struct MyKey { }
                    public interface IFoo { }

                    [ManualDi]
                    public class KeyedNullableValue
                    {
                        [Keyed(typeof(MyKey))]
                        public required int? ReqKeyed { get; init; }
                        public KeyedNullableValue([Keyed(typeof(MyKey))] int? a, [Keyed(typeof(MyKey))] string? b) { }
                        public void Inject([Keyed(typeof(MyKey))] int? a) { }
                    }

                    [ManualDi]
                    public class UnconstrainedGeneric<T>
                    {
                        public required T? ReqT { get; init; }
                        public UnconstrainedGeneric(T? a, [Keyed(typeof(MyKey))] T? b, T?[] arr, List<T?> list) { }
                        public void Inject(T? a, [Keyed(typeof(MyKey))] T? b) { }
                    }

                    [ManualDi]
                    public class ConstrainedVariants<TNotNull, TInterface, TNew, TStruct, TClass>
                        where TNotNull : notnull
                        where TInterface : IFoo
                        where TNew : new()
                        where TStruct : struct
                        where TClass : class
                    {
                        public ConstrainedVariants(
                            TNotNull? a,
                            TInterface? b,
                            TNew? c,
                            TStruct? d,
                            TClass? e,
                            [Keyed(typeof(MyKey))] TNotNull? ka,
                            [Keyed(typeof(MyKey))] TStruct? kd,
                            [Keyed(typeof(MyKey))] TClass? ke) { }
                    }

                    [ManualDi]
                    public class MultiDimArrays
                    {
                        public MultiDimArrays(int[,] a, string[,,] b, int[,]? c, int[][] jagged) { }
                        public void Inject(int[,] a, int[,]? b) { }
                    }

                    [ManualDi]
                    public class RefParameters
                    {
                        public RefParameters(ref int a, ref string? b, ref IEnumerable<int> c, out int d, in int e, ref CancellationToken ct, ref IDiContainer container)
                        {
                            d = 0;
                        }

                        public void Inject(ref int a, ref IReadOnlyList<string> b, out int c)
                        {
                            c = 0;
                        }
                    }

                    [ManualDi]
                    public class GenericMethods
                    {
                        public void Inject<T>(T x) { }
                        public void Initialize<T>() { }
                    }

                    [ManualDiInjectable]
                    public class InjectableAll<T>
                    {
                        public void Inject(
                            [Keyed(typeof(MyKey))] int? a,
                            T? b,
                            [Keyed(typeof(MyKey))] T? c,
                            int[,] d,
                            ref int e,
                            ref IEnumerable<string> f,
                            out int g)
                        {
                            g = 0;
                        }
                    }

                    [ManualDiInjectable]
                    public class InjectableGenericMethod
                    {
                        public void Inject<T>(T x) { }
                    }
                }
                """;

            var (_, diDiagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.Preview);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics:\n" + string.Join("\n", diDiagnostics));

            var (_, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.Preview);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics:\n" + string.Join("\n", injDiagnostics));
        }

        [Test]
        public void Generator_CSharp9_Inheritance_NestedGeneric_And_NullableDisable_CompileWithZeroDiagnostics()
        {
            const string code = """
                using ManualDi.Sync;

                namespace TestNamespace
                {
                    public struct MyKey { }

                    [ManualDi]
                    public class OuterGeneric<T>
                    {
                        [ManualDi]
                        public class Inner
                        {
                            public Inner(ref T? a, [Keyed(typeof(MyKey))] T? b) { }
                            public void Inject(ref T? a) { }
                        }
                    }

                    [ManualDi]
                    public class RefBase
                    {
                        public RefBase(ref int a) { }
                        public void Inject(ref string? b) { }
                    }

                    [ManualDi]
                    public class RefDerived : RefBase
                    {
                        public RefDerived(ref int a, ref int[,] matrix) : base(ref a) { }
                        public void Inject(ref long value) { }
                    }

                    #nullable disable
                    [ManualDi]
                    public class NullableDisabledEdgeCases
                    {
                        public NullableDisabledEdgeCases([Keyed(typeof(MyKey))] int? a, ref string b, ref int? c, int[,] d) { }
                        public void Inject(ref string b, int[,] d) { }
                    }

                    [ManualDiInjectable]
                    public class InjectableCSharp9<T>
                    {
                        public void Inject([Keyed(typeof(MyKey))] int? a, ref int b, int[,] c) { }
                    }
                    #nullable restore
                }
                """;

            var (_, diDiagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.CSharp9);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi C# 9 diagnostics:\n" + string.Join("\n", diDiagnostics));

            var (_, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.CSharp9);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable C# 9 diagnostics:\n" + string.Join("\n", injDiagnostics));
        }
    }
}
