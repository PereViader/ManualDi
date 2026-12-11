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
        public class AsyncInjectService
        {
            public bool InjectCompleted { get; private set; }
            public bool SawInjectCompletedDuringInitialize { get; private set; }
            public string? Value { get; private set; }

            public async Task Inject(string value, CancellationToken ct)
            {
                await Task.Delay(25, ct);
                Value = value;
                InjectCompleted = true;
            }

            public void Initialize()
            {
                SawInjectCompletedDuringInitialize = InjectCompleted;
            }
        }

        [ManualDi]
        public class TaskReturningRefInjectService
        {
            public int RefValue { get; private set; }
            public bool Completed { get; private set; }

            public Task Inject(ref int refVal)
            {
                RefValue = refVal;
                return CompleteAsync();
            }

            private async Task CompleteAsync()
            {
                await Task.Delay(10);
                Completed = true;
            }
        }

        [ManualDi]
        public class AsyncInjectThrowingService
        {
            public async Task Inject(string value)
            {
                await Task.Yield();
                throw new InvalidOperationException("Async inject boom: " + value);
            }
        }

        [ManualDi]
        public class AsyncInjectBase
        {
            public List<string> Events { get; } = new();

            public async Task Inject(string value)
            {
                await Task.Delay(15);
                Events.Add("Base:" + value);
            }
        }

        [ManualDi]
        public class AsyncInjectDerived : AsyncInjectBase
        {
            public async Task Inject(int value)
            {
                await Task.Delay(5);
                Events.Add("Derived:" + value);
            }
        }

        [ManualDi]
        public class AsyncTaskOfTInjectService
        {
            public int Result { get; private set; }

            public async Task<int> Inject(int value)
            {
                await Task.Delay(10);
                Result = value * 2;
                return Result;
            }
        }

        [ManualDi]
        public class AsyncValueTaskInjectService
        {
            public bool InjectCompleted { get; private set; }
            public bool SawInjectCompletedDuringInitialize { get; private set; }
            public string? Value { get; private set; }

            public async ValueTask Inject(string value, CancellationToken ct)
            {
                await Task.Delay(25, ct);
                Value = value;
                InjectCompleted = true;
            }

            public void Initialize()
            {
                SawInjectCompletedDuringInitialize = InjectCompleted;
            }
        }

        [ManualDi]
        public class AsyncValueTaskOfTInjectService
        {
            public int Result { get; private set; }

            public async ValueTask<int> Inject(int value)
            {
                await Task.Delay(10);
                Result = value * 3;
                return Result;
            }
        }

        [ManualDi]
        public class AsyncValueTaskInjectThrowingService
        {
            public async ValueTask Inject(string value)
            {
                await Task.Yield();
                throw new InvalidOperationException("Async ValueTask inject boom: " + value);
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

        // --- Runtime tests ---

        [Test]
        public async Task Runtime_KeyedNullableValueType_ResolvesBoundAndMissing()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<int, KeyA>().FromInstance(42);
                b.Bind<KeyedNullableValueService>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var service = container.Resolve<KeyedNullableValueService>();
            Assert.That(service.Primary, Is.EqualTo(42));
            Assert.That(service.Missing, Is.Null);
            Assert.That(service.InjectedPrimary, Is.EqualTo(42));
            Assert.That(service.InjectedMissing, Is.Null);
        }

        [Test]
        public async Task Runtime_UnconstrainedGenericNullable_ResolvesBoundAndMissing()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("bound");
                b.BindKeyed<int, KeyA>().FromInstance(7);
                b.Bind<UnconstrainedGenericNullableService<string>>().Default().FromConstructor();
                b.Bind<UnconstrainedGenericNullableService<int>>().Default().FromConstructor();
                b.Bind<UnconstrainedGenericNullableService<double>>().Default().FromConstructor();
            }).Build(CancellationToken.None);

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
                b.Bind<int>().FromInstance(123);
                b.Bind<string>().FromInstance("a");
                b.Bind<string>().FromInstance("b");
                b.Bind<RefParameterService>().Default().FromConstructor();
                b.Bind<RefWithRequiredMemberService>().Default().FromConstructor();
            }).Build(CancellationToken.None);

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
        public async Task Runtime_AsyncTaskInject_IsAwaitedBeforeInitializeAndCompletesBeforeBuildReturns()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
                b.Bind<int>().FromInstance(55);
                b.Bind<AsyncInjectService>().Default().FromConstructor();
                b.Bind<TaskReturningRefInjectService>().Default().FromConstructor();
                b.Bind<AsyncInjectDerived>().Default().FromConstructor();
                b.Bind<AsyncTaskOfTInjectService>().Default().FromConstructor();
                b.Bind<AsyncValueTaskInjectService>().Default().FromConstructor();
                b.Bind<AsyncValueTaskOfTInjectService>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var service = container.Resolve<AsyncInjectService>();
            Assert.That(service.InjectCompleted, Is.True);
            Assert.That(service.SawInjectCompletedDuringInitialize, Is.True);
            Assert.That(service.Value, Is.EqualTo("hello"));

            var refTaskSvc = container.Resolve<TaskReturningRefInjectService>();
            Assert.That(refTaskSvc.RefValue, Is.EqualTo(55));
            Assert.That(refTaskSvc.Completed, Is.True);

            var derived = container.Resolve<AsyncInjectDerived>();
            Assert.That(derived.Events, Is.EqualTo(new[] { "Base:hello", "Derived:55" }));

            var taskOfT = container.Resolve<AsyncTaskOfTInjectService>();
            Assert.That(taskOfT.Result, Is.EqualTo(110));

            var valueTaskSvc = container.Resolve<AsyncValueTaskInjectService>();
            Assert.That(valueTaskSvc.InjectCompleted, Is.True);
            Assert.That(valueTaskSvc.SawInjectCompletedDuringInitialize, Is.True);
            Assert.That(valueTaskSvc.Value, Is.EqualTo("hello"));

            var valueTaskOfT = container.Resolve<AsyncValueTaskOfTInjectService>();
            Assert.That(valueTaskOfT.Result, Is.EqualTo(165));
        }

        [Test]
        public void Runtime_AsyncTaskInject_ExceptionPropagatesFromBuild()
        {
            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<string>().FromInstance("fail");
                    b.Bind<AsyncInjectThrowingService>().Default().FromConstructor();
                }).Build(CancellationToken.None);
            });

            Assert.That(ex!.Message, Is.EqualTo("Async inject boom: fail"));
        }

        [Test]
        public void Runtime_AsyncValueTaskInject_ExceptionPropagatesFromBuild()
        {
            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<string>().FromInstance("fail");
                    b.Bind<AsyncValueTaskInjectThrowingService>().Default().FromConstructor();
                }).Build(CancellationToken.None);
            });

            Assert.That(ex!.Message, Is.EqualTo("Async ValueTask inject boom: fail"));
        }

        [Test]
        public async Task Runtime_ManualDiInjectable_EdgeCasesWork()
        {
            var matrix = new int[,] { { 5, 6 } };

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<int, KeyA>().FromInstance(99);
                b.Bind<int[,]>().FromInstance(matrix);
                b.Bind<long>().FromInstance(77L);
            }).Build(CancellationToken.None);

            var target = new InjectableEdgeCaseTarget();
            ManualDiInjector.Inject(target, container);

            Assert.That(target.KeyedInt, Is.EqualTo(99));
            Assert.That(target.MissingKeyedInt, Is.Null);
            Assert.That(target.Matrix, Is.SameAs(matrix));
            Assert.That(target.RefLong, Is.EqualTo(77L));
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

                        public void Inject([CyclicDependency] ref int a, ref IReadOnlyList<string> b, out int c)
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
                        public async Task Inject(int a, CancellationToken ct)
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

            var (diGenerated, diDiagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.Preview);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics:\n" + string.Join("\n", diDiagnostics));

            var asyncInjectCode = diGenerated.Single(x => x.Contains("AsyncInjectClass_Extensions"));
            Assert.That(asyncInjectCode, Does.Contain(".InjectAsync(static (o, c, ct) =>"));
            Assert.That(asyncInjectCode, Does.Contain("return to.Inject("));

            var (_, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.Preview);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics:\n" + string.Join("\n", injDiagnostics));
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
                        public async ValueTask Inject(string value, CancellationToken ct) { await Task.CompletedTask; }
                    }

                    [ManualDi]
                    public class ValueTaskOfTInjectClass
                    {
                        public async ValueTask<int> Inject(int a) { await Task.CompletedTask; return a; }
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

            var (diGenerated, diDiagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.CSharp9);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi C# 9 diagnostics:\n" + string.Join("\n", diDiagnostics));

            var valueTaskCode = diGenerated.Single(x => x.Contains("ValueTaskOfTInjectClass_Extensions"));
            Assert.That(valueTaskCode, Does.Contain(".InjectAsync(static (o, c, ct) =>"));
            Assert.That(valueTaskCode, Does.Contain(").AsTask();"));

            var (_, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.CSharp9);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable C# 9 diagnostics:\n" + string.Join("\n", injDiagnostics));
        }
    }
}
