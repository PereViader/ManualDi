using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ManualDi.Async.Tests;

public class TestDiContainerResolveNullable
{
    private interface IService;
    private sealed class Service : IService;

    private sealed class CustomTestException(string message) : Exception(message);

    private readonly struct CustomValue(int id) : IEquatable<CustomValue>
    {
        public int Id { get; } = id;

        public bool Equals(CustomValue other) => Id == other.Id;
        public override bool Equals(object? obj) => obj is CustomValue other && Equals(other);
        public override int GetHashCode() => Id;
    }

    private sealed class Consumer(Service? service, int? value)
    {
        public Service? Service { get; } = service;
        public int? Value { get; } = value;
    }

    [Test]
    public async Task TestResolveNullable_BoundAndUnboundReferenceType()
    {
        var service = new Service();
        var obj = new object();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<object>().FromInstance(obj);
        }).Build(CancellationToken.None);

        Assert.That(container.ResolveNullable<IService>(), Is.SameAs(service));
        Assert.That(container.ResolveNullable<object>(), Is.SameAs(obj));
        Assert.That(container.ResolveNullable<string>(), Is.Null);
        Assert.That(container.ResolveNullable<Service>(), Is.Null);
    }

    [Test]
    public async Task TestResolveNullableValue_BoundAndUnboundValueType()
    {
        var custom = new CustomValue(7);

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<int>().FromInstance(0);
            b.Bind<CustomValue>().FromInstance(custom);
        }).Build(CancellationToken.None);

        var resolvedInt = container.ResolveNullableValue<int>();
        Assert.That(resolvedInt.HasValue, Is.True);
        Assert.That(resolvedInt!.Value, Is.EqualTo(0));

        var resolvedCustom = container.ResolveNullableValue<CustomValue>();
        Assert.That(resolvedCustom.HasValue, Is.True);
        Assert.That(resolvedCustom!.Value, Is.EqualTo(custom));

        var missingLong = container.ResolveNullableValue<long>();
        Assert.That(missingLong.HasValue, Is.False);
        Assert.That(missingLong, Is.Null);
    }

    [Test]
    public async Task TestResolveNullableByType_BoundAndUnbound()
    {
        var service = new Service();
        var custom = new CustomValue(9);

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<IService, Service>().FromInstance(service);
            b.Bind<int>().FromInstance(0);
            b.Bind<CustomValue>().FromInstance(custom);
        }).Build(CancellationToken.None);

        Assert.That(container.ResolveNullable(typeof(IService)), Is.SameAs(service));
        Assert.That(container.ResolveNullable(typeof(int)), Is.EqualTo(0));
        Assert.That(container.ResolveNullable(typeof(CustomValue)), Is.EqualTo(custom));
        Assert.That(container.ResolveNullable(typeof(string)), Is.Null);
        Assert.That(container.ResolveNullable(typeof(long)), Is.Null);
    }

    [Test]
    public async Task TestResolveNullableAsync_Unbound_ReturnsNullWithoutThrowing()
    {
        await using var container = await new DiContainerBindings().Build(CancellationToken.None);

        var objTask1 = container.ResolveNullableAsync<object>();
        var objTask2 = container.ResolveNullableAsync<object>();
        Assert.That(objTask1, Is.SameAs(objTask2));
        Assert.That(await objTask1, Is.Null);

        var strTask1 = container.ResolveNullableAsync<string>();
        var strTask2 = container.ResolveNullableAsync<string>();
        Assert.That(strTask1, Is.SameAs(strTask2));
        Assert.That(await strTask1, Is.Null);

        Assert.That(await container.ResolveNullableAsync<Service>(), Is.Null);
        Assert.That(await container.ResolveNullableAsync<IService>(), Is.Null);
    }

    [Test]
    public async Task TestResolveNullableAsync_BoundNonObjectAndObject_ReturnsResolvedInstance()
    {
        var obj = new object();
        var service = new Service();
        var completedObjTask = Task.FromResult(obj);
        var completedServiceTask = Task.FromResult<IService>(service);
        var pendingTcs = new TaskCompletionSource<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<object>>().FromInstance(completedObjTask);
            b.Bind<Task<IService>>().FromInstance(completedServiceTask);
            b.Bind<Task<string>>().FromInstance(pendingTcs.Task);
            b.Bind<Task<Service>>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return Task.FromResult(service);
            });
        }).Build(CancellationToken.None);

        var resolvedObjTask = container.ResolveNullableAsync<object>();
        Assert.That(resolvedObjTask, Is.SameAs(completedObjTask));
        Assert.That(await resolvedObjTask, Is.SameAs(obj));

        var resolvedInterfaceTask = container.ResolveNullableAsync<IService>();
        Assert.That(resolvedInterfaceTask, Is.SameAs(completedServiceTask));
        Assert.That(await resolvedInterfaceTask, Is.SameAs(service));

        var resolvedStringTask = container.ResolveNullableAsync<string>();
        Assert.That(resolvedStringTask.IsCompleted, Is.False);
        pendingTcs.SetResult("hello");
        Assert.That(await resolvedStringTask, Is.EqualTo("hello"));

        Assert.That(await container.ResolveNullableAsync<Service>(), Is.SameAs(service));
    }

    [Test]
    public async Task TestResolveNullableAsync_BoundTaskReturningNull_ReturnsNull()
    {
        var nullTcs = new TaskCompletionSource<Service?>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<string>>().FromInstance(Task.FromResult<string>(null!));
            b.Bind<Task<Service?>>().FromInstance(nullTcs.Task);
        }).Build(CancellationToken.None);

        Assert.That(await container.ResolveNullableAsync<string>(), Is.Null);

        var pending = container.ResolveNullableAsync<Service>();
        nullTcs.SetResult(null);
        Assert.That(await pending, Is.Null);
    }

    [Test]
    public async Task TestResolveNullableAsync_BoundFaultedAndCanceledTasks_PropagateOriginalFailure()
    {
        var expectedEx = new CustomTestException("boom");
        var pendingFaultTcs = new TaskCompletionSource<Service>();
        var canceledTask = Task.FromCanceled<string>(new CancellationToken(canceled: true));

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<IService>>().FromInstance(Task.FromException<IService>(expectedEx));
            b.Bind<Task<Service>>().FromInstance(pendingFaultTcs.Task);
            b.Bind<Task<string>>().FromInstance(canceledTask);
        }).Build(CancellationToken.None);

        var thrownSync = Assert.ThrowsAsync<CustomTestException>(async () => await container.ResolveNullableAsync<IService>());
        Assert.That(thrownSync, Is.SameAs(expectedEx));

        var pendingTask = container.ResolveNullableAsync<Service>();
        pendingFaultTcs.SetException(expectedEx);
        var thrownAsync = Assert.ThrowsAsync<CustomTestException>(async () => await pendingTask);
        Assert.That(thrownAsync, Is.SameAs(expectedEx));

        Assert.ThrowsAsync<TaskCanceledException>(async () => await container.ResolveNullableAsync<string>());
    }

    [Test]
    public async Task TestResolveNullableValueAsync_Unbound_ReturnsNullWithoutThrowing()
    {
        await using var container = await new DiContainerBindings().Build(CancellationToken.None);

        var intTask1 = container.ResolveNullableValueAsync<int>();
        var intTask2 = container.ResolveNullableValueAsync<int>();
        Assert.That(intTask1, Is.SameAs(intTask2));

        var resolvedInt = await intTask1;
        Assert.That(resolvedInt.HasValue, Is.False);
        Assert.That(resolvedInt, Is.Null);

        var resolvedStruct = await container.ResolveNullableValueAsync<CustomValue>();
        Assert.That(resolvedStruct.HasValue, Is.False);
        Assert.That(resolvedStruct, Is.Null);
    }

    [Test]
    public async Task TestResolveNullableValueAsync_BoundCompletedAndPending_ReturnsValue()
    {
        var custom = new CustomValue(123);
        var pendingIntTcs = new TaskCompletionSource<int>();
        var pendingStructTcs = new TaskCompletionSource<CustomValue>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<int>>().FromInstance(Task.FromResult(0));
            b.Bind<Task<long>>().FromInstance(pendingIntTcs.Task.ContinueWith(t => (long)t.Result));
            b.Bind<Task<CustomValue>>().FromInstance(Task.FromResult(custom));
            b.Bind<Task<Guid>>().FromMethodAsync(async (_, _) =>
            {
                await Task.Yield();
                return pendingStructTcs.Task.ContinueWith(t => new Guid(t.Result.Id, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
            });
        }).Build(CancellationToken.None);

        var resolvedZero = await container.ResolveNullableValueAsync<int>();
        Assert.That(resolvedZero.HasValue, Is.True);
        Assert.That(resolvedZero!.Value, Is.EqualTo(0));

        var resolvedCustom = await container.ResolveNullableValueAsync<CustomValue>();
        Assert.That(resolvedCustom.HasValue, Is.True);
        Assert.That(resolvedCustom!.Value, Is.EqualTo(custom));

        var pendingLongTask = container.ResolveNullableValueAsync<long>();
        Assert.That(pendingLongTask.IsCompleted, Is.False);
        pendingIntTcs.SetResult(99);
        var resolvedLong = await pendingLongTask;
        Assert.That(resolvedLong.HasValue, Is.True);
        Assert.That(resolvedLong!.Value, Is.EqualTo(99L));

        var pendingGuidTask = container.ResolveNullableValueAsync<Guid>();
        pendingStructTcs.SetResult(new CustomValue(5));
        var resolvedGuid = await pendingGuidTask;
        Assert.That(resolvedGuid.HasValue, Is.True);
        Assert.That(resolvedGuid!.Value, Is.EqualTo(new Guid(5, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)));
    }

    [Test]
    public async Task TestResolveNullableValueAsync_BoundFaultedAndCanceledTasks_PropagateOriginalFailure()
    {
        var expectedEx = new CustomTestException("value boom");
        var pendingFaultTcs = new TaskCompletionSource<int>();
        var pendingCancelTcs = new TaskCompletionSource<long>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<short>>().FromInstance(Task.FromException<short>(expectedEx));
            b.Bind<Task<int>>().FromInstance(pendingFaultTcs.Task);
            b.Bind<Task<byte>>().FromInstance(Task.FromCanceled<byte>(new CancellationToken(canceled: true)));
            b.Bind<Task<long>>().FromInstance(pendingCancelTcs.Task);
        }).Build(CancellationToken.None);

        var thrownSync = Assert.ThrowsAsync<CustomTestException>(async () => await container.ResolveNullableValueAsync<short>());
        Assert.That(thrownSync, Is.SameAs(expectedEx));

        var pendingFaultTask = container.ResolveNullableValueAsync<int>();
        pendingFaultTcs.SetException(expectedEx);
        var thrownAsync = Assert.ThrowsAsync<CustomTestException>(async () => await pendingFaultTask);
        Assert.That(thrownAsync, Is.SameAs(expectedEx));

        Assert.ThrowsAsync<TaskCanceledException>(async () => await container.ResolveNullableValueAsync<byte>());

        var pendingCancelTask = container.ResolveNullableValueAsync<long>();
        pendingCancelTcs.SetCanceled();
        Assert.ThrowsAsync<TaskCanceledException>(async () => await pendingCancelTask);
    }

    [Test]
    public async Task TestResolveNullableAsyncByType_Unbound_ReturnsNullWithoutThrowing()
    {
        await using var container = await new DiContainerBindings().Build(CancellationToken.None);

        var objTask1 = container.ResolveNullableAsync(typeof(object));
        var objTask2 = container.ResolveNullableAsync(typeof(object));
        Assert.That(objTask1, Is.SameAs(objTask2));
        Assert.That(await objTask1, Is.Null);

        var strTask = container.ResolveNullableAsync(typeof(string));
        Assert.That(strTask, Is.SameAs(objTask1));
        Assert.That(await strTask, Is.Null);

        Assert.That(await container.ResolveNullableAsync(typeof(Service)), Is.Null);
        Assert.That(await container.ResolveNullableAsync(typeof(int)), Is.Null);
        Assert.That(await container.ResolveNullableAsync(typeof(CustomValue)), Is.Null);
    }

    [Test]
    public async Task TestResolveNullableAsyncByType_BoundCompletedAndPending_ReturnsResult()
    {
        var obj = new object();
        var service = new Service();
        var custom = new CustomValue(55);
        var boundObjTask = Task.FromResult(obj);
        var pendingServiceTcs = new TaskCompletionSource<Service>();
        var pendingIntTcs = new TaskCompletionSource<int>();
        var pendingNullTcs = new TaskCompletionSource<IService?>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<object>>().FromInstance(boundObjTask);
            b.Bind<Task<string>>().FromInstance(Task.FromResult("abc"));
            b.Bind<Task<Service>>().FromInstance(pendingServiceTcs.Task);
            b.Bind<Task<int>>().FromInstance(Task.FromResult(0));
            b.Bind<Task<long>>().FromInstance(pendingIntTcs.Task.ContinueWith(t => (long)t.Result));
            b.Bind<Task<CustomValue>>().FromInstance(Task.FromResult(custom));
            b.Bind<Task<int?>>().FromInstance(Task.FromResult<int?>(42));
            b.Bind<Task<IService?>>().FromInstance(pendingNullTcs.Task);
        }).Build(CancellationToken.None);

        var resolvedObjTask = container.ResolveNullableAsync(typeof(object));
        Assert.That(resolvedObjTask, Is.SameAs(boundObjTask));
        Assert.That(await resolvedObjTask, Is.SameAs(obj));

        Assert.That(await container.ResolveNullableAsync(typeof(string)), Is.EqualTo("abc"));
        Assert.That(await container.ResolveNullableAsync(typeof(int)), Is.EqualTo(0));
        Assert.That(await container.ResolveNullableAsync(typeof(CustomValue)), Is.EqualTo(custom));
        Assert.That(await container.ResolveNullableAsync(typeof(int?)), Is.EqualTo(42));

        var resolvedServiceTask = container.ResolveNullableAsync(typeof(Service));
        Assert.That(resolvedServiceTask.IsCompleted, Is.False);
        pendingServiceTcs.SetResult(service);
        Assert.That(await resolvedServiceTask, Is.SameAs(service));

        var resolvedLongTask = container.ResolveNullableAsync(typeof(long));
        pendingIntTcs.SetResult(77);
        Assert.That(await resolvedLongTask, Is.EqualTo(77L));

        var resolvedNullTask = container.ResolveNullableAsync(typeof(IService));
        pendingNullTcs.SetResult(null);
        Assert.That(await resolvedNullTask, Is.Null);
    }

    [Test]
    public async Task TestResolveNullableAsyncByType_BoundCompletedNullResult_ReturnsNull()
    {
        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<string>>().FromInstance(Task.FromResult<string>(null!));
            b.Bind<Task<int?>>().FromInstance(Task.FromResult<int?>(null));
        }).Build(CancellationToken.None);

        Assert.That(await container.ResolveNullableAsync(typeof(string)), Is.Null);
        Assert.That(await container.ResolveNullableAsync(typeof(int?)), Is.Null);
    }

    [Test]
    public async Task TestResolveNullableAsyncByType_BoundFaultedAndCanceledTasks_PropagateOriginalFailure()
    {
        var expectedEx = new CustomTestException("by-type boom");
        var pendingFaultTcs = new TaskCompletionSource<int>();
        var pendingCancelTcs = new TaskCompletionSource<string>();

        await using var container = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<Service>>().FromInstance(Task.FromException<Service>(expectedEx));
            b.Bind<Task<int>>().FromInstance(pendingFaultTcs.Task);
            b.Bind<Task<CustomValue>>().FromInstance(Task.FromCanceled<CustomValue>(new CancellationToken(canceled: true)));
            b.Bind<Task<string>>().FromInstance(pendingCancelTcs.Task);
        }).Build(CancellationToken.None);

        var thrownSync = Assert.ThrowsAsync<CustomTestException>(async () => await container.ResolveNullableAsync(typeof(Service)));
        Assert.That(thrownSync, Is.SameAs(expectedEx));

        var pendingFaultTask = container.ResolveNullableAsync(typeof(int));
        pendingFaultTcs.SetException(expectedEx);
        var thrownAsync = Assert.ThrowsAsync<CustomTestException>(async () => await pendingFaultTask);
        Assert.That(thrownAsync, Is.SameAs(expectedEx));

        Assert.ThrowsAsync<TaskCanceledException>(async () => await container.ResolveNullableAsync(typeof(CustomValue)));

        var pendingCancelTask = container.ResolveNullableAsync(typeof(string));
        pendingCancelTcs.SetCanceled();
        Assert.ThrowsAsync<TaskCanceledException>(async () => await pendingCancelTask);
    }

    [Test]
    public async Task TestResolveNullableAsyncByType_NullType_ThrowsArgumentNullException()
    {
        await using var container = await new DiContainerBindings().Build(CancellationToken.None);

        Assert.Throws<ArgumentNullException>(() => container.ResolveNullableAsync(null!));
    }

    [Test]
    public async Task TestResolveNullableAsync_ParentContainer_ResolvesOrReturnsNull()
    {
        var parentService = new Service();

        await using var parent = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<IService>>().FromInstance(Task.FromResult<IService>(parentService));
            b.Bind<Task<int>>().FromInstance(Task.FromResult(42));
        }).Build(CancellationToken.None);

        await using var child = await new DiContainerBindings()
            .WithParentContainer(parent)
            .Build(CancellationToken.None);

        Assert.That(await child.ResolveNullableAsync<IService>(), Is.SameAs(parentService));
        Assert.That(await child.ResolveNullableValueAsync<int>(), Is.EqualTo(42));
        Assert.That(await child.ResolveNullableAsync(typeof(IService)), Is.SameAs(parentService));
        Assert.That(await child.ResolveNullableAsync(typeof(int)), Is.EqualTo(42));

        Assert.That(await child.ResolveNullableAsync<string>(), Is.Null);
        Assert.That(await child.ResolveNullableValueAsync<long>(), Is.Null);
        Assert.That(await child.ResolveNullableAsync(typeof(string)), Is.Null);
    }

    [Test]
    public async Task TestResolveNullableAsync_DuringContainerBuild_WithFromMethodAsync()
    {
        var expected = new Service();

        await using var boundContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Task<Service>>().FromInstance(Task.FromResult(expected));
            b.Bind<Task<int>>().FromInstance(Task.FromResult(10));
            b.Bind<Consumer>()
                .FromMethodAsync(async (c, _) => new Consumer(
                    await c.ResolveNullableAsync<Service>(),
                    await c.ResolveNullableValueAsync<int>()))
                .DependsOn(d =>
                {
                    d.NullableConstructorDependency<Task<Service>>();
                    d.NullableConstructorDependency<Task<int>>();
                });
        }).Build(CancellationToken.None);

        var boundConsumer = boundContainer.Resolve<Consumer>();
        Assert.That(boundConsumer.Service, Is.SameAs(expected));
        Assert.That(boundConsumer.Value, Is.EqualTo(10));

        await using var unboundContainer = await new DiContainerBindings().Install(b =>
        {
            b.Bind<Consumer>()
                .FromMethodAsync(async (c, _) => new Consumer(
                    await c.ResolveNullableAsync<Service>(),
                    await c.ResolveNullableValueAsync<int>()))
                .DependsOn(d =>
                {
                    d.NullableConstructorDependency<Task<Service>>();
                    d.NullableConstructorDependency<Task<int>>();
                });
        }).Build(CancellationToken.None);

        var unboundConsumer = unboundContainer.Resolve<Consumer>();
        Assert.That(unboundConsumer.Service, Is.Null);
        Assert.That(unboundConsumer.Value, Is.Null);
    }
}
