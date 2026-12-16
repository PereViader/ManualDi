using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Sync.Tests
{
    public class TestDiContainerInvokeExtensions
    {
        [Test]
        public void TestInvoke_ValueType_Throws()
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
        public void TestInvoke_NullableValueType_Throws()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
            }).Build();
            
            Assert.Throws<InvalidOperationException>(() =>
            {
                container.InvokeDelegateUsingReflection((int? a) => { });
            });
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
            var obj = new object();
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(obj);
            }).Build();
            
            object? resObj = null;
            string? resString = "initial";
            container.InvokeDelegateUsingReflection((object a, string? s) => 
            {
                resObj = a;
                resString = s;
            });
            
            Assert.That(resObj, Is.SameAs(obj));
            Assert.That(resString, Is.Null);
        }

        [Test]
        public async Task TestInvokeAsync_VoidReturn()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("5");
            }).Build();
            
            string? result = null;
            await container.InvokeDelegateUsingReflectionAsync(async (string a) => 
            {
                await Task.CompletedTask;
                result = a;
            });
            
            Assert.That(result, Is.EqualTo("5"));
        }

        [Test]
        public async Task TestInvokeAsync_ValueReturn()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
            }).Build();
            
            var result = await container.InvokeDelegateUsingReflectionAsync(async (string a) => 
            {
                await Task.CompletedTask;
                return a + " world";
            });
            
            Assert.That(result, Is.EqualTo("hello world"));
        }

        [Test]
        public async Task TestInvokeAsync_SyncDelegate_ValueReturn()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
            }).Build();
            
            var result = await container.InvokeDelegateUsingReflectionAsync((string a) => a + " world");
            
            Assert.That(result, Is.EqualTo("hello world"));
        }
        
        [Test]
        public async Task TestInvokeAsync_SyncDelegate_VoidReturn()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("5");
            }).Build();

            string? result = null;
            await container.InvokeDelegateUsingReflectionAsync((string a) => result = a);
            
            Assert.That(result, Is.EqualTo("5"));
        }
        
        [Test]
        public async Task TestInvokeAsync_CancellationToken_DisposesProperly()
        {
            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("5");
            }).Build();

            CancellationToken cancellationToken = CancellationToken.None;
            await container.InvokeDelegateUsingReflectionAsync((CancellationToken ct) => cancellationToken = ct);
            
            Assert.That(cancellationToken.IsCancellationRequested, Is.False);

            container.Dispose();
            
            Assert.That(cancellationToken.IsCancellationRequested, Is.True);
        }
    }
}
