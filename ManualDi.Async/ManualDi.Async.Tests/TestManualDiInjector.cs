using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests
{
    public class TestManualDiInjector
    {
        public record IntBox(int Value);
        public record BoolBox(bool Value);
        public record DoubleBox(double Value);

        [ManualDiInjectable]
        public class SimpleTarget
        {
            public string? Name { get; private set; }
            public IntBox? Value { get; private set; }
            public IDiContainer? Container { get; private set; }
            public CancellationToken CancellationToken { get; private set; }

            public void Inject(string name, IntBox value, IDiContainer container, CancellationToken cancellationToken)
            {
                Name = name;
                Value = value;
                Container = container;
                CancellationToken = cancellationToken;
            }
        }

        [Test]
        public async Task TestSimpleInjection()
        {
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
                b.Bind<IntBox>().FromInstance(new IntBox(42));
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            var target = new SimpleTarget();
            Assert.That(ManualDiInjector.CanInject(target), Is.True);
            Assert.That(ManualDiInjector.CanInject(typeof(SimpleTarget)), Is.True);

            ManualDiInjector.Inject(target, diContainer);

            Assert.That(target.Name, Is.EqualTo("hello"));
            Assert.That(target.Value, Is.EqualTo(new IntBox(42)));
            Assert.That(target.Container, Is.SameAs(diContainer));
            Assert.That(target.CancellationToken, Is.EqualTo(diContainer.CancellationToken));
        }

        // --- Inheritance with in-between type without attribute ---

        [ManualDiInjectable]
        public class BaseA
        {
            public List<string> CallOrder { get; } = new();

            public void Inject(string message)
            {
                CallOrder.Add($"BaseA:{message}");
            }
        }

        public class MiddleB : BaseA
        {
            public void Inject(IntBox ignore)
            {
                CallOrder.Add($"MiddleB:{ignore.Value}");
            }
        }

        [ManualDiInjectable]
        public class ChildC : MiddleB
        {
            public new void Inject(IntBox count)
            {
                CallOrder.Add($"ChildC:{count.Value}");
            }
        }

        [Test]
        public async Task TestInheritanceWithInBetweenUnmarkedClass()
        {
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("message_from_di");
                b.Bind<IntBox>().FromInstance(new IntBox(123));
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            // 1. ChildC is decorated and should inject BaseA then ChildC, skipping MiddleB
            var child = new ChildC();
            Assert.That(ManualDiInjector.CanInject(child), Is.True);
            ManualDiInjector.Inject(child, diContainer);

            Assert.That(child.CallOrder, Is.EqualTo(new[]
            {
                "BaseA:message_from_di",
                "ChildC:123"
            }));

            // 2. MiddleB is NOT decorated and should not be registered
            var middle = new MiddleB();
            Assert.That(ManualDiInjector.CanInject(middle), Is.False);
            Assert.Throws<InvalidOperationException>(() => ManualDiInjector.Inject(middle, diContainer));

            // 3. BaseA is decorated and should inject BaseA only
            var baseA = new BaseA();
            Assert.That(ManualDiInjector.CanInject(baseA), Is.True);
            ManualDiInjector.Inject(baseA, diContainer);
            Assert.That(baseA.CallOrder, Is.EqualTo(new[]
            {
                "BaseA:message_from_di"
            }));
        }

        // --- Generic base class inheritance ---

        [ManualDiInjectable]
        public class GenericBase<T> where T : class
        {
            public List<string> InjectedValues { get; } = new();

            public void Inject(T value)
            {
                InjectedValues.Add($"GenericBase:{value}");
            }
        }

        public class InBetweenGeneric<T> : GenericBase<T> where T : class
        {
        }

        [ManualDiInjectable]
        public class ConcreteChild : InBetweenGeneric<string>
        {
            public void Inject(IntBox number)
            {
                InjectedValues.Add($"ConcreteChild:{number.Value}");
            }
        }

        [Test]
        public async Task TestGenericBaseInheritance()
        {
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("generic_arg");
                b.Bind<IntBox>().FromInstance(new IntBox(555));
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            var concrete = new ConcreteChild();
            ManualDiInjector.Inject(concrete, diContainer);

            Assert.That(concrete.InjectedValues, Is.EqualTo(new[]
            {
                "GenericBase:generic_arg",
                "ConcreteChild:555"
            }));
        }

        // --- Multi-level skipping ---

        [ManualDiInjectable]
        public class Level1
        {
            public List<string> Calls { get; } = new();

            public void Inject(string s)
            {
                Calls.Add($"L1:{s}");
            }
        }

        public class Level2 : Level1
        {
        }

        public class Level3 : Level2
        {
        }

        [ManualDiInjectable]
        public class Level4 : Level3
        {
            public void Inject(IntBox i)
            {
                Calls.Add($"L4:{i.Value}");
            }
        }

        [Test]
        public async Task TestMultiLevelSkipping()
        {
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("deep");
                b.Bind<IntBox>().FromInstance(new IntBox(4));
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            var l4 = new Level4();
            ManualDiInjector.Inject(l4, diContainer);

            Assert.That(l4.Calls, Is.EqualTo(new[]
            {
                "L1:deep",
                "L4:4"
            }));
        }

        // --- Abstract base class ---

        [ManualDiInjectable]
        public abstract class AbstractBaseClass
        {
            public string? BaseString { get; private set; }

            public void Inject(string s)
            {
                BaseString = s;
            }
        }

        [ManualDiInjectable]
        public class DerivedFromAbstract : AbstractBaseClass
        {
            public IntBox? DerivedValue { get; private set; }

            public void Inject(IntBox i)
            {
                DerivedValue = i;
            }
        }

        [Test]
        public async Task TestAbstractBaseClass()
        {
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("abstract_base");
                b.Bind<IntBox>().FromInstance(new IntBox(77));
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            var derived = new DerivedFromAbstract();
            ManualDiInjector.Inject(derived, diContainer);

            Assert.That(derived.BaseString, Is.EqualTo("abstract_base"));
            Assert.That(derived.DerivedValue, Is.EqualTo(new IntBox(77)));
            Assert.That(ManualDiInjector.CanInject(typeof(AbstractBaseClass)), Is.False);
        }

        // --- Target without direct Inject method ---

        [ManualDiInjectable]
        public class BaseWithInject
        {
            public string? InjectedMessage { get; private set; }

            public void Inject(string message)
            {
                InjectedMessage = message;
            }
        }

        [ManualDiInjectable]
        public class DerivedWithoutInject : BaseWithInject
        {
        }

        [Test]
        public async Task TestDerivedWithoutDirectInjectMethod()
        {
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("only_base");
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            var derived = new DerivedWithoutInject();
            ManualDiInjector.Inject(derived, diContainer);

            Assert.That(derived.InjectedMessage, Is.EqualTo("only_base"));
        }

        // --- Complex parameter resolutions: Keyed, Nullable, Collections, Out ---

        public struct KeyA { }
        public struct KeyB { }

        public class UnboundService { }

        [ManualDiInjectable]
        public class ComplexParametersTarget
        {
            public string? KeyedA { get; private set; }
            public string? KeyedB { get; private set; }
            public IntBox? NullableIntBox { get; private set; }
            public DoubleBox? NullableDoubleBox { get; private set; }
            public string? NullableString { get; private set; }
            public UnboundService? NullableUnbound { get; private set; }
            public List<IntBox>? IntBoxList { get; private set; }
            public string[]? StringArray { get; private set; }

            public void Inject(
                [Keyed(typeof(KeyA))] string keyedA,
                [Keyed(typeof(KeyB))] string? keyedB,
                IntBox? nullableIntBox,
                DoubleBox? nullableDoubleBox,
                string? nullableString,
                UnboundService? nullableUnbound,
                List<IntBox> intBoxList,
                string[] stringArray,
                out string outParam)
            {
                KeyedA = keyedA;
                KeyedB = keyedB;
                NullableIntBox = nullableIntBox;
                NullableDoubleBox = nullableDoubleBox;
                NullableString = nullableString;
                NullableUnbound = nullableUnbound;
                IntBoxList = intBoxList;
                StringArray = stringArray;
                outParam = "out_value";
            }
        }

        [Test]
        public async Task TestComplexParameterResolutions()
        {
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<string, KeyA>().FromInstance("keyed_a_value");
                b.Bind<IntBox>().FromInstance(new IntBox(1));
                b.Bind<IntBox>().FromInstance(new IntBox(2));
                b.Bind<string>().FromInstance("str1");
                b.Bind<string>().FromInstance("str2");
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            var target = new ComplexParametersTarget();
            ManualDiInjector.Inject(target, diContainer);

            Assert.That(target.KeyedA, Is.EqualTo("keyed_a_value"));
            Assert.That(target.KeyedB, Is.Null);
            Assert.That(target.NullableIntBox, Is.EqualTo(new IntBox(1)));
            Assert.That(target.NullableDoubleBox, Is.Null);
            Assert.That(target.NullableString, Is.EqualTo("keyed_a_value"));
            Assert.That(target.NullableUnbound, Is.Null);
            Assert.That(target.IntBoxList, Is.EquivalentTo(new[] { new IntBox(1), new IntBox(2) }));
            Assert.That(target.StringArray, Is.EquivalentTo(new[] { "keyed_a_value", "str1", "str2" }));
        }

        // --- Exception handling and CanInject ---

        public class UnregisteredClass
        {
        }

        [Test]
        public async Task TestUnregisteredType()
        {
            var diContainer = await new DiContainerBindings().Build(CancellationToken.None);
            await using var _ = diContainer;
            var unregistered = new UnregisteredClass();

            Assert.That(ManualDiInjector.CanInject(unregistered), Is.False);
            Assert.That(ManualDiInjector.CanInject(typeof(UnregisteredClass)), Is.False);
            Assert.Throws<InvalidOperationException>(() => ManualDiInjector.Inject(unregistered, diContainer));
        }

        // --- Generator diagnostic tests ---

        [Test]
        public void TestGeneratorCodeGeneration()
        {
            var code = @"
using ManualDi.Async;

namespace TestNamespace
{
    [ManualDiInjectable]
    public class Base
    {
        public void Inject(string str) {}
    }

    public class Middle : Base
    {
    }

    [ManualDiInjectable]
    public class Child : Middle
    {
        public void Inject(object obj) {}
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.GenerateInjectable(code);
            Assert.That(diagnostics, Is.Empty);

            var codeList = new List<string>(generatedCode);
            Assert.That(codeList.Count, Is.GreaterThanOrEqualTo(3)); // Base injector, Child injector, Registration
            Assert.That(codeList.Exists(x => x.Contains("ManualDi_TestNamespace_Base_Injector")), Is.True);
            Assert.That(codeList.Exists(x => x.Contains("ManualDi_TestNamespace_Child_Injector")), Is.True);
            Assert.That(codeList.Exists(x => x.Contains("ManualDi_Injection_Registration")), Is.True);
            Assert.That(codeList.Exists(x => x.Contains("ManualDi_TestNamespace_Base_Injector.Inject(target, container)")), Is.True);
        }

        [Test]
        public void TestGeneratorUnityAwareCodeGeneration()
        {
            var code = @"
using ManualDi.Async;

namespace UnityEngine.Scripting
{
    public class PreserveAttribute : System.Attribute {}
}

namespace UnityEngine
{
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : System.Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) {}
    }
}

namespace TestUnityNamespace
{
    [ManualDiInjectable]
    public class UnityTarget
    {
        public void Inject(string msg) {}
    }
}
";
            var (generatedCode, diagnostics) = GeneratorTestHelper.GenerateInjectable(code);
            Assert.That(diagnostics, Is.Empty);

            var codeList = new List<string>(generatedCode);
            var regFile = codeList.Find(x => x.Contains("ManualDi_Injection_Registration"));
            var injectorFile = codeList.Find(x => x.Contains("ManualDi_TestUnityNamespace_UnityTarget_Injector"));

            Assert.That(regFile, Is.Not.Null);
            Assert.That(regFile, Does.Contain("[global::UnityEngine.Scripting.Preserve]"));
            Assert.That(regFile, Does.Contain("[global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]"));
            Assert.That(regFile, Does.Contain("[global::System.Runtime.CompilerServices.ModuleInitializer]"));
            Assert.That(regFile, Does.Not.Contain("AggressiveInlining"));

            Assert.That(injectorFile, Is.Not.Null);
            Assert.That(injectorFile, Does.Contain("[global::UnityEngine.Scripting.Preserve]"));
            Assert.That(injectorFile, Does.Contain("AggressiveInlining"));
        }

        // --- 5-Level Interleaved Inheritance: A (injected) -> B (not) -> C (injected) -> D (not) -> E (injected) ---

        [ManualDiInjectable]
        public class InterleavedA
        {
            public List<string> Sequence { get; } = new();

            public void Inject(string msg)
            {
                Sequence.Add($"A:{msg}");
            }
        }

        public class InterleavedB : InterleavedA
        {
            public void Inject(IntBox num)
            {
                Sequence.Add($"B:{num.Value}");
            }
        }

        [ManualDiInjectable]
        public class InterleavedC : InterleavedB
        {
            public new void Inject(IntBox num)
            {
                Sequence.Add($"C:{num.Value}");
            }
        }

        public class InterleavedD : InterleavedC
        {
        }

        [ManualDiInjectable]
        public class InterleavedE : InterleavedD
        {
            public void Inject(BoolBox flag)
            {
                Sequence.Add($"E:{flag.Value}");
            }
        }

        [Test]
        public async Task TestFiveLevelInterleavedInheritance()
        {
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("str");
                b.Bind<IntBox>().FromInstance(new IntBox(42));
                b.Bind<BoolBox>().FromInstance(new BoolBox(true));
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            // InterleavedE should execute A, then C, then E (skipping B and D)
            var e = new InterleavedE();
            ManualDiInjector.Inject(e, diContainer);
            Assert.That(e.Sequence, Is.EqualTo(new[] { "A:str", "C:42", "E:True" }));

            // InterleavedD is not registered
            var d = new InterleavedD();
            Assert.That(ManualDiInjector.CanInject(d), Is.False);
            Assert.Throws<InvalidOperationException>(() => ManualDiInjector.Inject(d, diContainer));

            // InterleavedC should execute A, then C
            var c = new InterleavedC();
            ManualDiInjector.Inject(c, diContainer);
            Assert.That(c.Sequence, Is.EqualTo(new[] { "A:str", "C:42" }));

            // InterleavedB is not registered
            var bInstance = new InterleavedB();
            Assert.That(ManualDiInjector.CanInject(bInstance), Is.False);
            Assert.Throws<InvalidOperationException>(() => ManualDiInjector.Inject(bInstance, diContainer));

            // InterleavedA should execute A
            var a = new InterleavedA();
            ManualDiInjector.Inject(a, diContainer);
            Assert.That(a.Sequence, Is.EqualTo(new[] { "A:str" }));
        }

        // --- Generic with constraints ---

        public interface IServiceConstraint { }
        public class ServiceConstraintImpl : IServiceConstraint { }

        [ManualDiInjectable]
        public class GenericWithConstraint<T> where T : class, IServiceConstraint
        {
            public T? Service { get; private set; }

            public void Inject(T service)
            {
                Service = service;
            }
        }

        [ManualDiInjectable]
        public class ConcreteWithConstraint : GenericWithConstraint<ServiceConstraintImpl>
        {
            public string? Extra { get; private set; }

            public void Inject(string extra)
            {
                Extra = extra;
            }
        }

        [Test]
        public async Task TestGenericWithConstraint()
        {
            var impl = new ServiceConstraintImpl();
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<ServiceConstraintImpl>().FromInstance(impl);
                b.Bind<string>().FromInstance("extra_data");
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            var concrete = new ConcreteWithConstraint();
            ManualDiInjector.Inject(concrete, diContainer);

            Assert.That(concrete.Service, Is.SameAs(impl));
            Assert.That(concrete.Extra, Is.EqualTo("extra_data"));
        }

        // --- Manual Registration ---

        public class CustomTarget
        {
            public IntBox? InjectedNumber { get; set; }
        }

        [Test]
        public async Task TestCustomManualRegistration()
        {
            var diContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<IntBox>().FromInstance(new IntBox(789));
            }).Build(CancellationToken.None);
            await using var _ = diContainer;

            var custom = new CustomTarget();
            Assert.That(ManualDiInjector.CanInject(custom), Is.False);
            Assert.That(ManualDiInjector.CanInject(typeof(CustomTarget)), Is.False);

            ManualDiInjector.Register(typeof(CustomTarget), (target, container) =>
            {
                ((CustomTarget)target).InjectedNumber = container.Resolve<IntBox>();
            });

            Assert.That(ManualDiInjector.CanInject(custom), Is.True);
            Assert.That(ManualDiInjector.CanInject(typeof(CustomTarget)), Is.True);

            ManualDiInjector.Inject(custom, diContainer);
            Assert.That(custom.InjectedNumber, Is.EqualTo(new IntBox(789)));
        }

        // --- Concurrency ---

        private abstract class ConcurrentTargetBase
        {
            public int Value { get; set; }
            public IDiContainer? Container { get; set; }
        }

        private sealed class ConcurrentTarget<T> : ConcurrentTargetBase
        {
        }

        private readonly struct ConcurrentPair<TFirst, TSecond>
        {
        }

        private static Type[] CreateConcurrentTargetTypes()
        {
            var typeArgs = new[]
            {
                typeof(int), typeof(long), typeof(short), typeof(byte),
                typeof(sbyte), typeof(uint), typeof(ulong), typeof(ushort),
                typeof(float), typeof(double), typeof(decimal), typeof(bool),
                typeof(char), typeof(string), typeof(object), typeof(Guid)
            };

            var types = new Type[typeArgs.Length * typeArgs.Length];
            var index = 0;
            foreach (var first in typeArgs)
            {
                foreach (var second in typeArgs)
                {
                    var pairType = typeof(ConcurrentPair<,>).MakeGenericType(first, second);
                    types[index++] = typeof(ConcurrentTarget<>).MakeGenericType(pairType);
                }
            }

            return types;
        }

        [Test]
        public async Task TestConcurrentRegisterCanInjectAndInject()
        {
            var diContainer = await new DiContainerBindings().Build(CancellationToken.None);
            await using var _ = diContainer;
            var targetTypes = CreateConcurrentTargetTypes();
            var typeCount = targetTypes.Length;

            const int writerCount = 4;
            const int readerCount = 4;
            const int writerPasses = 8;

            var readerInstances = new ConcurrentTargetBase[readerCount][];
            for (var r = 0; r < readerCount; r++)
            {
                readerInstances[r] = new ConcurrentTargetBase[typeCount];
                for (var i = 0; i < typeCount; i++)
                {
                    readerInstances[r][i] = (ConcurrentTargetBase)Activator.CreateInstance(targetTypes[i])!;
                }
            }

            var exceptions = new ConcurrentQueue<Exception>();
            var writersRemaining = writerCount;
            var successfulInjects = 0;

            using var ready = new CountdownEvent(writerCount + readerCount);
            using var start = new ManualResetEventSlim(false);
            var threads = new Thread[writerCount + readerCount];

            for (var w = 0; w < writerCount; w++)
            {
                var writerId = w;
                threads[w] = new Thread(() =>
                {
                    ready.Signal();
                    start.Wait();

                    try
                    {
                        var offset = (typeCount / writerCount) * writerId;
                        for (var pass = 0; pass < writerPasses; pass++)
                        {
                            for (var j = 0; j < typeCount; j++)
                            {
                                var index = (j + offset) % typeCount;
                                var expectedValue = index + 1;
                                ManualDiInjector.Register(targetTypes[index], (target, container) =>
                                {
                                    var typed = (ConcurrentTargetBase)target;
                                    typed.Value = expectedValue;
                                    typed.Container = container;
                                });
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        exceptions.Enqueue(ex);
                    }
                    finally
                    {
                        Interlocked.Decrement(ref writersRemaining);
                    }
                })
                {
                    IsBackground = true
                };
            }

            for (var r = 0; r < readerCount; r++)
            {
                var readerId = r;
                threads[writerCount + r] = new Thread(() =>
                {
                    ready.Signal();
                    start.Wait();

                    try
                    {
                        var instances = readerInstances[readerId];
                        var offset = (typeCount / readerCount) * readerId;
                        do
                        {
                            for (var j = 0; j < typeCount; j++)
                            {
                                var index = (j + offset) % typeCount;
                                var type = targetTypes[index];
                                var instance = instances[index];

                                var canInjectType = ManualDiInjector.CanInject(type);
                                var canInjectInstance = ManualDiInjector.CanInject(instance);
                                if (canInjectType && !canInjectInstance)
                                {
                                    throw new InvalidOperationException($"CanInject(Type) returned true while CanInject(object) returned false for index {index}.");
                                }

                                if (canInjectInstance)
                                {
                                    instance.Value = 0;
                                    instance.Container = null;
                                    ManualDiInjector.Inject(instance, diContainer);
                                    if (instance.Value != index + 1 || !ReferenceEquals(instance.Container, diContainer))
                                    {
                                        throw new InvalidOperationException($"Unexpected injection result for index {index}.");
                                    }

                                    Interlocked.Increment(ref successfulInjects);
                                }
                            }
                        }
                        while (Volatile.Read(ref writersRemaining) > 0);
                    }
                    catch (Exception ex)
                    {
                        exceptions.Enqueue(ex);
                    }
                })
                {
                    IsBackground = true
                };
            }

            foreach (var thread in threads)
            {
                thread.Start();
            }

            Assert.That(ready.Wait(TimeSpan.FromSeconds(10)), Is.True);
            start.Set();

            foreach (var thread in threads)
            {
                Assert.That(thread.Join(TimeSpan.FromSeconds(30)), Is.True);
            }

            Assert.That(exceptions, Is.Empty);
            Assert.That(successfulInjects, Is.GreaterThan(0));

            for (var i = 0; i < typeCount; i++)
            {
                var type = targetTypes[i];
                var instance = (ConcurrentTargetBase)Activator.CreateInstance(type)!;
                Assert.That(ManualDiInjector.CanInject(type), Is.True);
                Assert.That(ManualDiInjector.CanInject(instance), Is.True);

                ManualDiInjector.Inject(instance, diContainer);
                Assert.That(instance.Value, Is.EqualTo(i + 1));
                Assert.That(instance.Container, Is.SameAs(diContainer));
            }
        }
    }
}
