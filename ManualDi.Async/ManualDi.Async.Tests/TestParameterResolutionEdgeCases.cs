using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace ManualDi.Async.Tests
{
    [TestFixture]
    public class TestParameterResolutionEdgeCases
    {
        public struct KeyA { }
        public struct KeyB { }
        public interface IMarker { }
        public class MarkerClass : IMarker { }
        public record IntBox(int Value);
        public record LongBox(long Value);

        // --- Runtime test types ---

        [ManualDi]
        public class KeyedNullableService
        {
            public IntBox? Primary { get; }
            public IntBox? Missing { get; }
            public IntBox? InjectedPrimary { get; private set; }
            public IntBox? InjectedMissing { get; private set; }

            public KeyedNullableService(
                [Keyed(typeof(KeyA))] IntBox? primary,
                [Keyed(typeof(KeyB))] IntBox? missing)
            {
                Primary = primary;
                Missing = missing;
            }

            public void Inject(
                [Keyed(typeof(KeyA))] IntBox? primary,
                [Keyed(typeof(KeyB))] IntBox? missing)
            {
                InjectedPrimary = primary;
                InjectedMissing = missing;
            }
        }

        [ManualDi]
        public class GenericNullableService<T> where T : class
        {
            public T? Value { get; }
            public T? KeyedValue { get; }
            public T? InjectedValue { get; private set; }

            public GenericNullableService(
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
            public IntBox CtorIntBox { get; }
            public IEnumerable<string> CtorItems { get; }
            public IntBox? InjectedIntBox { get; private set; }
            public IReadOnlyList<string> InjectedItems { get; private set; } = Array.Empty<string>();
            public bool HasContainer { get; private set; }

            public RefParameterService(ref IntBox value, ref IEnumerable<string> items)
            {
                CtorIntBox = value;
                value = new IntBox(-1);
                CtorItems = items;
            }

            public void Inject(ref IntBox value, ref IReadOnlyList<string> items, ref IDiContainer container)
            {
                InjectedIntBox = value;
                InjectedItems = items;
                HasContainer = container is not null;
            }
        }

        [ManualDi]
        public class RefWithRequiredMemberService
        {
            public IntBox CtorIntBox { get; }
            public required string RequiredProp { get; init; }

            public RefWithRequiredMemberService(ref IntBox value)
            {
                CtorIntBox = value;
            }
        }

#pragma warning disable MDI004
        [ManualDi]
        public class GenericAndRefInitIgnoredService
        {
            public bool GenericInjectCalled { get; private set; }
            public bool GenericInitCalled { get; private set; }
            public bool GenericInitAsyncCalled { get; private set; }
            public bool RefInitAsyncCalled { get; private set; }
            public bool ValidInitAsyncCalled { get; private set; }

            public void Inject<T>(T value)
            {
                GenericInjectCalled = true;
            }

            public void Initialize<T>()
            {
                GenericInitCalled = true;
            }

            public Task InitializeAsync<T>(CancellationToken ct)
            {
                GenericInitAsyncCalled = true;
                return Task.CompletedTask;
            }

            public Task InitializeAsync(ref CancellationToken ct)
            {
                RefInitAsyncCalled = true;
                return Task.CompletedTask;
            }

            public Task InitializeAsync(CancellationToken ct)
            {
                ValidInitAsyncCalled = true;
                return Task.CompletedTask;
            }
        }

        [ManualDi]
        public class OutInitAsyncIgnoredService
        {
            public bool OutInitAsyncCalled { get; private set; }

            public Task InitializeAsync(out CancellationToken ct)
            {
                OutInitAsyncCalled = true;
                ct = default;
                return Task.CompletedTask;
            }
        }

        [ManualDi]
        public class TaskInjectIgnoredService
        {
            public bool InjectCalled { get; private set; }

            public async Task Inject(string value, CancellationToken ct)
            {
                InjectCalled = true;
                await Task.Yield();
            }
        }

        [ManualDi]
        public class ValueTaskInjectIgnoredService
        {
            public bool InjectCalled { get; private set; }

            public async ValueTask Inject(string value, CancellationToken ct)
            {
                InjectCalled = true;
                await Task.Yield();
            }
        }

        [ManualDi]
        public class IntReturningInjectIgnoredService
        {
            public bool InjectCalled { get; private set; }

            public int Inject(string value)
            {
                InjectCalled = true;
                return value.Length;
            }
        }

        [ManualDi]
        public class NonVoidAndVoidOverloadInjectService
        {
            public bool TaskInjectCalled { get; private set; }
            public IntBox? VoidInjectedValue { get; private set; }

            public Task Inject(string value)
            {
                TaskInjectCalled = true;
                return Task.CompletedTask;
            }

            public void Inject(IntBox value)
            {
                VoidInjectedValue = value;
            }
        }

        [ManualDi]
        public class PublicNonVoidAndInternalVoidInjectService
        {
            public bool TaskInjectCalled { get; private set; }
            public IntBox? InternalVoidInjectedValue { get; private set; }

            public Task Inject(string value)
            {
                TaskInjectCalled = true;
                return Task.CompletedTask;
            }

            internal void Inject(IntBox value)
            {
                InternalVoidInjectedValue = value;
            }
        }

        [ManualDiInjectable]
        public class InjectableNonVoidTaskTarget
        {
            public bool InjectCalled { get; private set; }

            public async Task Inject(string value)
            {
                InjectCalled = true;
                await Task.Yield();
            }
        }

        [ManualDiInjectable]
        public class InjectableNonVoidValueTaskTarget
        {
            public bool InjectCalled { get; private set; }

            public async ValueTask Inject(string value)
            {
                InjectCalled = true;
                await Task.Yield();
            }
        }

        [ManualDiInjectable]
        public class InjectableNonVoidIntTarget
        {
            public bool InjectCalled { get; private set; }

            public int Inject(string value)
            {
                InjectCalled = true;
                return value.Length;
            }
        }

        [ManualDiInjectable]
        public class InjectableNonVoidAndVoidOverloadTarget
        {
            public bool TaskInjectCalled { get; private set; }
            public IntBox? VoidInjectedValue { get; private set; }

            public Task Inject(string value)
            {
                TaskInjectCalled = true;
                return Task.CompletedTask;
            }

            public void Inject(IntBox value)
            {
                VoidInjectedValue = value;
            }
        }

        [ManualDiInjectable]
        public class InjectablePublicNonVoidAndInternalVoidTarget
        {
            public bool TaskInjectCalled { get; private set; }
            public IntBox? InternalVoidInjectedValue { get; private set; }

            public Task Inject(string value)
            {
                TaskInjectCalled = true;
                return Task.CompletedTask;
            }

            internal void Inject(IntBox value)
            {
                InternalVoidInjectedValue = value;
            }
        }
#pragma warning restore MDI004

        [ManualDiInjectable]
        public class InjectableEdgeCaseTarget
        {
            public IntBox? KeyedIntBox { get; private set; }
            public IntBox? MissingKeyedIntBox { get; private set; }
            public int[,]? Matrix { get; private set; }
            public LongBox? RefLongBox { get; private set; }

            public void Inject(
                [Keyed(typeof(KeyA))] IntBox? keyedIntBox,
                [Keyed(typeof(KeyB))] IntBox? missingKeyedIntBox,
                int[,] matrix,
                ref LongBox refLongBox)
            {
                KeyedIntBox = keyedIntBox;
                MissingKeyedIntBox = missingKeyedIntBox;
                Matrix = matrix;
                RefLongBox = refLongBox;
                refLongBox = new LongBox(-1);
            }
        }

        // --- Runtime tests ---

        [Test]
        public async Task Runtime_KeyedNullableReferenceType_ResolvesBoundAndMissing()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IntBox, KeyA>().FromInstance(new IntBox(42));
                b.Bind<KeyedNullableService>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var service = container.Resolve<KeyedNullableService>();
            Assert.That(service.Primary, Is.EqualTo(new IntBox(42)));
            Assert.That(service.Missing, Is.Null);
            Assert.That(service.InjectedPrimary, Is.EqualTo(new IntBox(42)));
            Assert.That(service.InjectedMissing, Is.Null);
        }

        [Test]
        public async Task Runtime_GenericNullable_ResolvesBoundAndMissing()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("bound");
                b.BindKeyed<IntBox, KeyA>().FromInstance(new IntBox(7));
                b.Bind<GenericNullableService<string>>().Default().FromConstructor();
                b.Bind<GenericNullableService<IntBox>>().Default().FromConstructor();
                b.Bind<GenericNullableService<LongBox>>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var strSvc = container.Resolve<GenericNullableService<string>>();
            Assert.That(strSvc.Value, Is.EqualTo("bound"));
            Assert.That(strSvc.KeyedValue, Is.Null);
            Assert.That(strSvc.InjectedValue, Is.EqualTo("bound"));

            var intSvc = container.Resolve<GenericNullableService<IntBox>>();
            Assert.That(intSvc.Value, Is.EqualTo(new IntBox(7)));
            Assert.That(intSvc.KeyedValue, Is.EqualTo(new IntBox(7)));
            Assert.That(intSvc.InjectedValue, Is.EqualTo(new IntBox(7)));

            var longSvc = container.Resolve<GenericNullableService<LongBox>>();
            Assert.That(longSvc.Value, Is.Null);
            Assert.That(longSvc.KeyedValue, Is.Null);
            Assert.That(longSvc.InjectedValue, Is.Null);
        }

        [Test]
        public async Task Runtime_MultiDimensionalArray_ResolvesAsSingleService()
        {
            var matrix = new int[,] { { 1, 2 }, { 3, 4 } };

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<int[,]>().FromInstance(matrix);
                b.Bind<MultiDimArrayService>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var service = container.Resolve<MultiDimArrayService>();
            Assert.That(service.Matrix, Is.SameAs(matrix));
            Assert.That(service.OptionalMatrix, Is.Null);
            Assert.That(service.InjectedMatrix, Is.SameAs(matrix));
        }

        [Test]
        public async Task Runtime_RefParameters_ResolvesInConstructorInjectAndWithRequiredMembers()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<IntBox>().FromInstance(new IntBox(123));
                b.Bind<string>().FromInstance("a");
                b.Bind<string>().FromInstance("b");
                b.Bind<RefParameterService>().Default().FromConstructor();
                b.Bind<RefWithRequiredMemberService>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var service = container.Resolve<RefParameterService>();
            Assert.That(service.CtorIntBox, Is.EqualTo(new IntBox(123)));
            Assert.That(service.CtorItems, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(service.InjectedIntBox, Is.EqualTo(new IntBox(123)));
            Assert.That(service.InjectedItems, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(service.HasContainer, Is.True);

            var withReq = container.Resolve<RefWithRequiredMemberService>();
            Assert.That(withReq.CtorIntBox, Is.EqualTo(new IntBox(123)));
            Assert.That(withReq.RequiredProp, Is.EqualTo("a"));
        }

        [Test]
        public async Task Runtime_GenericAndRefInitializeAsync_AreIgnored()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<GenericAndRefInitIgnoredService>().Default().FromConstructor();
                b.Bind<OutInitAsyncIgnoredService>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var service = container.Resolve<GenericAndRefInitIgnoredService>();
            Assert.That(service.GenericInjectCalled, Is.False);
            Assert.That(service.GenericInitCalled, Is.False);
            Assert.That(service.GenericInitAsyncCalled, Is.False);
            Assert.That(service.RefInitAsyncCalled, Is.False);
            Assert.That(service.ValidInitAsyncCalled, Is.True);

            var outSvc = container.Resolve<OutInitAsyncIgnoredService>();
            Assert.That(outSvc.OutInitAsyncCalled, Is.False);
        }

        [Test]
        public async Task Runtime_NonVoidInject_IsIgnoredForManualDiAndInjectable()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
                b.Bind<IntBox>().FromInstance(new IntBox(55));
                b.Bind<TaskInjectIgnoredService>().Default().FromConstructor();
                b.Bind<ValueTaskInjectIgnoredService>().Default().FromConstructor();
                b.Bind<IntReturningInjectIgnoredService>().Default().FromConstructor();
                b.Bind<NonVoidAndVoidOverloadInjectService>().Default().FromConstructor();
                b.Bind<PublicNonVoidAndInternalVoidInjectService>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            Assert.That(container.Resolve<TaskInjectIgnoredService>().InjectCalled, Is.False);
            Assert.That(container.Resolve<ValueTaskInjectIgnoredService>().InjectCalled, Is.False);
            Assert.That(container.Resolve<IntReturningInjectIgnoredService>().InjectCalled, Is.False);

            var overloadSvc = container.Resolve<NonVoidAndVoidOverloadInjectService>();
            Assert.That(overloadSvc.TaskInjectCalled, Is.False);
            Assert.That(overloadSvc.VoidInjectedValue, Is.EqualTo(new IntBox(55)));

            var internalOverloadSvc = container.Resolve<PublicNonVoidAndInternalVoidInjectService>();
            Assert.That(internalOverloadSvc.TaskInjectCalled, Is.False);
            Assert.That(internalOverloadSvc.InternalVoidInjectedValue, Is.EqualTo(new IntBox(55)));

            var injectableTask = new InjectableNonVoidTaskTarget();
            ManualDiInjector.Inject(injectableTask, container);
            Assert.That(injectableTask.InjectCalled, Is.False);

            var injectableValueTask = new InjectableNonVoidValueTaskTarget();
            ManualDiInjector.Inject(injectableValueTask, container);
            Assert.That(injectableValueTask.InjectCalled, Is.False);

            var injectableInt = new InjectableNonVoidIntTarget();
            ManualDiInjector.Inject(injectableInt, container);
            Assert.That(injectableInt.InjectCalled, Is.False);

            var injectableOverload = new InjectableNonVoidAndVoidOverloadTarget();
            ManualDiInjector.Inject(injectableOverload, container);
            Assert.That(injectableOverload.TaskInjectCalled, Is.False);
            Assert.That(injectableOverload.VoidInjectedValue, Is.EqualTo(new IntBox(55)));

            var injectableInternalOverload = new InjectablePublicNonVoidAndInternalVoidTarget();
            ManualDiInjector.Inject(injectableInternalOverload, container);
            Assert.That(injectableInternalOverload.TaskInjectCalled, Is.False);
            Assert.That(injectableInternalOverload.InternalVoidInjectedValue, Is.EqualTo(new IntBox(55)));
        }

        [Test]
        public async Task Runtime_ManualDiInjectable_EdgeCasesWork()
        {
            var matrix = new int[,] { { 5, 6 } };

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IntBox, KeyA>().FromInstance(new IntBox(99));
                b.Bind<int[,]>().FromInstance(matrix);
                b.Bind<LongBox>().FromInstance(new LongBox(77L));
            }).Build(CancellationToken.None);

            var target = new InjectableEdgeCaseTarget();
            ManualDiInjector.Inject(target, container);

            Assert.That(target.KeyedIntBox, Is.EqualTo(new IntBox(99)));
            Assert.That(target.MissingKeyedIntBox, Is.Null);
            Assert.That(target.Matrix, Is.SameAs(matrix));
            Assert.That(target.RefLongBox, Is.EqualTo(new LongBox(77L)));
        }

        // --- Generator compilation tests ---

        [Test]
        public void Generator_AllIssue162Patterns_CompileWithZeroDiagnostics()
        {
            const string code = """
                using System.Collections.Generic;
                using System.Threading;
                using System.Threading.Tasks;
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public struct MyKey { }
                    public interface IFoo { }

                    [ManualDi]
                    public class KeyedNullableReference
                    {
                        [Keyed(typeof(MyKey))]
                        public required string? ReqKeyed { get; init; }
                        public KeyedNullableReference([Keyed(typeof(MyKey))] string? a, [Keyed(typeof(MyKey))] object? b) { }
                        public void Inject([Keyed(typeof(MyKey))] string? a) { }
                    }

                    [ManualDi]
                    public class ConstrainedGeneric<T> where T : class
                    {
                        public required T? ReqT { get; init; }
                        public ConstrainedGeneric(T? a, [Keyed(typeof(MyKey))] T? b, T?[] arr, List<T?> list) { }
                        public void Inject(T? a, [Keyed(typeof(MyKey))] T? b) { }
                    }

                    [ManualDi]
                    public class ConstrainedVariants<TInterface, TNew, TClass>
                        where TInterface : class, IFoo
                        where TNew : class, new()
                        where TClass : class
                    {
                        public ConstrainedVariants(
                            TInterface? b,
                            TNew? c,
                            TClass? e,
                            [Keyed(typeof(MyKey))] TInterface? kb,
                            [Keyed(typeof(MyKey))] TNew? kc,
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
                        public RefParameters(ref object a, ref string? b, ref IEnumerable<string> c, out int d, in object e, ref CancellationToken ct, ref IDiContainer container)
                        {
                            d = 0;
                        }

                        public void Inject([CyclicDependency] ref object a, ref IReadOnlyList<string> b, out int c)
                        {
                            c = 0;
                        }
                    }

                    [ManualDi]
                    public class GenericAndRefInitMethods
                    {
                        public void Inject<T>(T x) { }
                        public void Initialize<T>() { }
                        public Task InitializeAsync<T>(CancellationToken ct) => Task.CompletedTask;
                        public Task InitializeAsync(ref CancellationToken ct) => Task.CompletedTask;
                    }

                    [ManualDi]
                    public class OutInitMethod
                    {
                        public Task InitializeAsync(out CancellationToken ct) { ct = default; return Task.CompletedTask; }
                    }

                    [ManualDi]
                    public class AsyncInjectClass
                    {
                        public async Task Inject(string a, CancellationToken ct)
                        {
                            await Task.CompletedTask;
                        }
                    }

                    [ManualDi]
                    public class TaskRefInjectClass
                    {
                        public Task Inject(ref string b) => Task.CompletedTask;
                    }

                    [ManualDiInjectable]
                    public class InjectableAll<T> where T : class
                    {
                        public void Inject(
                            [Keyed(typeof(MyKey))] string? a,
                            T? b,
                            [Keyed(typeof(MyKey))] T? c,
                            int[,] d,
                            ref object e,
                            ref IEnumerable<string> f,
                            out int g)
                        {
                            g = 0;
                        }
                    }

                    [ManualDi]
                    public class IntInjectClass
                    {
                        public int Inject(string a) => a.Length;
                    }

                    [ManualDiInjectable]
                    public class InjectableNonVoidMethod
                    {
                        public Task Inject(string a) => Task.CompletedTask;
                        public ValueTask Inject(object b) => default;
                        public int Inject(string a, object b) => 0;
                    }

                    [ManualDiInjectable]
                    public class InjectableGenericMethod
                    {
                        public void Inject<T>(T x) { }
                    }
                }
                """;

            var (diGenerated, diDiagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.Preview);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics:\n" + string.Join("\n", diDiagnostics));

            var asyncInjectCode = diGenerated.Single(x => x.Contains("AsyncInjectClass_Extensions"));
            Assert.That(asyncInjectCode, Does.Not.Contain(".Inject("));
            Assert.That(asyncInjectCode, Does.Not.Contain(".InjectAsync("));

            var taskRefInjectCode = diGenerated.Single(x => x.Contains("TaskRefInjectClass_Extensions"));
            Assert.That(taskRefInjectCode, Does.Not.Contain(".Inject("));

            var intInjectCode = diGenerated.Single(x => x.Contains("IntInjectClass_Extensions"));
            Assert.That(intInjectCode, Does.Not.Contain(".Inject("));

            var (injGenerated, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.Preview);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics:\n" + string.Join("\n", injDiagnostics));

            var nonVoidInjCode = injGenerated.Single(x => x.Contains("public static class ") && x.Contains("InjectableNonVoidMethod_Injector"));
            Assert.That(nonVoidInjCode, Does.Not.Contain("target.Inject("));
        }

        [Test]
        public void Generator_CSharp9_Inheritance_NestedGeneric_And_NullableDisable_CompileWithZeroDiagnostics()
        {
            const string code = """
                using System.Threading;
                using System.Threading.Tasks;
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public struct MyKey { }

                    [ManualDi]
                    public class OuterGeneric<T> where T : class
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
                        public RefBase(ref object a) { }
                        public void Inject(ref string? b) { }
                    }

                    [ManualDi]
                    public class RefDerived : RefBase
                    {
                        public RefDerived(ref object a, ref int[,] matrix) : base(ref a) { }
                        public async ValueTask Inject(string value, CancellationToken ct) { await Task.CompletedTask; }
                    }

                    [ManualDi]
                    public class ValueTaskOfTInjectClass
                    {
                        public async ValueTask<string> Inject(string a) { await Task.CompletedTask; return a; }
                    }

                    #nullable disable
                    [ManualDi]
                    public class NullableDisabledEdgeCases
                    {
                        public NullableDisabledEdgeCases([Keyed(typeof(MyKey))] string a, ref string b, ref object c, int[,] d) { }
                        public void Inject(ref string b, int[,] d) { }
                    }

                    [ManualDiInjectable]
                    public class InjectableCSharp9<T> where T : class
                    {
                        public void Inject([Keyed(typeof(MyKey))] string a, ref object b, int[,] c) { }
                    }
                    #nullable restore
                }
                """;

            var (diGenerated, diDiagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.CSharp9);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi C# 9 diagnostics:\n" + string.Join("\n", diDiagnostics));

            var refDerivedCode = diGenerated.Single(x => x.Contains("RefDerived_Extensions"));
            Assert.That(refDerivedCode, Does.Not.Contain(".Inject("));

            var valueTaskCode = diGenerated.Single(x => x.Contains("ValueTaskOfTInjectClass_Extensions"));
            Assert.That(valueTaskCode, Does.Not.Contain(".Inject("));
            Assert.That(valueTaskCode, Does.Not.Contain(".InjectAsync("));

            var (_, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.CSharp9);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable C# 9 diagnostics:\n" + string.Join("\n", injDiagnostics));
        }

        [Test]
        public void Generator_ValueTypeOrUnconstrainedGenericParameter_FailsWithCS0452()
        {
            const string code = """
                using System.Collections.Generic;
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public struct MyKey { }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class ValueTypeDep
                    {
                        public required int RequiredValue { get; init; }
                        public ValueTypeDep(int a, int? b, [Keyed(typeof(MyKey))] int? c, List<int> d) { }
                        public void Inject(int a, int? b, [Keyed(typeof(MyKey))] int? c, List<int> d) { }
                    }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class UnconstrainedGenericDep<T>
                    {
                        public UnconstrainedGenericDep(T a, T? b) { }
                        public void Inject(T a, T? b) { }
                    }
                }
                """;

            var (_, diDiagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.Preview);
            Assert.That(diDiagnostics, Is.Not.Empty);
            Assert.That(diDiagnostics.All(d => d.Id == "CS0452"), Is.True, string.Join("\n", diDiagnostics));

            var (_, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.Preview);
            Assert.That(injDiagnostics, Is.Not.Empty);
            Assert.That(injDiagnostics.All(d => d.Id == "CS0452"), Is.True, string.Join("\n", injDiagnostics));
        }
    }
}
