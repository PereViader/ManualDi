using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests
{
    public class TestDiContainerInvokeExtensions
    {
        [Test]
        public async Task TestInvoke_ValueType_Throws()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
            }).Build(CancellationToken.None);
            
            Assert.Throws<InvalidOperationException>(() =>
            {
                container.InvokeDelegateUsingReflection((int a) => { });
            });
        }

        [Test]
        public async Task TestInvoke_NullableValueType_Throws()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
            }).Build(CancellationToken.None);
            
            Assert.Throws<InvalidOperationException>(() =>
            {
                container.InvokeDelegateUsingReflection((int? a) => { });
            });
        }

        [Test]
        public async Task TestInvoke_String_Resolved()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
            }).Build(CancellationToken.None);

            string? result = null;
            container.InvokeDelegateUsingReflection((string s) => result = s);
            
            Assert.That(result, Is.EqualTo("hello"));
        }

        [Test]
        public async Task TestInvoke_String_NotResolved_Throws()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
            }).Build(CancellationToken.None);
            
            Assert.Throws<InvalidOperationException>(() =>
            {
                container.InvokeDelegateUsingReflection((string s) => { });
            });
        }

        [Test]
        public async Task TestInvoke_NullableString_NotResolved_ReturnsNull()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
            }).Build(CancellationToken.None);
            
            string? result = "not null";
            container.InvokeDelegateUsingReflection((string? s) => result = s);
            
            Assert.That(result, Is.Null);
        }
        
        [Test]
        public async Task TestInvoke_Mixed()
        {
            var obj = new object();
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(obj);
            }).Build(CancellationToken.None);
            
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
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("5");
            }).Build(CancellationToken.None);
            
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
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
            }).Build(CancellationToken.None);
            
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
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("hello");
            }).Build(CancellationToken.None);
            
            var result = await container.InvokeDelegateUsingReflectionAsync((string a) => a + " world");
            
            Assert.That(result, Is.EqualTo("hello world"));
        }
        
        [Test]
        public async Task TestInvokeAsync_SyncDelegate_VoidReturn()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("5");
            }).Build(CancellationToken.None);

            string? result = null;
            await container.InvokeDelegateUsingReflectionAsync((string a) => result = a);
            
            Assert.That(result, Is.EqualTo("5"));
        }
        
        [Test]
        public async Task TestInvoke_CancellationToken_DisposesProperly()
        {
            var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<string>().FromInstance("5");
            }).Build(CancellationToken.None);

            CancellationToken cancellationToken = CancellationToken.None;
            await container.InvokeDelegateUsingReflectionAsync((CancellationToken ct) => cancellationToken = ct);
            
            Assert.That(cancellationToken.IsCancellationRequested, Is.False);

            await container.DisposeAsync();
            
            Assert.That(cancellationToken.IsCancellationRequested, Is.True);
        }
    }
}
