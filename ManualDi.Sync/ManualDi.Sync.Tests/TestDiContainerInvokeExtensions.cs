using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Sources;

namespace ManualDi.Sync.Tests
{
    public static class TestInvokeExtensionMethodTargetExtensions
    {
        public static void SetValue(this TestDiContainerInvokeExtensions.ExtensionTarget target, int a, [Keyed(typeof(TestDiContainerInvokeExtensions.PrimaryKey))] string s = "ext_default")
        {
            target.IntValue = a;
            target.StringValue = s;
        }
    }

    public class TestDiContainerInvokeExtensions
    {
        public struct PrimaryKey { }
        public struct SecondaryKey { }

        public enum SampleEnum
        {
            First = 0,
            Second = 2
        }

        public struct SampleStruct
        {
            public int Number;
        }

        public sealed class CustomTestException : Exception
        {
            public CustomTestException(string message) : base(message) { }
        }

        public sealed class ExtensionTarget
        {
            public int IntValue { get; set; }
            public string? StringValue { get; set; }
        }

        // All members use nullable reference types so Roslyn emits [NullableContext(2)] on PureNullableContextTwoOuter
        // and omits [NullableContext] / [Nullable] on inner nested types, lambdas, and parameters.
        public class PureNullableContextTwoOuter
        {
            public string? Prop1;
            public string? Prop2;
            public string? Prop3;
            public string? Prop4;
            public string? Prop5;

            public class NestedMiddle
            {
                public string? MiddleProp;

                public class NestedInner
                {
                    public string? Captured;

                    public void Invoke(string? s)
                    {
                        Captured = s;
                    }
                }
            }

            public Action<string?> CreateLambda(Action<string?>? onCalled)
            {
                return (string? s) => onCalled?.Invoke(s);
            }

            public static void InvokeLocal(Func<Delegate, object?> invoker, out string? result)
            {
                string? captured = "initial";
                void Local(string? s) => captured = s;
                invoker((Action<string?>)Local);
                result = captured;
            }
        }

        public class NullableContextOneOuter
        {
            public string Prop1 { get; set; } = string.Empty;

            public void InvokeNonNullable(IDiContainer container)
            {
                container.InvokeDelegateUsingReflection((string s) => { });
            }

#nullable disable
            public class ObliviousNested
            {
                public void Invoke(string s) { }
            }
#nullable restore
        }

        public interface IKeyedService
        {
            string Name { get; }
        }

        [ManualDi]
        public sealed class PrimaryService : IKeyedService
        {
            public string Name => "primary";
        }

        [ManualDi]
        public sealed class SecondaryService : IKeyedService
        {
            public string Name => "secondary";
        }

        [ManualDi]
        public sealed class UnkeyedService : IKeyedService
        {
            public string Name => "unkeyed";
        }

        private sealed class ManualValueTaskSource<T> : IValueTaskSource<T>, IValueTaskSource
        {
            private ManualResetValueTaskSourceCore<T> core;

            public void SetResult(T result) => core.SetResult(result);
            public void SetException(Exception error) => core.SetException(error);

            public T GetResult(short token) => core.GetResult(token);
            void IValueTaskSource.GetResult(short token) => core.GetResult(token);
            public ValueTaskSourceStatus GetStatus(short token) => core.GetStatus(token);
            public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
                => core.OnCompleted(continuation, state, token, flags);

            public short Version => core.Version;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowCustomException()
        {
            throw new CustomTestException("boom");
        }

        [Test]
        public void TestInvoke_Int_Resolved()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(5);
            }).Build();
            
            int? result = null;
            container.InvokeDelegateUsingReflection((int value)  => result = value);
            
