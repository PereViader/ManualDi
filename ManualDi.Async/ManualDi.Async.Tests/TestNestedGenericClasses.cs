using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests
{
    [TestFixture]
    public class TestNestedGenericClasses
    {
        // --- Runtime test types ---

        public record IntBox(int Value);
        public record LongBox(long Value);

        public class Outer<T> where T : class
        {
            [ManualDi]
            public class Inner
            {
                public T CtorValue { get; }
                public T? InjectedValue { get; private set; }
                public bool Initialized { get; private set; }

                public Inner(T ctorValue)
                {
                    CtorValue = ctorValue;
                }

                public void Inject(T injectedValue)
                {
                    InjectedValue = injectedValue;
                }

                public void Initialize()
                {
                    Initialized = true;
                }
            }

            [ManualDi]
            public sealed class SealedInner
            {
                public T Value { get; }

                public SealedInner(T value)
                {
                    Value = value;
                }
            }

            [ManualDi]
            public class GenericInner<U> where U : class
            {
                public T First { get; }
                public U Second { get; private set; } = default!;

                public GenericInner(T first)
                {
                    First = first;
                }

                public void Inject(U second)
                {
                    Second = second;
                }
            }

            public class Middle
            {
                public class Deep<U> where U : class
                {
                    [ManualDi]
                    public class Leaf
                    {
                        public T OuterVal { get; }
                        public U DeepVal { get; }

                        public Leaf(T outerVal, U deepVal)
                        {
                            OuterVal = outerVal;
                            DeepVal = deepVal;
                        }
                    }
                }
            }

            [ManualDi]
            public class BaseInner
            {
                public List<string> Calls { get; } = new();

                public void Inject(T value)
                {
                    Calls.Add($"Base:{value}");
                }
            }

            [ManualDi]
            public class DerivedSibling : BaseInner
            {
                public void Inject(IntBox extra)
                {
                    Calls.Add($"Sibling:{extra.Value}");
                }
            }

            [ManualDi]
            public sealed class SealedDerivedSibling : BaseInner
            {
                public void Inject(IntBox extra)
                {
                    Calls.Add($"SealedSibling:{extra.Value}");
                }
            }

            [ManualDi]
            public class GenericBaseInner<U> where U : class
            {
                public List<string> Calls { get; } = new();

                public void Inject(T t, U u)
                {
                    Calls.Add($"GenericBase:{t},{u}");
                }
            }

            [ManualDiInjectable]
            public class InjectableBase
            {
                public List<string> Calls { get; } = new();

                public void Inject(T value)
                {
                    Calls.Add($"InjectableBase:{value}");
                }
            }

            [ManualDiInjectable]
            public class InjectableGenericBase<U> where U : class
            {
                public List<string> Calls { get; } = new();

                public void Inject(T t, U u)
                {
                    Calls.Add($"InjectableGenericBase:{t},{u}");
                }
            }
        }

        [ManualDi]
        public class DerivedFromNestedGeneric : Outer<string>.BaseInner
        {
            public void Inject(IntBox extra)
            {
                Calls.Add($"Derived:{extra.Value}");
            }
        }

        [ManualDi]
        public class DerivedFromNestedGenericWithInnerTypeParam : Outer<string>.GenericBaseInner<LongBox>
        {
            public void Inject(IntBox extra)
            {
                Calls.Add($"Derived2:{extra.Value}");
            }
        }

        public class UnmarkedMiddleFromNestedGeneric<U> : Outer<U>.BaseInner
            where U : class
        {
        }

        [ManualDi]
        public class DerivedThroughUnmarkedMiddleFromNestedGeneric : UnmarkedMiddleFromNestedGeneric<string>
        {
            public void Inject(IntBox extra)
            {
                Calls.Add($"DerivedThroughMiddle:{extra.Value}");
            }
        }

        [ManualDiInjectable]
        public class ConcreteInjectableDerived : Outer<string>.InjectableBase
        {
            public void Inject(IntBox extra)
            {
                Calls.Add($"ConcreteDerived:{extra.Value}");
            }
        }

        [ManualDiInjectable]
        public class ConcreteInjectableGenericDerived : Outer<string>.InjectableGenericBase<LongBox>
        {
            public void Inject(IntBox extra)
            {
                Calls.Add($"ConcreteGenericDerived:{extra.Value}");
            }
        }

        public interface IMarker { }
        public class MarkerImpl : IMarker, IDisposable
        {
            public void Dispose() { }
        }

        public class ConstrainedOuter<T> where T : class, IMarker, IDisposable, new()
        {
            [ManualDi]
            public class Inner
            {
                public T Dependency { get; }
                public Inner(T dependency) => Dependency = dependency;
            }

            [ManualDiInjectable]
            public class InjectableInner
            {
                public T? Dependency { get; private set; }
                public void Inject(T dependency) => Dependency = dependency;
            }
        }

        [ManualDiInjectable]
        public class ConcreteConstrainedInjectable : ConstrainedOuter<MarkerImpl>.InjectableInner
        {
        }

        // --- Runtime tests ---

        [Test]
        public async Task Runtime_NestedClassInGenericOuter_ResolvesAndInjects()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
                b.Bind<Outer<string>.Inner>().Default().FromConstructor();
                b.Bind<Outer<string>.SealedInner>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var inner = container.Resolve<Outer<string>.Inner>();
            Assert.That(inner.CtorValue, Is.EqualTo("hello"));
            Assert.That(inner.InjectedValue, Is.EqualTo("hello"));
            Assert.That(inner.Initialized, Is.True);

            var sealedInner = container.Resolve<Outer<string>.SealedInner>();
            Assert.That(sealedInner.Value, Is.EqualTo("hello"));
        }

        [Test]
        public async Task Runtime_NestedGenericAndMultiLevel_ResolvesAndInjects()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("outer");
                b.Bind<IntBox>().FromInstance(new IntBox(42));
                b.Bind<Outer<string>.GenericInner<IntBox>>().Default().FromConstructor();
                b.Bind<Outer<string>.Middle.Deep<IntBox>.Leaf>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var genericInner = container.Resolve<Outer<string>.GenericInner<IntBox>>();
            Assert.That(genericInner.First, Is.EqualTo("outer"));
            Assert.That(genericInner.Second, Is.EqualTo(new IntBox(42)));

            var leaf = container.Resolve<Outer<string>.Middle.Deep<IntBox>.Leaf>();
            Assert.That(leaf.OuterVal, Is.EqualTo("outer"));
            Assert.That(leaf.DeepVal, Is.EqualTo(new IntBox(42)));
        }

        [Test]
        public async Task Runtime_InheritanceFromNestedGenericBase_CallsBaseAndDerivedInject()
        {
            var longBox = new LongBox(35L);
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("str");
                b.Bind<IntBox>().FromInstance(new IntBox(7));
                b.Bind<LongBox>().FromInstance(longBox);
                b.Bind<Outer<string>.DerivedSibling>().Default().FromConstructor();
                b.Bind<Outer<string>.SealedDerivedSibling>().Default().FromConstructor();
                b.Bind<DerivedFromNestedGeneric>().Default().FromConstructor();
                b.Bind<DerivedFromNestedGenericWithInnerTypeParam>().Default().FromConstructor();
                b.Bind<DerivedThroughUnmarkedMiddleFromNestedGeneric>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var sibling = container.Resolve<Outer<string>.DerivedSibling>();
            Assert.That(sibling.Calls, Is.EqualTo(new[] { "Base:str", "Sibling:7" }));

            var sealedSibling = container.Resolve<Outer<string>.SealedDerivedSibling>();
            Assert.That(sealedSibling.Calls, Is.EqualTo(new[] { "Base:str", "SealedSibling:7" }));

            var derived = container.Resolve<DerivedFromNestedGeneric>();
            Assert.That(derived.Calls, Is.EqualTo(new[] { "Base:str", "Derived:7" }));

            var derived2 = container.Resolve<DerivedFromNestedGenericWithInnerTypeParam>();
            Assert.That(derived2.Calls, Is.EqualTo(new[] { $"GenericBase:str,{longBox}", "Derived2:7" }));

            var derived3 = container.Resolve<DerivedThroughUnmarkedMiddleFromNestedGeneric>();
            Assert.That(derived3.Calls, Is.EqualTo(new[] { "Base:str", "DerivedThroughMiddle:7" }));
        }

        [Test]
        public async Task Runtime_ConstrainedOuterGeneric_ResolvesAndInjects()
        {
            var marker = new MarkerImpl();
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<MarkerImpl>().FromInstance(marker).SkipDisposable();
                b.Bind<ConstrainedOuter<MarkerImpl>.Inner>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var inner = container.Resolve<ConstrainedOuter<MarkerImpl>.Inner>();
            Assert.That(inner.Dependency, Is.SameAs(marker));

            var injectable = new ConcreteConstrainedInjectable();
            ManualDiInjector.Inject(injectable, container);
            Assert.That(injectable.Dependency, Is.SameAs(marker));
        }

        [Test]
        public async Task Runtime_ManualDiInjectable_NestedGenericNotRegistered_ConcreteDerivedWorks()
        {
            var longBox = new LongBox(25L);
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("abc");
                b.Bind<IntBox>().FromInstance(new IntBox(99));
                b.Bind<LongBox>().FromInstance(longBox);
            }).Build(CancellationToken.None);

            Assert.That(ManualDiInjector.CanInject(typeof(Outer<string>.InjectableBase)), Is.False);
            Assert.That(ManualDiInjector.CanInject(typeof(Outer<string>.InjectableGenericBase<LongBox>)), Is.False);

            var derived = new ConcreteInjectableDerived();
            Assert.That(ManualDiInjector.CanInject(derived), Is.True);
            ManualDiInjector.Inject(derived, container);
            Assert.That(derived.Calls, Is.EqualTo(new[] { "InjectableBase:abc", "ConcreteDerived:99" }));

            var derived2 = new ConcreteInjectableGenericDerived();
            Assert.That(ManualDiInjector.CanInject(derived2), Is.True);
            ManualDiInjector.Inject(derived2, container);
            Assert.That(derived2.Calls, Is.EqualTo(new[] { $"InjectableGenericBase:abc,{longBox}", "ConcreteGenericDerived:99" }));
        }

        // --- Generator compilation tests ---

        [Test]
        public void Generator_ManualDi_NestedInGenericOuterTypes_NoDiagnostics()
        {
            const string code = """
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public class Outer<T> where T : class
                    {
                        [ManualDi]
                        public class Inner
                        {
                            public Inner(T value) { }
                            public void Inject(T value) { }
                        }

                        [ManualDi]
                        public sealed class SealedInner
                        {
                            public SealedInner(T value) { }
                        }
                    }

                    internal class InternalOuter<T> where T : unmanaged
                    {
                        [ManualDi]
                        public class Inner
                        {
                            public Inner(string value) { }
                        }
                    }

                    public struct OuterStruct<T> where T : notnull
                    {
                        [ManualDi]
                        public class Inner
                        {
                            public Inner(string value) { }
                        }
                    }

                    public record OuterRecord<T> where T : struct
                    {
                        [ManualDi]
                        public class Inner
                        {
                            public Inner(string value) { }
                        }
                    }
                }
                """;

            var (generatedCode, diagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diagnostics, Is.Empty);
            Assert.That(generatedCode.Count(), Is.EqualTo(5));
        }

        [Test]
        public void Generator_ManualDiInjectable_NestedInGenericOuter_IsOpenGenericAndNotRegistered()
        {
            const string code = """
                using System;
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public class Outer<T> where T : class, IDisposable
                    {
                        [ManualDiInjectable]
                        public class Inner
                        {
                            public void Inject(T value) { }
                        }
                    }
                }
                """;

            var (generatedCode, diagnostics) = GeneratorTestHelper.GenerateInjectable(code);
            Assert.That(diagnostics, Is.Empty);

            var codeList = generatedCode.ToList();
            Assert.That(codeList, Has.Count.EqualTo(1));
            Assert.That(codeList[0], Does.Contain("Inject<T>(global::TestNamespace.Outer<T>.Inner target, global::ManualDi.Async.IDiContainer container) where T : class, global::System.IDisposable"));
            Assert.That(codeList.Any(x => x.Contains("ManualDi_Injection_Registration")), Is.False);
        }

        [Test]
        public void Generator_NullableValueTypeArgumentOnNestedGenericBase_NoDiagnostics()
        {
            const string code = """
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public class Outer<T>
                    {
                        [ManualDi]
                        public class Base
                        {
                            public void Inject(string value) { }
                        }

                        [ManualDiInjectable]
                        public class InjectableBase
                        {
                            public void Inject(string value) { }
                        }
                    }

                    [ManualDi]
                    public class Derived : Outer<int?>.Base { }

                    [ManualDi]
                    public class GenericDerived<T> : Outer<T?>.Base where T : struct { }

                    public class UnmarkedMiddle<U> : Outer<U>.Base { }

                    [ManualDi]
                    public class DerivedThroughMiddle : UnmarkedMiddle<int?> { }

                    [ManualDiInjectable]
                    public class InjectableDerived : Outer<int?>.InjectableBase { }

                    [ManualDiInjectable]
                    public class InjectableGenericDerived<T> : Outer<T?>.InjectableBase where T : struct { }
                }
                """;

            var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));
            var throughMiddle = diCode.Single(x => x.Contains("DerivedThroughMiddle_Extensions"));
            Assert.That(throughMiddle, Does.Contain("ManualDi_TestNamespace_Outer_T_Base_Extensions.DefaultImpl<TDefaultImpl, int?>(binding);"));

            var (_, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics: " + string.Join("\n", injDiagnostics));
        }

        [Test]
        public void Generator_PrivateMiddleInsideInternalGenericOuter_SkippedWithoutDiagnostics()
        {
            const string code = """
                using ManualDi.Async;

                namespace TestNamespace
                {
                    internal class Outer<T>
                    {
                        private class Middle
                        {
                            [ManualDi]
                            public class Inner { }

                            [ManualDiInjectable]
                            public class InjectableInner { }
                        }
                    }
                }
                """;

            var (diCode, diDiagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));
            Assert.That(diCode, Is.Empty);

            var (injCode, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code);
            Assert.That(injDiagnostics, Is.Empty, "ManualDiInjectable diagnostics: " + string.Join("\n", injDiagnostics));
            Assert.That(injCode, Is.Empty);
        }

        [Test]
        public void Generator_NullableReferenceTypeConstraintOnOuter_NoDiagnostics()
        {
            const string code = """
                using System;
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public class OuterClassNullable<T> where T : class?
                    {
                        [ManualDi]
                        public class Inner { }
                    }

                    public class OuterInterfaceNullable<T> where T : IDisposable?
                    {
                        [ManualDi]
                        public class Inner { }
                    }

                    public static class Caller
                    {
                        public static void Call(DiContainerBindings b)
                        {
                            b.Bind<OuterClassNullable<string?>.Inner>().Default().FromConstructor();
                            b.Bind<OuterInterfaceNullable<IDisposable?>.Inner>().Default().FromConstructor();
                        }
                    }
                }
                """;

            var (_, diDiagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));
        }

        [Test]
        public void Generator_OuterTypeParameterNamedTDefaultImpl_NoCollision()
        {
            const string code = """
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public class Outer<TDefaultImpl> where TDefaultImpl : class
                    {
                        [ManualDi]
                        public class Inner
                        {
                            public Inner(TDefaultImpl value) { }
                        }
                    }
                }
                """;

            var (_, diDiagnostics) = GeneratorTestHelper.Generate(code);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));
        }

        [Test]
        public void Generator_NestedGenericWithRequiredMembersKeyedEnumerableAndCrossLevelConstraint_NoDiagnostics()
        {
            const string code = """
                using System.Collections.Generic;
                using ManualDi.Async;

                namespace TestNamespace
                {
                    public struct MyKey { }

                    public class Outer<T> where T : class
                    {
                        [ManualDi]
                        public class Inner<U> where U : class, T
                        {
                            public required T RequiredProp { get; init; }
                            public Inner([Keyed(typeof(MyKey))] T keyed, T? optional, IEnumerable<T> items, U sub) { }
                        }
                    }
                }
                """;

            var (generated, diDiagnostics) = GeneratorTestHelper.Generate(code, Microsoft.CodeAnalysis.CSharp.LanguageVersion.Preview);
            Assert.That(diDiagnostics, Is.Empty, "ManualDi diagnostics: " + string.Join("\n", diDiagnostics));
            Assert.That(generated.Count(), Is.EqualTo(1));
        }
    }
}