            Assert.That(result, Is.EqualTo(5));
        }

        [Test]
        public void TestInvoke_Int_NotResolved_Throws()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
            }).Build();
            
            Assert.Throws<InvalidOperationException>(() =>
            {
                container.InvokeDelegateUsingReflection((int a) => { });
            });
        }

        [Test]
        public void TestInvoke_NullableInt_Resolved()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(5);
            }).Build();
            
            int? result = null;
            container.InvokeDelegateUsingReflection((int? a) => result = a);
            
            Assert.That(result, Is.EqualTo(5));
        }

        [Test]
        public void TestInvoke_NullableInt_NotResolved_ReturnsNull()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
            }).Build();
            
            int? result = 5; // Initialize with non-null
            container.InvokeDelegateUsingReflection((int? a) => result = a);
            
            Assert.That(result, Is.Null);
        }

        [Test]
        public void TestInvoke_String_Resolved()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
            }).Build();

            string? result = null;
            container.InvokeDelegateUsingReflection((string s) => result = s);
            
            Assert.That(result, Is.EqualTo("hello"));
        }

        [Test]
        public void TestInvoke_String_NotResolved_Throws()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
            }).Build();
            
            Assert.Throws<InvalidOperationException>(() =>
            {
                container.InvokeDelegateUsingReflection((string s) => { });
            });
        }

        [Test]
        public void TestInvoke_NullableString_NotResolved_ReturnsNull()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
            }).Build();
            
            string? result = "not null";
            container.InvokeDelegateUsingReflection((string? s) => result = s);
            
            Assert.That(result, Is.Null);
        }
        
        [Test]
        public void TestInvoke_Mixed()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(42);
            }).Build();
            
            int resInt = 0;
            string? resString = "initial";
            container.InvokeDelegateUsingReflection((int a, string? s) => 
            {
                resInt = a;
                resString = s;
            });
            
            Assert.That(resInt, Is.EqualTo(42));
            Assert.That(resString, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_VoidReturn()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(5);
            }).Build();
            
            int result = 0;
            var returnValue = await container.InvokeDelegateUsingReflectionAsync(async (int a) => 
            {
                await Task.CompletedTask;
                result = a;
            });
            
            Assert.That(result, Is.EqualTo(5));
            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_TaskCompletedTask_ReturnsNullNotVoidTaskResult()
        {
            using var container = new DiContainerBindings().Build();

            var returnValue = await container.InvokeDelegateUsingReflectionAsync(() => Task.CompletedTask);

            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_AsyncTaskWithYield_ReturnsNullNotVoidTaskResult()
        {
            using var container = new DiContainerBindings().Build();

            bool ran = false;
            var returnValue = await container.InvokeDelegateUsingReflectionAsync(async () =>
            {
                await Task.Yield();
                ran = true;
            });

            Assert.That(ran, Is.True);
            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_TaskDelay_ReturnsNull()
        {
            using var container = new DiContainerBindings().Build();

            var returnValue = await container.InvokeDelegateUsingReflectionAsync(() => Task.Delay(1));

            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_FuncOfTaskReturningTaskFromResult_ReturnsNull()
        {
            using var container = new DiContainerBindings().Build();

            Func<Task> del = () => Task.FromResult(42);
            var returnValue = await container.InvokeDelegateUsingReflectionAsync(del);

            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_FuncOfObjectReturningTaskCompletedTask_ReturnsNull()
        {
            using var container = new DiContainerBindings().Build();

            Func<object> del = () => Task.CompletedTask;
            var returnValue = await container.InvokeDelegateUsingReflectionAsync(del);

            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_FuncOfObjectReturningTaskFromResult_ReturnsValue()
        {
            using var container = new DiContainerBindings().Build();

            Func<object> del = () => Task.FromResult(42);
            var returnValue = await container.InvokeDelegateUsingReflectionAsync(del);

            Assert.That(returnValue, Is.EqualTo(42));
        }

        [Test]
        public async Task TestInvokeAsync_FuncOfNullableTaskReturningNull_ReturnsNull()
        {
            using var container = new DiContainerBindings().Build();

            Func<Task?> del = () => null;
            var returnValue = await container.InvokeDelegateUsingReflectionAsync(del);

            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_TaskOfNullableStringReturningNull_ReturnsNull()
        {
            using var container = new DiContainerBindings().Build();

            var returnValue = await container.InvokeDelegateUsingReflectionAsync(async () =>
            {
                await Task.Yield();
                return (string?)null;
            });

            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_ValueTaskCompleted_ReturnsNull()
        {
            using var container = new DiContainerBindings().Build();

            var returnValue = await container.InvokeDelegateUsingReflectionAsync(() => ValueTask.CompletedTask);

            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_AsyncValueTask_AwaitsAndReturnsNull()
        {
            using var container = new DiContainerBindings().Build();

            bool completed = false;
            var returnValue = await container.InvokeDelegateUsingReflectionAsync(async () =>
            {
                await Task.Yield();
                completed = true;
            });

            Assert.That(completed, Is.True);
            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_ValueTaskT_CompletedSync_ReturnsValue()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(7);
            }).Build();

            var returnValue = await container.InvokeDelegateUsingReflectionAsync((int a) => new ValueTask<int>(a * 3));

            Assert.That(returnValue, Is.EqualTo(21));
        }

        [Test]
        public async Task TestInvokeAsync_AsyncValueTaskT_WithYield_AwaitsAndReturnsValue()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(8);
            }).Build();

            var returnValue = await container.InvokeDelegateUsingReflectionAsync(async ValueTask<int> (int a) =>
            {
                await Task.Yield();
                return a * 4;
            });

            Assert.That(returnValue, Is.EqualTo(32));
        }

        [Test]
        public async Task TestInvokeAsync_ValueTaskT_NullResult_ReturnsNull()
        {
            using var container = new DiContainerBindings().Build();

            var returnValue = await container.InvokeDelegateUsingReflectionAsync(() => new ValueTask<string?>((string?)null));

            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_ValueTaskAndValueTaskT_CustomIValueTaskSource_AwaitsProperly()
        {
            using var container = new DiContainerBindings().Build();

            var voidSource = new ManualValueTaskSource<bool>();
            var voidInvokeTask = container.InvokeDelegateUsingReflectionAsync(() => new ValueTask(voidSource, voidSource.Version));
            Assert.That(voidInvokeTask.IsCompleted, Is.False);
            voidSource.SetResult(true);
            var voidResult = await voidInvokeTask;
            Assert.That(voidResult, Is.Null);

            var valueSource = new ManualValueTaskSource<int>();
            var valueInvokeTask = container.InvokeDelegateUsingReflectionAsync(() => new ValueTask<int>(valueSource, valueSource.Version));
            Assert.That(valueInvokeTask.IsCompleted, Is.False);
            valueSource.SetResult(123);
            var valueResult = await valueInvokeTask;
            Assert.That(valueResult, Is.EqualTo(123));
        }

        [Test]
        public async Task TestInvokeAsync_FuncOfObjectReturningValueTask_AwaitsAndReturnsExpected()
        {
            using var container = new DiContainerBindings().Build();

            Func<object> voidVt = () => ValueTask.CompletedTask;
            Assert.That(await container.InvokeDelegateUsingReflectionAsync(voidVt), Is.Null);

            Func<object> valueVt = () => new ValueTask<int>(99);
            Assert.That(await container.InvokeDelegateUsingReflectionAsync(valueVt), Is.EqualTo(99));
        }

        [Test]
        public async Task TestInvokeAsync_ValueReturn()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(10);
            }).Build();
            
            var result = await container.InvokeDelegateUsingReflectionAsync(async (int a) => 
            {
                await Task.CompletedTask;
                return a * 2;
            });
            
            Assert.That(result, Is.EqualTo(20));
        }

        [Test]
        public async Task TestInvokeAsync_SyncDelegate_ValueReturn()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(5);
            }).Build();
            
            var result = await container.InvokeDelegateUsingReflectionAsync((int a) => a * 2);
            
            Assert.That(result, Is.EqualTo(10));
        }
        
        [Test]
        public async Task TestInvokeAsync_SyncDelegate_VoidReturn()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(5);
            }).Build();

            int result = 0;
            var returnValue = await container.InvokeDelegateUsingReflectionAsync((int a) => { result = a; });
            
            Assert.That(result, Is.EqualTo(5));
            Assert.That(returnValue, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_SyncDelegate_ExpressionAssignmentReturn()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(5);
            }).Build();

            int result = 0;
            var returnValue = await container.InvokeDelegateUsingReflectionAsync((int a) => result = a);

            Assert.That(result, Is.EqualTo(5));
            Assert.That(returnValue, Is.EqualTo(5));
        }
        
        [Test]
        public async Task TestInvokeAsync_CancellationToken_DisposesProperly()
        {
            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(5);
            }).Build();

            CancellationToken cancellationToken = CancellationToken.None;
            await container.InvokeDelegateUsingReflectionAsync((CancellationToken ct) => cancellationToken = ct);
            
            Assert.That(cancellationToken.IsCancellationRequested, Is.False);

            container.Dispose();
            
            Assert.That(cancellationToken.IsCancellationRequested, Is.True);
        }

        [Test]
        public void TestInvoke_DynamicMethod_NullDeclaringType_DoesNotThrowNullReferenceException()
        {
            using var unboundContainer = new DiContainerBindings().Build();
            var dynamicMethod = new DynamicMethod("TakeString", typeof(string), new[] { typeof(string) });
            var il = dynamicMethod.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ret);
            var del = (Func<string, string>)dynamicMethod.CreateDelegate(typeof(Func<string, string>));

            Assert.That(del.Method.DeclaringType, Is.Null);
            Assert.Throws<InvalidOperationException>(() => unboundContainer.InvokeDelegateUsingReflection(del));

            using var boundContainer = new DiContainerBindings().Install(b => b.Bind<string>().FromInstance("dyn")).Build();
            var result = boundContainer.InvokeDelegateUsingReflection(del);
            Assert.That(result, Is.EqualTo("dyn"));
        }

        [Test]
        public void TestInvoke_NestedClassInNullableContext2Outer_ResolvesNullWhenUnbound()
        {
            using var container = new DiContainerBindings().Build();
            var inner = new PureNullableContextTwoOuter.NestedMiddle.NestedInner { Captured = "initial" };
            Action<string?> del = inner.Invoke;

            // Verify this test genuinely exercises enclosing DeclaringType traversal
            Assert.That(HasNullableAttribute(del.Method.GetParameters()[0].GetCustomAttributes(false)), Is.False);
            Assert.That(HasNullableContextAttribute(del.Method.GetCustomAttributes(false)), Is.False);
            Assert.That(HasNullableContextAttribute(del.Method.DeclaringType!.GetCustomAttributes(false)), Is.False);
            Assert.That(HasNullableContextAttribute(del.Method.DeclaringType!.DeclaringType!.GetCustomAttributes(false)), Is.False);
            Assert.That(GetNullableContextFlag(typeof(PureNullableContextTwoOuter).GetCustomAttributes(false)), Is.EqualTo((byte)2));

            Assert.DoesNotThrow(() => container.InvokeDelegateUsingReflection(del));
            Assert.That(inner.Captured, Is.Null);
        }

        private static bool HasNullableAttribute(object[] attrs)
        {
            foreach (var attr in attrs)
            {
                if (attr.GetType().FullName == "System.Runtime.CompilerServices.NullableAttribute")
                    return true;
            }
            return false;
        }

        private static bool HasNullableContextAttribute(object[] attrs)
        {
            return GetNullableContextFlag(attrs) is not null;
        }

        private static byte? GetNullableContextFlag(object[] attrs)
        {
            foreach (var attr in attrs)
            {
                var type = attr.GetType();
                if (type.FullName == "System.Runtime.CompilerServices.NullableContextAttribute")
                {
                    return (byte?)type.GetField("Flag")?.GetValue(attr);
                }
            }
            return null;
        }

        [Test]
        public void TestInvoke_LambdaInNullableContext2Outer_ResolvesNullWhenUnbound()
        {
            using var container = new DiContainerBindings().Build();
            var outer = new PureNullableContextTwoOuter();
            string? captured = "initial";
            var lambda = outer.CreateLambda(s => captured = s);

            Assert.That(HasNullableAttribute(lambda.Method.GetParameters()[0].GetCustomAttributes(false)), Is.False);
            Assert.That(HasNullableContextAttribute(lambda.Method.GetCustomAttributes(false)), Is.False);
            Assert.That(HasNullableContextAttribute(lambda.Method.DeclaringType!.GetCustomAttributes(false)), Is.False);

            container.InvokeDelegateUsingReflection(lambda);

            Assert.That(captured, Is.Null);
        }

        [Test]
        public void TestInvoke_LocalFunctionInNullableContext2Outer_ResolvesNullWhenUnbound()
        {
            using var container = new DiContainerBindings().Build();

            PureNullableContextTwoOuter.InvokeLocal(d => container.InvokeDelegateUsingReflection(d), out var result);

            Assert.That(result, Is.Null);
        }

        [Test]
        public void TestInvoke_NonNullableParamInsideNullableContext1Outer_Throws()
        {
            using var container = new DiContainerBindings().Build();
            var outer = new NullableContextOneOuter();

            Assert.Throws<InvalidOperationException>(() => outer.InvokeNonNullable(container));
        }

        [Test]
        public void TestInvoke_ObliviousNestedInsideNullableContext1Outer_Throws()
        {
            using var container = new DiContainerBindings().Build();
            var oblivious = new NullableContextOneOuter.ObliviousNested();

            Assert.Throws<InvalidOperationException>(() => container.InvokeDelegateUsingReflection((Action<string>)oblivious.Invoke));
        }

        [Test]
        public void TestInvoke_GenericReferenceCollections_NullabilityChecksOuterType()
        {
            using var container = new DiContainerBindings().Build();

            Assert.Throws<InvalidOperationException>(() =>
                container.InvokeDelegateUsingReflection((List<string?> list) => { }));

            List<string>? captured = new();
            container.InvokeDelegateUsingReflection((List<string>? list) => captured = list);
            Assert.That(captured, Is.Null);
        }

        [Test]
        public void TestInvoke_KeyedParameters_ResolvesCorrectKeyedBindings()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<IKeyedService, UnkeyedService>().Default().FromConstructor();
                b.BindKeyed<IKeyedService, PrimaryService, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IKeyedService, SecondaryService, SecondaryKey>().Default().FromConstructor();
                b.BindKeyed<int, PrimaryKey>().FromInstance(100);
            }).Build();

            IKeyedService? r1 = null;
            IKeyedService? r2 = null;
            IKeyedService? r3 = null;
            int r4 = 0;
            container.InvokeDelegateUsingReflection((
                [Keyed(typeof(PrimaryKey))] IKeyedService p,
                [Keyed(typeof(SecondaryKey))] IKeyedService s,
                IKeyedService u,
                [Keyed(typeof(PrimaryKey))] int i) =>
            {
                r1 = p;
                r2 = s;
                r3 = u;
                r4 = i;
            });

            Assert.That(r1?.Name, Is.EqualTo("primary"));
            Assert.That(r2?.Name, Is.EqualTo("secondary"));
            Assert.That(r3?.Name, Is.EqualTo("unkeyed"));
            Assert.That(r4, Is.EqualTo(100));
        }

        [Test]
        public void TestInvoke_KeyedParameters_MissingKeyedBinding_RespectsNullabilityAndThrowsOtherwise()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("unkeyed");
                b.Bind<int>().FromInstance(99);
            }).Build();

            Assert.Throws<InvalidOperationException>(() =>
                container.InvokeDelegateUsingReflection(([Keyed(typeof(PrimaryKey))] string p) => { }));

            Assert.Throws<InvalidOperationException>(() =>
                container.InvokeDelegateUsingReflection(([Keyed(typeof(PrimaryKey))] int p) => { }));

            string? resString = "initial";
            int? resInt = 1;
            container.InvokeDelegateUsingReflection((
                [Keyed(typeof(PrimaryKey))] string? p,
                [Keyed(typeof(PrimaryKey))] int? i) =>
            {
                resString = p;
                resInt = i;
            });

            Assert.That(resString, Is.Null);
            Assert.That(resInt, Is.Null);
        }

        [Test]
        public void TestInvoke_KeyedNullableValueType_Resolved()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<int, PrimaryKey>().FromInstance(55);
            }).Build();

            int? result = null;
            container.InvokeDelegateUsingReflection(([Keyed(typeof(PrimaryKey))] int? i) => result = i);

            Assert.That(result, Is.EqualTo(55));
        }

        private static void MethodWithDefaultParameters(
            out (int a, string s, string? ns, int? ni, int? niNull, SampleEnum e, SampleEnum? ne, SampleStruct st, Guid g, DateTime dt, decimal dec, string keyedFallback) captured,
            int a = 10,
            string s = "default_str",
            string? ns = "non_null_default",
            int? ni = 25,
            int? niNull = null,
            SampleEnum e = SampleEnum.Second,
            SampleEnum? ne = SampleEnum.Second,
            SampleStruct st = default,
            Guid g = default,
            DateTime dt = default,
            decimal dec = 12.5m,
            [Keyed(typeof(PrimaryKey))] string keyedFallback = "keyed_default")
        {
            captured = (a, s, ns, ni, niNull, e, ne, st, g, dt, dec, keyedFallback);
        }

        [Test]
        public void TestInvoke_DefaultParameterValues_WhenUnbound_UsesDefaultValues()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("unkeyed_string");
            }).Build();

            (int a, string s, string? ns, int? ni, int? niNull, SampleEnum e, SampleEnum? ne, SampleStruct st, Guid g, DateTime dt, decimal dec, string keyedFallback) captured = default;

            void Target(
                int a = 10,
                string s = "default_str",
                string? ns = "non_null_default",
                int? ni = 25,
                int? niNull = null,
                SampleEnum e = SampleEnum.Second,
                SampleEnum? ne = SampleEnum.Second,
                SampleStruct st = default,
                Guid g = default,
                DateTime dt = default,
                decimal dec = 12.5m,
                [Keyed(typeof(PrimaryKey))] string keyedFallback = "keyed_default")
            {
                MethodWithDefaultParameters(out captured, a, s, ns, ni, niNull, e, ne, st, g, dt, dec, keyedFallback);
            }

            container.InvokeDelegateUsingReflection(Target);

            Assert.That(captured.a, Is.EqualTo(10));
            Assert.That(captured.s, Is.EqualTo("unkeyed_string")); // bound overrides default
            Assert.That(captured.ns, Is.EqualTo("unkeyed_string")); // bound overrides default
            Assert.That(captured.ni, Is.EqualTo(25));
            Assert.That(captured.niNull, Is.Null);
            Assert.That(captured.e, Is.EqualTo(SampleEnum.Second));
            Assert.That(captured.ne, Is.EqualTo(SampleEnum.Second));
            Assert.That(captured.st, Is.EqualTo(default(SampleStruct)));
            Assert.That(captured.g, Is.EqualTo(Guid.Empty));
            Assert.That(captured.dt, Is.EqualTo(default(DateTime)));
            Assert.That(captured.dec, Is.EqualTo(12.5m));
            Assert.That(captured.keyedFallback, Is.EqualTo("keyed_default"));
        }

        [Test]
        public void TestInvoke_DefaultParameterValues_WhenContainerHasBinding_ContainerOverridesDefault()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(999);
                b.BindKeyed<IKeyedService, PrimaryService, PrimaryKey>().Default().FromConstructor();
            }).Build();

            int resInt = 0;
            int? resNullableInt = null;
            string? resNullableStr = null;
            IKeyedService? resKeyedSvc = null;
            CancellationToken resCt = CancellationToken.None;
            IDiContainer? resContainer = null;

            container.InvokeDelegateUsingReflection((
                int a = 10,
                int? b = 20,
                string? s = "str_default",
                [Keyed(typeof(PrimaryKey))] IKeyedService? ks = null,
                CancellationToken ct = default,
                IDiContainer? c = null) =>
            {
                resInt = a;
                resNullableInt = b;
                resNullableStr = s;
                resKeyedSvc = ks;
                resCt = ct;
                resContainer = c;
            });

            Assert.That(resInt, Is.EqualTo(999));
            Assert.That(resNullableInt, Is.EqualTo(999));
            Assert.That(resNullableStr, Is.EqualTo("str_default"));
            Assert.That(resKeyedSvc?.Name, Is.EqualTo("primary"));
            Assert.That(resCt, Is.EqualTo(container.CancellationToken));
            Assert.That(resContainer, Is.SameAs(container));
        }

        [Test]
        public void TestInvoke_ExtensionMethodBoundDelegate_ResolvesRemainingParameters()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<int>().FromInstance(77);
                b.BindKeyed<string, PrimaryKey>().FromInstance("keyed_ext");
            }).Build();

            var target = new ExtensionTarget();
            var boundExtension = target.SetValue;

            container.InvokeDelegateUsingReflection(boundExtension);

            Assert.That(target.IntValue, Is.EqualTo(77));
            Assert.That(target.StringValue, Is.EqualTo("keyed_ext"));
        }

        [Test]
        public void TestInvoke_LambdaWithDefaultParameter_UsesDefaultValue()
        {
            using var container = new DiContainerBindings().Build();

            var lambda = (int a = 99, string s = "lambda_default") => $"{a}:{s}";
            var result = container.InvokeDelegateUsingReflection(lambda);

            Assert.That(result, Is.EqualTo("99:lambda_default"));
        }

        [Test]
        public void TestInvoke_SyncException_UnwrapsTargetInvocationException()
        {
            using var container = new DiContainerBindings().Build();

            var ex = Assert.Throws<CustomTestException>(() =>
            {
                container.InvokeDelegateUsingReflection(() => ThrowCustomException());
            });

            Assert.That(ex!.Message, Is.EqualTo("boom"));
            Assert.That(ex.StackTrace, Does.Contain(nameof(ThrowCustomException)));
        }

        [Test]
        public void TestInvokeAsync_SyncThrow_UnwrapsTargetInvocationException()
        {
            using var container = new DiContainerBindings().Build();

            var ex = Assert.ThrowsAsync<CustomTestException>(async () =>
            {
                await container.InvokeDelegateUsingReflectionAsync(() => ThrowCustomException());
            });

            Assert.That(ex!.Message, Is.EqualTo("boom"));
            Assert.That(ex.StackTrace, Does.Contain(nameof(ThrowCustomException)));
        }

        [Test]
        public void TestInvokeAsync_TaskAndValueTaskExceptions_PropagateOriginalException()
        {
            using var container = new DiContainerBindings().Build();

            var exTask = Assert.ThrowsAsync<CustomTestException>(async () =>
            {
                await container.InvokeDelegateUsingReflectionAsync(async () =>
                {
                    await Task.Yield();
                    ThrowCustomException();
                });
            });
            Assert.That(exTask!.StackTrace, Does.Contain(nameof(ThrowCustomException)));

            var exTaskT = Assert.ThrowsAsync<CustomTestException>(async () =>
            {
                await container.InvokeDelegateUsingReflectionAsync(async Task<int> () =>
                {
                    await Task.Yield();
                    ThrowCustomException();
                    return 0;
                });
            });
            Assert.That(exTaskT!.StackTrace, Does.Contain(nameof(ThrowCustomException)));

            var exValueTask = Assert.ThrowsAsync<CustomTestException>(async () =>
            {
                await container.InvokeDelegateUsingReflectionAsync(async ValueTask () =>
                {
                    await Task.Yield();
                    ThrowCustomException();
                });
            });
            Assert.That(exValueTask!.StackTrace, Does.Contain(nameof(ThrowCustomException)));

            var exValueTaskT = Assert.ThrowsAsync<CustomTestException>(async () =>
            {
                await container.InvokeDelegateUsingReflectionAsync(async ValueTask<int> () =>
                {
                    await Task.Yield();
                    ThrowCustomException();
                    return 0;
                });
            });
            Assert.That(exValueTaskT!.StackTrace, Does.Contain(nameof(ThrowCustomException)));

            var exFaultedValueTaskT = Assert.ThrowsAsync<CustomTestException>(async () =>
            {
                await container.InvokeDelegateUsingReflectionAsync(() => ValueTask.FromException<int>(new CustomTestException("faulted")));
            });
            Assert.That(exFaultedValueTaskT!.Message, Is.EqualTo("faulted"));
        }

        [Test]
        public void TestInvokeAsync_CanceledTaskAndValueTask_PropagatesOperationCanceled()
        {
            using var container = new DiContainerBindings().Build();
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.ThrowsAsync<TaskCanceledException>(async () =>
            {
                await container.InvokeDelegateUsingReflectionAsync(() => Task.FromCanceled<int>(cts.Token));
            });

            Assert.ThrowsAsync<TaskCanceledException>(async () =>
            {
                await container.InvokeDelegateUsingReflectionAsync(() => ValueTask.FromCanceled<int>(cts.Token));
            });
        }
    }
}
