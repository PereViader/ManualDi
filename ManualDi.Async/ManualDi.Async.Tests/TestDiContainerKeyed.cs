using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CSharp;
using NSubstitute;
using NUnit.Framework;

namespace ManualDi.Async.Tests
{
    public class TestDiContainerKeyed
    {
        public struct PrimaryKey { }
        public struct SecondaryKey { }

        public interface IStorage
        {
            string Name { get; }
        }

        [ManualDi]
        public class SqlStorage : IStorage
        {
            public string Name => "Sql";
        }

        [ManualDi]
        public class CloudStorage : IStorage
        {
            public string Name => "Cloud";
        }

        public interface IOrderedStorage : IAsyncDisposable
        {
            string Name { get; }
            bool IsInitialized { get; }
        }

        public sealed class LifecycleLog
        {
            public List<string> Events { get; } = [];
        }

        [ManualDi]
        public class OrderedSqlStorage(LifecycleLog log) : IOrderedStorage
        {
            public string Name => "Sql";
            public bool IsInitialized { get; private set; }

            public async Task InitializeAsync(CancellationToken ct)
            {
                await Task.Yield();
                IsInitialized = true;
                log.Events.Add("Sql.Init");
            }

            public ValueTask DisposeAsync()
            {
                log.Events.Add("Sql.Dispose");
                return ValueTask.CompletedTask;
            }
        }

        public sealed class ConfigurableStorage : IStorage
        {
            public string Name { get; }

            public ConfigurableStorage(string name)
            {
                Name = name;
            }
        }

        public sealed class LifecycleTrackingStorage : IStorage, IAsyncDisposable
        {
            public string Name { get; }
            public int InjectCount { get; set; }
            public int InitializeCount { get; set; }
            public int DisposeCount { get; private set; }

            public LifecycleTrackingStorage(string name)
            {
                Name = name;
            }

            public ValueTask DisposeAsync()
            {
                DisposeCount++;
                return ValueTask.CompletedTask;
            }
        }

        [ManualDi]
        public class OrderedCloudStorage(LifecycleLog log) : IOrderedStorage
        {
            public string Name => "Cloud";
            public bool IsInitialized { get; private set; }

            public async Task InitializeAsync(CancellationToken ct)
            {
                await Task.Yield();
                IsInitialized = true;
                log.Events.Add("Cloud.Init");
            }

            public ValueTask DisposeAsync()
            {
                log.Events.Add("Cloud.Dispose");
                return ValueTask.CompletedTask;
            }
        }

        public sealed class OrderedStorage : IStorage
        {
            public string Name { get; }
            public bool IsInjected { get; set; }
            public bool IsInitialized { get; set; }

            public OrderedStorage(string name)
            {
                Name = name;
            }
        }

        public sealed class OrderedKeyedConsumer
        {
            public IStorage Primary { get; }
            public IStorage Secondary { get; }
            public bool DependenciesInjectedBeforeConsumerInject { get; set; }
            public bool DependenciesInitializedBeforeConsumerInit { get; set; }

            public OrderedKeyedConsumer(IStorage primary, IStorage secondary)
            {
                Primary = primary;
                Secondary = secondary;
            }
        }

        public sealed class SubContainerConsumer
        {
            public IStorage Secondary { get; }
            public bool WasDependencyInjectedBeforeConsumerInject { get; set; }
            public bool WasDependencyInitializedBeforeConsumerInit { get; set; }

            public SubContainerConsumer(IStorage secondary)
            {
                Secondary = secondary;
            }
        }

        [ManualDi]
        public class LoggedConfigurableStorage(string name, LifecycleLog log) : IOrderedStorage
        {
            public string Name => name;
            public bool IsInitialized { get; private set; }

            public async Task InitializeAsync(CancellationToken ct)
            {
                await Task.Yield();
                IsInitialized = true;
                log.Events.Add($"{name}.Init");
            }

            public ValueTask DisposeAsync()
            {
                log.Events.Add($"{name}.Dispose");
                return ValueTask.CompletedTask;
            }
        }

        [ManualDi]
        public class KeyedCtorConsumer(
            [Keyed(typeof(SecondaryKey))] IOrderedStorage storage,
            LifecycleLog log) : IAsyncDisposable
        {
            public IOrderedStorage Storage => storage;
            public bool StorageInitializedBeforeConsumerInit { get; private set; }

            public Task InitializeAsync(CancellationToken ct)
            {
                StorageInitializedBeforeConsumerInit = storage.IsInitialized;
                log.Events.Add("Consumer.Init");
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                log.Events.Add("Consumer.Dispose");
                return ValueTask.CompletedTask;
            }
        }

        [ManualDi]
        public class PrimaryDependsOnConsumerStorage(KeyedCtorConsumer consumer, LifecycleLog log) : IOrderedStorage
        {
            public KeyedCtorConsumer Consumer => consumer;
            public string Name => "Primary";
            public bool IsInitialized { get; private set; }

            public Task InitializeAsync(CancellationToken ct)
            {
                IsInitialized = true;
                log.Events.Add("Primary.Init");
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                log.Events.Add("Primary.Dispose");
                return ValueTask.CompletedTask;
            }
        }

        [ManualDi]
        public class KeyedNullableCtorConsumer([Keyed(typeof(SecondaryKey))] IOrderedStorage? storage)
        {
            public IOrderedStorage? Storage => storage;
            public bool StorageInitializedBeforeConsumerInit { get; private set; }

            public Task InitializeAsync(CancellationToken ct)
            {
                StorageInitializedBeforeConsumerInit = storage?.IsInitialized ?? false;
                return Task.CompletedTask;
            }
        }

        [ManualDi]
        public class PrimaryDependsOnNullableConsumerStorage(KeyedNullableCtorConsumer consumer) : IOrderedStorage
        {
            public KeyedNullableCtorConsumer Consumer => consumer;
            public string Name => "Primary";
            public bool IsInitialized => true;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        [ManualDi]
        public class KeyedInjectConsumer
        {
            public IOrderedStorage? Storage { get; private set; }
            public bool StorageInitializedBeforeConsumerInit { get; private set; }

            public void Inject([Keyed(typeof(SecondaryKey))] IOrderedStorage storage)
            {
                Storage = storage;
            }

            public Task InitializeAsync(CancellationToken ct)
            {
                StorageInitializedBeforeConsumerInit = Storage?.IsInitialized ?? false;
                return Task.CompletedTask;
            }
        }

        [ManualDi]
        public class CyclicKeyedInjectConsumer
        {
            public IOrderedStorage? Storage { get; private set; }

            public void Inject([CyclicDependency, Keyed(typeof(SecondaryKey))] IOrderedStorage storage)
            {
                Storage = storage;
            }
        }

        private class ManualKeyedConsumer
        {
            public ManualKeyedConsumer(IStorage storage) { }
        }

        [ManualDi]
        public class GeneratedKeyedConsumer
        {
            public string Value { get; }

            public GeneratedKeyedConsumer([Keyed(typeof(PrimaryKey))] string value)
            {
                Value = value;
            }
        }

        [ManualDiInjectable]
        public class InjectableKeyedRefTarget
        {
            public IStorage? Storage { get; private set; }

            public void Inject([Keyed(typeof(PrimaryKey))] IStorage storage)
            {
                Storage = storage;
            }
        }

        [ManualDi]
        public class SecondaryDependsOnCyclicConsumerStorage(CyclicKeyedInjectConsumer consumer) : IOrderedStorage
        {
            public CyclicKeyedInjectConsumer Consumer => consumer;
            public string Name => "SecondaryCyclic";
            public bool IsInitialized => true;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        [ManualDi]
        public class CyclicNullableKeyedInjectConsumer
        {
            public IOrderedStorage? Storage { get; private set; }

            public void Inject([CyclicDependency, Keyed(typeof(SecondaryKey))] IOrderedStorage? storage)
            {
                Storage = storage;
            }
        }

        [ManualDi]
        public class PrimaryDependsOnCyclicNullableConsumerStorage(CyclicNullableKeyedInjectConsumer consumer) : IOrderedStorage
        {
            public CyclicNullableKeyedInjectConsumer Consumer => consumer;
            public string Name => "PrimaryCyclicNullable";
            public bool IsInitialized => true;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        [ManualDi]
        public class KeyedRequiredConsumer
        {
            [Keyed(typeof(SecondaryKey))]
            public required IOrderedStorage RequiredProp { get; init; }

            [Keyed(typeof(PrimaryKey))]
            public required IOrderedStorage? RequiredOptionalField;

            public bool RequiredPropInitializedBeforeConsumerInit { get; private set; }
            public bool RequiredOptionalInitializedBeforeConsumerInit { get; private set; }

            public Task InitializeAsync(CancellationToken ct)
            {
                RequiredPropInitializedBeforeConsumerInit = RequiredProp.IsInitialized;
                RequiredOptionalInitializedBeforeConsumerInit = RequiredOptionalField?.IsInitialized ?? false;
                return Task.CompletedTask;
            }
        }

        [ManualDi]
        public class KeyedMixedConsumer(
            [Keyed(typeof(SecondaryKey))] IOrderedStorage storage,
            [Keyed(typeof(SecondaryKey))] string label)
        {
            public IOrderedStorage Storage => storage;
            public string Label => label;
            public bool StorageInitializedBeforeConsumerInit { get; private set; }

            public Task InitializeAsync(CancellationToken ct)
            {
                StorageInitializedBeforeConsumerInit = storage.IsInitialized;
                return Task.CompletedTask;
            }
        }

        [ManualDi]
        public abstract class KeyedInjectBase
        {
            public IOrderedStorage? Storage { get; private set; }
            public bool StorageInitializedBeforeConsumerInit { get; private set; }

            public void Inject([Keyed(typeof(SecondaryKey))] IOrderedStorage storage)
            {
                Storage = storage;
            }

            public Task InitializeAsync(CancellationToken ct)
            {
                StorageInitializedBeforeConsumerInit = Storage?.IsInitialized ?? false;
                return Task.CompletedTask;
            }
        }

        [ManualDi]
        public class KeyedInjectDerived : KeyedInjectBase
        {
        }

        [ManualDi]
        public sealed class KeyedStorageConsumer
        {
            public IStorage Primary { get; }
            public IStorage Secondary { get; }

            public KeyedStorageConsumer(
                [Keyed(typeof(PrimaryKey))] IStorage primary,
                [Keyed(typeof(SecondaryKey))] IStorage secondary)
            {
                Primary = primary;
                Secondary = secondary;
            }
        }

        public sealed class ChainedStorage
        {
            public string Name { get; }
            public ChainedStorage? Next { get; }

            public ChainedStorage(string name, ChainedStorage? next = null)
            {
                Name = name;
                Next = next;
            }
        }

        private sealed class PlaceholderA { }
        private sealed class PlaceholderB { }

        [Test]
        public async Task TestBindKeyed_ResolvesCorrectInstances()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, CloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var primary = container.ResolveKeyed<IStorage, PrimaryKey>();
            var secondary = container.ResolveKeyed<IStorage, SecondaryKey>();

            Assert.That(primary, Is.TypeOf<SqlStorage>());
            Assert.That(primary.Name, Is.EqualTo("Sql"));

            Assert.That(secondary, Is.TypeOf<CloudStorage>());
            Assert.That(secondary.Name, Is.EqualTo("Cloud"));
        }

        [Test]
        public async Task TestBindKeyed_SingleLifecycleShared()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var instance1 = container.ResolveKeyed<IStorage, PrimaryKey>();
            var instance2 = container.ResolveKeyed<IStorage, PrimaryKey>();

            Assert.That(instance1, Is.SameAs(instance2));
            Assert.That(container.WouldResolve<IStorage>(), Is.False);
            Assert.Throws<InvalidOperationException>(() => container.Resolve<IStorage>());
        }

        [Test]
        public async Task TestResolveKeyed_ReferenceType_ThrowsWhenNotBound()
        {
            await using var container = await new DiContainerBindings().Build(CancellationToken.None);

            var ex = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, PrimaryKey>());

            Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into null"));
        }

        [Test]
        public async Task TestResolveKeyed_ThrowsWhenDifferentKeyBound()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var refEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, SecondaryKey>());
            Assert.That(refEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, SecondaryKey>).FullName} injected into null"));
        }

        [Test]
        public async Task TestResolveKeyed_ThrowsWhenOnlyUnkeyedBound()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, SqlStorage>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var refEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, PrimaryKey>());
            Assert.That(refEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into null"));
        }

        [Test]
        public void TestResolveKeyed_NestedResolutionFailure_IncludesInjectedIntoType()
        {
            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await new DiContainerBindings().Install(b =>
                {
                    b.Bind<ManualKeyedConsumer>().FromMethod(c => new ManualKeyedConsumer(c.ResolveKeyed<IStorage, PrimaryKey>()));
                }).Build(CancellationToken.None);
            });

            Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into {typeof(ManualKeyedConsumer).FullName}"));
        }

        [Test]
        public async Task TestResolveKeyed_SourceGeneratedConstructor_ResolvesAndThrowsWhenMissing()
        {
            await using var boundContainer = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<string, PrimaryKey>().FromInstance("123");
                b.Bind<GeneratedKeyedConsumer>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            Assert.That(boundContainer.Resolve<GeneratedKeyedConsumer>().Value, Is.EqualTo("123"));

            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await new DiContainerBindings().Install(b =>
                {
                    b.BindKeyed<string, SecondaryKey>().FromInstance("456");
                    b.Bind<GeneratedKeyedConsumer>().Default().FromConstructor();
                }).Build(CancellationToken.None);
            });

            Assert.That(ex!.Message, Is.EqualTo($"Type {typeof(Keyed<string, PrimaryKey>).FullName} injected into {typeof(GeneratedKeyedConsumer).FullName} is not registered."));
        }

        [Test]
        public async Task TestResolveKeyed_ManualDiInjector_ResolvesAndThrowsWhenNotBound()
        {
            await using var boundContainer = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var boundTarget = new InjectableKeyedRefTarget();
            ManualDiInjector.Inject(boundTarget, boundContainer);
            Assert.That(boundTarget.Storage, Is.TypeOf<SqlStorage>());

            await using var emptyContainer = await new DiContainerBindings().Build(CancellationToken.None);

            var refTarget = new InjectableKeyedRefTarget();
            var refEx = Assert.Throws<InvalidOperationException>(() => ManualDiInjector.Inject(refTarget, emptyContainer));
            Assert.That(refEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into null"));
        }

        [Test]
        public async Task TestResolveKeyed_ParentContainer_ResolvesAndThrowsWhenMissing()
        {
            await using var parentContainer = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            await using var childContainer = await new DiContainerBindings()
                .WithParentContainer(parentContainer)
                .Build(CancellationToken.None);

            Assert.That(childContainer.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<SqlStorage>());

            Assert.Throws<InvalidOperationException>(() => childContainer.ResolveKeyed<IStorage, SecondaryKey>());
        }

        [Test]
        public async Task TestResolveKeyedNullable_ReturnsNullWhenNotBound()
        {
            await using var container = await new DiContainerBindings().Build(CancellationToken.None);

            var result = container.ResolveKeyedNullable<IStorage, PrimaryKey>();

            Assert.That(result, Is.Null);
        }

        [Test]
        public async Task TestKeyedConstructorDependency_OrdersInitializationAndDisposalWhenConsumerBoundFirst()
        {
            var log = new LifecycleLog();

            var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<KeyedCtorConsumer>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedCtorConsumer>();
            Assert.That(consumer.Storage, Is.TypeOf<OrderedCloudStorage>());
            Assert.That(consumer.StorageInitializedBeforeConsumerInit, Is.True);

            await container.DisposeAsync();

            Assert.That(log.Events.IndexOf("Cloud.Init"), Is.LessThan(log.Events.IndexOf("Consumer.Init")));
            Assert.That(log.Events.IndexOf("Consumer.Dispose"), Is.LessThan(log.Events.IndexOf("Cloud.Dispose")));
        }

        [Test]
        public async Task TestKeyedConstructorDependency_DoesNotFalseCycleWithFirstKeyedBinding()
        {
            var log = new LifecycleLog();

            var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.BindKeyed<IOrderedStorage, PrimaryDependsOnConsumerStorage, PrimaryKey>().Default().FromConstructor();
                b.Bind<KeyedCtorConsumer>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedCtorConsumer>();
            var primary = container.ResolveKeyed<IOrderedStorage, PrimaryKey>() as PrimaryDependsOnConsumerStorage;

            Assert.That(consumer.Storage, Is.TypeOf<OrderedCloudStorage>());
            Assert.That(consumer.StorageInitializedBeforeConsumerInit, Is.True);
            Assert.That(primary, Is.Not.Null);
            Assert.That(primary!.Consumer, Is.SameAs(consumer));

            await container.DisposeAsync();

            Assert.That(log.Events, Is.EqualTo(new[]
            {
                "Cloud.Init",
                "Consumer.Init",
                "Primary.Init",
                "Primary.Dispose",
                "Consumer.Dispose",
                "Cloud.Dispose"
            }));
        }

        [Test]
        public void TestKeyedConstructorDependency_ThrowsWhenRequestedKeyNotRegisteredEvenIfOtherKeyBound()
        {
            var log = new LifecycleLog();
            bool sqlFactoryInvoked = false;

            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await new DiContainerBindings().Install(b =>
                {
                    b.Bind<LifecycleLog>().FromInstance(log);
                    b.Bind<KeyedCtorConsumer>().Default().FromConstructor();
                    b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>()
                        .Default()
                        .FromMethod(c =>
                        {
                            sqlFactoryInvoked = true;
                            return new OrderedSqlStorage(c.Resolve<LifecycleLog>());
                        });
                }).Build(CancellationToken.None);
            });

            Assert.That(ex!.Message, Does.Contain("is not registered"));
            Assert.That(ex.Message, Does.Contain(nameof(SecondaryKey)));
            Assert.That(sqlFactoryInvoked, Is.False);
        }

        [Test]
        public async Task TestKeyedNullableConstructorDependency_ResolvesNullWhenUnboundAndDoesNotFalseCycleWithOtherKey()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IOrderedStorage, PrimaryDependsOnNullableConsumerStorage, PrimaryKey>().Default().FromConstructor();
                b.Bind<KeyedNullableCtorConsumer>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedNullableCtorConsumer>();
            Assert.That(consumer.Storage, Is.Null);
        }

        [Test]
        public async Task TestKeyedNullableConstructorDependency_OrdersInitializationWhenBound()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<KeyedNullableCtorConsumer>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedNullableCtorConsumer>();
            Assert.That(consumer.Storage, Is.TypeOf<OrderedCloudStorage>());
            Assert.That(consumer.StorageInitializedBeforeConsumerInit, Is.True);
        }

        [Test]
        public async Task TestKeyedInjectMethodDependency_OrdersInitializationWhenConsumerBoundFirst()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<KeyedInjectConsumer>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedInjectConsumer>();
            Assert.That(consumer.Storage, Is.TypeOf<OrderedCloudStorage>());
            Assert.That(consumer.StorageInitializedBeforeConsumerInit, Is.True);
        }

        [Test]
        public async Task TestKeyedInjectMethodDependency_CyclicDependencyBreaksCycle()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.Bind<CyclicKeyedInjectConsumer>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, SecondaryDependsOnCyclicConsumerStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<CyclicKeyedInjectConsumer>();
            var secondary = container.ResolveKeyed<IOrderedStorage, SecondaryKey>();
            Assert.That(consumer.Storage, Is.SameAs(secondary));
        }

        [Test]
        public void TestKeyedInjectMethodDependency_CyclicRequiredThrowsWhenRequestedKeyNotRegistered()
        {
            var log = new LifecycleLog();

            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await new DiContainerBindings().Install(b =>
                {
                    b.Bind<LifecycleLog>().FromInstance(log);
                    b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                    b.Bind<CyclicKeyedInjectConsumer>().Default().FromConstructor();
                }).Build(CancellationToken.None);
            });

            Assert.That(ex!.Message, Does.Contain("is not registered"));
            Assert.That(ex.Message, Does.Contain(nameof(SecondaryKey)));
        }

        [Test]
        public async Task TestKeyedInjectMethodDependency_CyclicNullableResolvesNullWithoutFalseCycle()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IOrderedStorage, PrimaryDependsOnCyclicNullableConsumerStorage, PrimaryKey>().Default().FromConstructor();
                b.Bind<CyclicNullableKeyedInjectConsumer>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<CyclicNullableKeyedInjectConsumer>();
            Assert.That(consumer.Storage, Is.Null);
        }

        [Test]
        public async Task TestKeyedRequiredMembers_OrdersInitializationWhenConsumerBoundFirst()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<KeyedRequiredConsumer>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedRequiredConsumer>();
            Assert.That(consumer.RequiredProp, Is.TypeOf<OrderedCloudStorage>());
            Assert.That(consumer.RequiredOptionalField, Is.TypeOf<OrderedSqlStorage>());
            Assert.That(consumer.RequiredPropInitializedBeforeConsumerInit, Is.True);
            Assert.That(consumer.RequiredOptionalInitializedBeforeConsumerInit, Is.True);
        }

        [Test]
        public async Task TestKeyedRequiredMembers_NullableOptionalResolvesNullWhenUnbound()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<KeyedRequiredConsumer>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedRequiredConsumer>();
            Assert.That(consumer.RequiredProp, Is.TypeOf<OrderedCloudStorage>());
            Assert.That(consumer.RequiredPropInitializedBeforeConsumerInit, Is.True);
            Assert.That(consumer.RequiredOptionalField, Is.Null);
        }

        [Test]
        public async Task TestBindKeyed_SameConcreteTypeWithMultipleKeys_ResolvesDistinctInstancesAndOrdersCorrectly()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<KeyedMixedConsumer>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, LoggedConfigurableStorage, PrimaryKey>()
                    .Default()
                    .FromMethod(c => new LoggedConfigurableStorage("primary", c.Resolve<LifecycleLog>()));
                b.BindKeyed<IOrderedStorage, LoggedConfigurableStorage, SecondaryKey>()
                    .Default()
                    .FromMethod(c => new LoggedConfigurableStorage("secondary", c.Resolve<LifecycleLog>()));
                b.BindKeyed<string, PrimaryKey>().FromInstance("primary-str");
                b.BindKeyed<string, SecondaryKey>().FromInstance("secondary-str");
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedMixedConsumer>();
            Assert.That(consumer.Storage.Name, Is.EqualTo("secondary"));
            Assert.That(consumer.Label, Is.EqualTo("secondary-str"));
            Assert.That(consumer.StorageInitializedBeforeConsumerInit, Is.True);
            Assert.That(container.ResolveKeyed<IOrderedStorage, PrimaryKey>().Name, Is.EqualTo("primary"));
            Assert.That(container.ResolveKeyed<string, PrimaryKey>(), Is.EqualTo("primary-str"));
        }

        [Test]
        public async Task TestBindKeyed_TwoTypeParamOverload_OrdersCorrectly()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<KeyedCtorConsumer>().Default().FromConstructor();
                b.BindKeyed<OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedCtorConsumer>();
            Assert.That(consumer.StorageInitializedBeforeConsumerInit, Is.True);
            Assert.That(container.ResolveKeyed<OrderedSqlStorage, PrimaryKey>(), Is.Not.Null);
        }

        [Test]
        public async Task TestKeyedSubContainer_PropagatesKeyedDependencyToParentContainer()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.BindSubContainer<KeyedCtorConsumer>(sub =>
                {
                    sub.Bind<KeyedCtorConsumer>().Default().FromConstructor();
                    sub.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                });
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedCtorConsumer>();
            Assert.That(consumer.Storage, Is.TypeOf<OrderedCloudStorage>());
            Assert.That(consumer.StorageInitializedBeforeConsumerInit, Is.True);
        }

        [Test]
        public void TestDependencyExtractor_PropagatesKeyedConstructorDependencyToParent()
        {
            var dependencies = new DiContainerBindings()
                .Install(b =>
                {
                    b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                    b.Bind<KeyedCtorConsumer>().Default().FromConstructor();
                })
                .GatherDependencies();

            var dependencyResolver = Substitute.For<IDependencyResolver>();
            dependencies.Invoke(dependencyResolver);

            dependencyResolver.Received(1).ConstructorDependency<Keyed<IOrderedStorage, SecondaryKey>>();
            dependencyResolver.DidNotReceive().ConstructorDependency<IOrderedStorage>();
        }

        [Test]
        public async Task TestKeyedWithParentContainer_ResolvesFromParent()
        {
            var log = new LifecycleLog();

            await using var parentContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            await using var childContainer = await new DiContainerBindings()
                .WithParentContainer(parentContainer)
                .Install(b =>
                {
                    b.Bind<KeyedCtorConsumer>().Default().FromConstructor();
                })
                .Build(CancellationToken.None);

            var consumer = childContainer.Resolve<KeyedCtorConsumer>();
            Assert.That(consumer.Storage, Is.TypeOf<OrderedCloudStorage>());
            Assert.That(consumer.StorageInitializedBeforeConsumerInit, Is.True);
        }

        [Test]
        public async Task TestKeyedInheritedInject_PreservesKeyedDependsOn()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<KeyedInjectDerived>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedInjectDerived>();
            Assert.That(consumer.Storage, Is.TypeOf<OrderedCloudStorage>());
            Assert.That(consumer.StorageInitializedBeforeConsumerInit, Is.True);
        }

        [Test]
        public void TestKeyedDependency_GeneratorEmitsKeyedInDependsOn_NoDiagnostics()
        {
            const string code = """
                using ManualDi.Async;

                namespace TestNs
                {
                    public class Keyed<T, K> { }
                    public struct KeyA { }
                    public struct KeyB { }
                    public interface IDep { }

                    [ManualDi]
                    public class AllKeyedVariants
                    {
                        [Keyed(typeof(KeyA))]
                        public required IDep RequiredProp { get; init; }

                        [Keyed(typeof(KeyB))]
                        public required IDep? NullableRequiredField;

                        public AllKeyedVariants(
                            [Keyed(typeof(KeyA))] IDep ctorReq,
                            [Keyed(typeof(KeyB))] IDep? ctorOpt,
                            [CyclicDependency, Keyed(typeof(KeyA))] IDep ctorCyclicReq,
                            [CyclicDependency, Keyed(typeof(KeyB))] IDep? ctorCyclicOpt)
                        {
                        }

                        public void Inject(
                            [Keyed(typeof(KeyA))] IDep injectReq,
                            [Keyed(typeof(KeyB))] IDep? injectOpt,
                            [CyclicDependency, Keyed(typeof(KeyA))] IDep injectCyclicReq,
                            [CyclicDependency, Keyed(typeof(KeyB))] IDep? injectCyclicOpt)
                        {
                        }
                    }
                }
                """;

            var (generated, diagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.Preview);
            Assert.That(diagnostics, Is.Empty);

            var generatedFile = generated.Single();
            Assert.That(generatedFile, Does.Contain("d.ConstructorDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyA>>();"));
            Assert.That(generatedFile, Does.Contain("d.NullableConstructorDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyB>>();"));
            Assert.That(generatedFile, Does.Contain("d.InjectionDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyA>>();"));
            Assert.That(generatedFile, Does.Contain("d.NullableInjectionDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyB>>();"));
            Assert.That(generatedFile, Does.Not.Contain("Dependency<global::TestNs.IDep>();"));
        }

        [Test]
        public async Task TestBindKeyed_TwoArg_SameConcreteFromConstructorMultipleKeys_ResolvesDistinctInstances()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<SqlStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var primary = container.ResolveKeyed<SqlStorage, PrimaryKey>();
            var secondary = container.ResolveKeyed<SqlStorage, SecondaryKey>();

            Assert.That(primary, Is.Not.Null);
            Assert.That(secondary, Is.Not.Null);
            Assert.That(primary, Is.Not.SameAs(secondary));
            Assert.That(container.ResolveKeyed<SqlStorage, PrimaryKey>(), Is.SameAs(primary));
            Assert.That(container.ResolveKeyed<SqlStorage, SecondaryKey>(), Is.SameAs(secondary));
        }

        [Test]
        public async Task TestBindKeyed_TwoArg_SameConcreteMultipleKeys_ResolvesDistinctInstances()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Primary"));
                b.BindKeyed<ConfigurableStorage, SecondaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Secondary"));
            }).Build(CancellationToken.None);

            var primary1 = container.ResolveKeyed<ConfigurableStorage, PrimaryKey>();
            var primary2 = container.ResolveKeyed<ConfigurableStorage, PrimaryKey>();
            var secondary1 = container.ResolveKeyed<ConfigurableStorage, SecondaryKey>();
            var secondary2 = container.ResolveKeyed<ConfigurableStorage, SecondaryKey>();
            var all = container.ResolveAll<ConfigurableStorage>();

            Assert.That(primary1.Name, Is.EqualTo("Primary"));
            Assert.That(secondary1.Name, Is.EqualTo("Secondary"));
            Assert.That(primary1, Is.SameAs(primary2));
            Assert.That(secondary1, Is.SameAs(secondary2));
            Assert.That(primary1, Is.Not.SameAs(secondary1));
            Assert.That(all, Is.Empty);
        }

        [Test]
        public async Task TestBindKeyed_ThreeArg_SameConcreteMultipleKeys_ResolvesDistinctInstances()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Primary"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Secondary"));
            }).Build(CancellationToken.None);

            var primary1 = container.ResolveKeyed<IStorage, PrimaryKey>();
            var primary2 = container.ResolveKeyed<IStorage, PrimaryKey>();
            var secondary1 = container.ResolveKeyed<IStorage, SecondaryKey>();
            var secondary2 = container.ResolveKeyed<IStorage, SecondaryKey>();
            var allByApparent = container.ResolveAll<IStorage>();
            var allByConcrete = container.ResolveAll<ConfigurableStorage>();

            Assert.That(primary1.Name, Is.EqualTo("Primary"));
            Assert.That(secondary1.Name, Is.EqualTo("Secondary"));
            Assert.That(primary1, Is.SameAs(primary2));
            Assert.That(secondary1, Is.SameAs(secondary2));
            Assert.That(primary1, Is.Not.SameAs(secondary1));
            Assert.That(allByApparent, Is.Empty);
            Assert.That(allByConcrete, Is.Empty);
        }

        [Test]
        public async Task TestBindKeyed_FromInstance_SameTypeMultipleKeys_ResolvesCorrectValues()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<string, PrimaryKey>().FromInstance("Alpha");
                b.BindKeyed<string, SecondaryKey>().FromInstance("Beta");
            }).Build(CancellationToken.None);

            Assert.That(container.ResolveKeyed<string, PrimaryKey>(), Is.EqualTo("Alpha"));
            Assert.That(container.ResolveKeyed<string, SecondaryKey>(), Is.EqualTo("Beta"));
        }

        [Test]
        public async Task TestBindKeyed_MixedWithNonKeyed_ResolvesAllAndKeyed()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, CloudStorage>().Default().FromConstructor();
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Primary"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Secondary"));
                b.Bind<KeyedStorageConsumer>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedStorageConsumer>();
            var direct = container.Resolve<IStorage>();
            var primary = container.ResolveKeyed<IStorage, PrimaryKey>();
            var secondary = container.ResolveKeyed<IStorage, SecondaryKey>();
            var all = container.ResolveAll<IStorage>();

            Assert.That(consumer.Primary.Name, Is.EqualTo("Primary"));
            Assert.That(consumer.Secondary.Name, Is.EqualTo("Secondary"));
            Assert.That(direct, Is.TypeOf<CloudStorage>());
            Assert.That(primary.Name, Is.EqualTo("Primary"));
            Assert.That(secondary.Name, Is.EqualTo("Secondary"));
            Assert.That(all, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task TestBindKeyed_LifecycleInvokedOnceAndDisposedOnce()
        {
            int createCountA = 0;
            int createCountB = 0;
            LifecycleTrackingStorage instanceA;
            LifecycleTrackingStorage instanceB;

            var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, LifecycleTrackingStorage, PrimaryKey>()
                    .FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        createCountA++;
                        return new LifecycleTrackingStorage("Primary");
                    })
                    .Inject((o, _) => ((LifecycleTrackingStorage)o).InjectCount++)
                    .InitializeAsync(async (o, _) =>
                    {
                        await Task.Yield();
                        ((LifecycleTrackingStorage)o).InitializeCount++;
                    });

                b.BindKeyed<IStorage, LifecycleTrackingStorage, SecondaryKey>()
                    .FromMethod(_ =>
                    {
                        createCountB++;
                        return new LifecycleTrackingStorage("Secondary");
                    })
                    .Inject((o, _) => ((LifecycleTrackingStorage)o).InjectCount++)
                    .Initialize(o => ((LifecycleTrackingStorage)o).InitializeCount++)
                    .SkipDisposable();
            }).Build(CancellationToken.None);

            instanceA = (LifecycleTrackingStorage)container.ResolveKeyed<IStorage, PrimaryKey>();
            instanceB = (LifecycleTrackingStorage)container.ResolveKeyed<IStorage, SecondaryKey>();

            Assert.That(createCountA, Is.EqualTo(1));
            Assert.That(createCountB, Is.EqualTo(1));
            Assert.That(instanceA.InjectCount, Is.EqualTo(1));
            Assert.That(instanceA.InitializeCount, Is.EqualTo(1));
            Assert.That(instanceB.InjectCount, Is.EqualTo(1));
            Assert.That(instanceB.InitializeCount, Is.EqualTo(1));
            Assert.That(instanceA.DisposeCount, Is.EqualTo(0));
            Assert.That(instanceB.DisposeCount, Is.EqualTo(0));

            await container.DisposeAsync();

            Assert.That(instanceA.DisposeCount, Is.EqualTo(1));
            Assert.That(instanceB.DisposeCount, Is.EqualTo(0));
        }

        [Test]
        public async Task TestBindKeyed_ParentAndChildContainerInheritanceAndOverride()
        {
            await using var parent = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("ParentPrimary"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("ParentSecondary"));
            }).Build(CancellationToken.None);

            await using var child = await new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
                })
                .Build(CancellationToken.None);

            Assert.That(child.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<CloudStorage>());
            Assert.That(child.ResolveKeyed<IStorage, SecondaryKey>().Name, Is.EqualTo("ParentSecondary"));
            Assert.That(parent.ResolveKeyed<IStorage, PrimaryKey>().Name, Is.EqualTo("ParentPrimary"));
        }

        [Test]
        public async Task TestBindKeyed_ConsumerBoundBeforeKeyed_OrdersCreationInjectionAndInitialization()
        {
            var events = new List<string>();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<OrderedKeyedConsumer>()
                    .FromMethod(c =>
                    {
                        events.Add("Create:Consumer");
                        return new OrderedKeyedConsumer(
                            c.ResolveKeyed<IStorage, PrimaryKey>(),
                            c.ResolveKeyed<IStorage, SecondaryKey>());
                    })
                    .Inject((o, _) =>
                    {
                        events.Add("Inject:Consumer");
                        var consumer = (OrderedKeyedConsumer)o;
                        consumer.DependenciesInjectedBeforeConsumerInject =
                            ((OrderedStorage)consumer.Primary).IsInjected &&
                            ((OrderedStorage)consumer.Secondary).IsInjected;
                    })
                    .InitializeAsync(async (o, _) =>
                    {
                        await Task.Yield();
                        events.Add("Init:Consumer");
                        var consumer = (OrderedKeyedConsumer)o;
                        consumer.DependenciesInitializedBeforeConsumerInit =
                            ((OrderedStorage)consumer.Primary).IsInitialized &&
                            ((OrderedStorage)consumer.Secondary).IsInitialized;
                    })
                    .DependsOn(d =>
                    {
                        d.ConstructorDependency<Keyed<IStorage, PrimaryKey>>();
                        d.ConstructorDependency<Keyed<IStorage, SecondaryKey>>();
                    });

                b.BindKeyed<IStorage, OrderedStorage, PrimaryKey>()
                    .FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        events.Add("Create:Primary");
                        return new OrderedStorage("Primary");
                    })
                    .Inject((o, _) =>
                    {
                        events.Add("Inject:Primary");
                        ((OrderedStorage)o).IsInjected = true;
                    })
                    .InitializeAsync(async (o, _) =>
                    {
                        await Task.Yield();
                        events.Add("Init:Primary");
                        ((OrderedStorage)o).IsInitialized = true;
                    });

                b.BindKeyed<IStorage, OrderedStorage, SecondaryKey>()
                    .FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        events.Add("Create:Secondary");
                        return new OrderedStorage("Secondary");
                    })
                    .Inject((o, _) =>
                    {
                        events.Add("Inject:Secondary");
                        ((OrderedStorage)o).IsInjected = true;
                    })
                    .InitializeAsync(async (o, _) =>
                    {
                        await Task.Yield();
                        events.Add("Init:Secondary");
                        ((OrderedStorage)o).IsInitialized = true;
                    });
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<OrderedKeyedConsumer>();
            Assert.That(consumer.Primary.Name, Is.EqualTo("Primary"));
            Assert.That(consumer.Secondary.Name, Is.EqualTo("Secondary"));
            Assert.That(consumer.Primary, Is.Not.SameAs(consumer.Secondary));
            Assert.That(consumer.DependenciesInjectedBeforeConsumerInject, Is.True);
            Assert.That(consumer.DependenciesInitializedBeforeConsumerInit, Is.True);

            Assert.That(events, Is.EqualTo(new[]
            {
                "Create:Primary",
                "Create:Secondary",
                "Create:Consumer",
                "Inject:Primary",
                "Inject:Secondary",
                "Inject:Consumer",
                "Init:Primary",
                "Init:Secondary",
                "Init:Consumer"
            }));
        }

        [Test]
        public async Task TestBindKeyed_DictionarySlotReorderedByUnbind_BuildsAndResolvesWithoutException()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<PlaceholderA>().FromInstance(new PlaceholderA());
                b.Bind<PlaceholderB>().FromInstance(new PlaceholderB());
                b.Unbind<PlaceholderA>();
                b.Unbind<PlaceholderB>();

                b.BindKeyed<ConfigurableStorage, PrimaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Primary"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Secondary"));
            }).Build(CancellationToken.None);

            Assert.That(container.ResolveKeyed<ConfigurableStorage, PrimaryKey>().Name, Is.EqualTo("Primary"));
            Assert.That(container.ResolveKeyed<IStorage, SecondaryKey>().Name, Is.EqualTo("Secondary"));
        }

        [Test]
        public async Task TestBindKeyed_SubContainerDependsOnParentKeyed_OrdersParentBeforeSubContainer()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindSubContainer<SubContainerConsumer>(sub =>
                {
                    sub.Bind<SubContainerConsumer>()
                        .FromMethod(c => new SubContainerConsumer(c.ResolveKeyed<IStorage, SecondaryKey>()))
                        .Inject((o, _) =>
                        {
                            var consumer = (SubContainerConsumer)o;
                            consumer.WasDependencyInjectedBeforeConsumerInject = ((OrderedStorage)consumer.Secondary).IsInjected;
                        })
                        .Initialize(o =>
                        {
                            var consumer = (SubContainerConsumer)o;
                            consumer.WasDependencyInitializedBeforeConsumerInit = ((OrderedStorage)consumer.Secondary).IsInitialized;
                        })
                        .DependsOn(d => d.ConstructorDependency<Keyed<IStorage, SecondaryKey>>());
                });

                b.BindKeyed<IStorage, OrderedStorage, PrimaryKey>()
                    .FromMethod(_ => new OrderedStorage("Primary"));

                b.BindKeyed<IStorage, OrderedStorage, SecondaryKey>()
                    .FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        return new OrderedStorage("Secondary");
                    })
                    .Inject((o, _) => ((OrderedStorage)o).IsInjected = true)
                    .InitializeAsync(async (o, _) =>
                    {
                        await Task.Yield();
                        ((OrderedStorage)o).IsInitialized = true;
                    });
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<SubContainerConsumer>();
            Assert.That(consumer.Secondary.Name, Is.EqualTo("Secondary"));
            Assert.That(consumer.WasDependencyInjectedBeforeConsumerInject, Is.True);
            Assert.That(consumer.WasDependencyInitializedBeforeConsumerInit, Is.True);
        }

        [Test]
        public async Task TestBindKeyed_SameConcreteKeyedDependencyChainAndCycleDetection()
        {
            await using var validContainer = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ChainedStorage, PrimaryKey>()
                    .FromMethod(c => new ChainedStorage("Primary", c.ResolveKeyed<ChainedStorage, SecondaryKey>()))
                    .DependsOn(d => d.ConstructorDependency<Keyed<ChainedStorage, SecondaryKey>>());
                b.BindKeyed<ChainedStorage, SecondaryKey>()
                    .FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        return new ChainedStorage("Secondary");
                    });
            }).Build(CancellationToken.None);

            var primary = validContainer.ResolveKeyed<ChainedStorage, PrimaryKey>();
            var secondary = validContainer.ResolveKeyed<ChainedStorage, SecondaryKey>();
            Assert.That(primary.Name, Is.EqualTo("Primary"));
            Assert.That(primary.Next, Is.SameAs(secondary));

            Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await using var _ = await new DiContainerBindings().Install(b =>
                {
                    b.BindKeyed<ChainedStorage, PrimaryKey>()
                        .FromMethod(c => new ChainedStorage("Self", c.ResolveKeyed<ChainedStorage, PrimaryKey>()))
                        .DependsOn(d => d.ConstructorDependency<Keyed<ChainedStorage, PrimaryKey>>());
                }).Build(CancellationToken.None);
            });

            Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await using var _ = await new DiContainerBindings().Install(b =>
                {
                    b.BindKeyed<ChainedStorage, PrimaryKey>()
                        .FromMethod(c => new ChainedStorage("A", c.ResolveKeyed<ChainedStorage, SecondaryKey>()))
                        .DependsOn(d => d.ConstructorDependency<Keyed<ChainedStorage, SecondaryKey>>());
                    b.BindKeyed<ChainedStorage, SecondaryKey>()
                        .FromMethod(c => new ChainedStorage("B", c.ResolveKeyed<ChainedStorage, PrimaryKey>()))
                        .DependsOn(d => d.ConstructorDependency<Keyed<ChainedStorage, PrimaryKey>>());
                }).Build(CancellationToken.None);
            });
        }

        [Test]
        public async Task TestBindKeyed_NullableConstructorDependency_OrdersWhenBoundAndAllowsMissing()
        {
            await using var boundContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<ChainedStorage>()
                    .FromMethod(c => new ChainedStorage(
                        c.ResolveKeyedNullable<IStorage, SecondaryKey>()?.Name ?? "Missing"))
                    .DependsOn(d => d.NullableConstructorDependency<Keyed<IStorage, SecondaryKey>>());
                b.BindKeyed<IStorage, OrderedStorage, SecondaryKey>()
                    .FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        return new OrderedStorage("Secondary");
                    });
            }).Build(CancellationToken.None);

            Assert.That(boundContainer.Resolve<ChainedStorage>().Name, Is.EqualTo("Secondary"));

            await using var missingContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<ChainedStorage>()
                    .FromMethod(c => new ChainedStorage(
                        c.ResolveKeyedNullable<IStorage, SecondaryKey>()?.Name ?? "Missing"))
                    .DependsOn(d => d.NullableConstructorDependency<Keyed<IStorage, SecondaryKey>>());
            }).Build(CancellationToken.None);

            Assert.That(missingContainer.Resolve<ChainedStorage>().Name, Is.EqualTo("Missing"));
        }

        [Test]
        public async Task TestResolveKeyedNullable_ReturnsInstanceWhenBound()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var result = container.ResolveKeyedNullable<IStorage, PrimaryKey>();

            Assert.That(result, Is.TypeOf<SqlStorage>());
        }

        public struct TertiaryKey { }

        public sealed class OrderedStorageCollectionConsumer(
            IReadOnlyList<IOrderedStorage> primaryStorages,
            List<IOrderedStorage>? optionalSecondaryStorages,
            LifecycleLog log)
        {
            public IReadOnlyList<IOrderedStorage> PrimaryStorages => primaryStorages;
            public List<IOrderedStorage>? OptionalSecondaryStorages => optionalSecondaryStorages;
            public bool AllInitializedBeforeConsumerInit { get; private set; }

            public Task InitializeAsync(CancellationToken ct)
            {
                AllInitializedBeforeConsumerInit = primaryStorages.All(s => s.IsInitialized);
                log.Events.Add("CollectionConsumer.Init");
                return Task.CompletedTask;
            }
        }

        [ManualDi]
        public sealed class GeneratedKeyedCollectionConsumer(
            [Keyed(typeof(PrimaryKey))] IReadOnlyList<IOrderedStorage> primaryStorages,
            [Keyed(typeof(SecondaryKey))] List<IOrderedStorage>? optionalSecondaryStorages,
            LifecycleLog log) : IAsyncDisposable
        {
            [Keyed(typeof(PrimaryKey))]
            public required IOrderedStorage[] RequiredPrimaryArray { get; init; }

            public IReadOnlyList<IOrderedStorage> PrimaryStorages => primaryStorages;
            public List<IOrderedStorage>? OptionalSecondaryStorages => optionalSecondaryStorages;
            public IOrderedStorage[]? InjectedPrimaryArray { get; private set; }
            public bool AllInitializedBeforeConsumerInit { get; private set; }

            public void Inject([Keyed(typeof(PrimaryKey))] IOrderedStorage[] injectedPrimaryArray)
            {
                InjectedPrimaryArray = injectedPrimaryArray;
            }

            public Task InitializeAsync(CancellationToken ct)
            {
                AllInitializedBeforeConsumerInit = primaryStorages.All(s => s.IsInitialized) &&
                                                   RequiredPrimaryArray.All(s => s.IsInitialized);
                log.Events.Add("GeneratedCollectionConsumer.Init");
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                log.Events.Add("GeneratedCollectionConsumer.Dispose");
                return ValueTask.CompletedTask;
            }
        }

        [ManualDi]
        public sealed class CyclicKeyedCollectionConsumer
        {
            public IReadOnlyList<IOrderedStorage> Storages { get; private set; } = [];

            public void Inject([CyclicDependency, Keyed(typeof(PrimaryKey))] IReadOnlyList<IOrderedStorage> storages)
            {
                Storages = storages;
            }
        }

        [ManualDi]
        public sealed class PrimaryDependsOnCollectionConsumerStorage(
            GeneratedKeyedCollectionConsumer consumer,
            LifecycleLog log) : IOrderedStorage
        {
            public GeneratedKeyedCollectionConsumer Consumer => consumer;
            public string Name => "PrimaryDependsOnConsumer";
            public bool IsInitialized { get; private set; }

            public Task InitializeAsync(CancellationToken ct)
            {
                IsInitialized = true;
                log.Events.Add("PrimaryDepends.Init");
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync()
            {
                log.Events.Add("PrimaryDepends.Dispose");
                return ValueTask.CompletedTask;
            }
        }

        [ManualDi]
        public sealed class PrimaryDependsOnCyclicCollectionConsumerStorage(
            CyclicKeyedCollectionConsumer consumer) : IOrderedStorage
        {
            public CyclicKeyedCollectionConsumer Consumer => consumer;
            public string Name => "PrimaryCyclic";
            public bool IsInitialized => true;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        [ManualDiInjectable]
        public sealed class InjectableKeyedCollectionTarget
        {
            public IReadOnlyList<IStorage>? PrimaryStorages { get; private set; }
            public IStorage[]? SecondaryArray { get; private set; }

            public void Inject(
                [Keyed(typeof(PrimaryKey))] IReadOnlyList<IStorage> primaryStorages,
                [Keyed(typeof(SecondaryKey))] IStorage[]? secondaryArray)
            {
                PrimaryStorages = primaryStorages;
                SecondaryArray = secondaryArray;
            }
        }

        private static List<Binding> GetContainerBindings(IDiContainer container)
        {
            var field = typeof(DiContainer).GetField("bindings", BindingFlags.Instance | BindingFlags.NonPublic)!;
            return (List<Binding>)field.GetValue(container)!;
        }

        [Test]
        public async Task TestTryResolveKeyed_ResolvesWhenBoundAndReturnsFalseOtherwise()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(new ConfigurableStorage("Unkeyed"));
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            Assert.That(container.TryResolveKeyed<IStorage, PrimaryKey>(out var primary), Is.True);
            Assert.That(primary, Is.TypeOf<SqlStorage>());

            Assert.That(container.TryResolveKeyed<IStorage, SecondaryKey>(out var secondary), Is.False);
            Assert.That(secondary, Is.Null);

            Assert.That(container.TryResolveKeyed<SqlStorage, PrimaryKey>(out var wrongApparent), Is.False);
            Assert.That(wrongApparent, Is.Null);
        }

        [Test]
        public async Task TestTryResolveKeyed_ParentContainer_ResolvesAndRespectsChildOverride()
        {
            await using var parent = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, CloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            await using var child = await new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
                })
                .Build(CancellationToken.None);

            Assert.That(child.TryResolveKeyed<IStorage, PrimaryKey>(out var primary), Is.True);
            Assert.That(primary, Is.TypeOf<CloudStorage>());

            Assert.That(child.TryResolveKeyed<IStorage, SecondaryKey>(out var secondary), Is.True);
            Assert.That(secondary, Is.TypeOf<CloudStorage>());

            Assert.That(child.TryResolveKeyed<IStorage, TertiaryKey>(out var missing), Is.False);
            Assert.That(missing, Is.Null);
        }

        [Test]
        public async Task TestWouldResolveKeyed_ChecksKeyAndParentWithoutFalsePositives()
        {
            await using var parent = await new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, CloudStorage>().Default().FromConstructor();
                b.BindKeyed<IStorage, SqlStorage, SecondaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            await using var child = await new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
                })
                .Build(CancellationToken.None);

            Assert.That(child.WouldResolveKeyed<IStorage, PrimaryKey>(), Is.True);
            Assert.That(child.WouldResolveKeyed<IStorage, SecondaryKey>(), Is.True);
            Assert.That(child.WouldResolveKeyed<IStorage, TertiaryKey>(), Is.False);
            Assert.That(parent.WouldResolveKeyed<IStorage, PrimaryKey>(), Is.False);
            Assert.That(parent.WouldResolveKeyed<IStorage, SecondaryKey>(), Is.True);
        }

        [Test]
        public async Task TestResolveAllKeyed_ResolvesOnlyMatchingKeyInOrderIncludingParent()
        {
            await using var parent = await new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(new ConfigurableStorage("ParentUnkeyed"));
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ParentPrimary1"));
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ParentPrimary2"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(new ConfigurableStorage("ParentSecondary"));
            }).Build(CancellationToken.None);

            await using var child = await new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ChildPrimary"));
                    b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ConcretePrimary1"));
                    b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ConcretePrimary2"));
                })
                .Build(CancellationToken.None);

            var primaryAll = child.ResolveAllKeyed<IStorage, PrimaryKey>();
            Assert.That(primaryAll.Select(x => x.Name), Is.EqualTo(new[]
            {
                "ChildPrimary",
                "ParentPrimary1",
                "ParentPrimary2"
            }));

            var secondaryAll = child.ResolveAllKeyed<IStorage, SecondaryKey>();
            Assert.That(secondaryAll.Select(x => x.Name), Is.EqualTo(new[] { "ParentSecondary" }));

            var tertiaryAll = child.ResolveAllKeyed<IStorage, TertiaryKey>();
            Assert.That(tertiaryAll, Is.Empty);

            var concreteAll = child.ResolveAllKeyed<ConfigurableStorage, PrimaryKey>();
            Assert.That(concreteAll.Select(x => x.Name), Is.EqualTo(new[]
            {
                "ConcretePrimary1",
                "ConcretePrimary2"
            }));
        }

        [Test]
        public async Task TestResolveAllKeyed_AllConstructorDependency_OrdersCreationInitAndDisposal()
        {
            var log = new LifecycleLog();

            var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<OrderedStorageCollectionConsumer>()
                    .FromMethod(c => new OrderedStorageCollectionConsumer(
                        c.ResolveAllKeyed<IOrderedStorage, PrimaryKey>(),
                        c.WouldResolveKeyed<IOrderedStorage, SecondaryKey>()
                            ? c.ResolveAllKeyed<IOrderedStorage, SecondaryKey>()
                            : null,
                        c.Resolve<LifecycleLog>()))
                    .InitializeAsync((o, ct) => ((OrderedStorageCollectionConsumer)o).InitializeAsync(ct))
                    .DependsOn(d =>
                    {
                        d.AllConstructorDependency<Keyed<IOrderedStorage, PrimaryKey>>();
                        d.AllConstructorDependency<Keyed<IOrderedStorage, SecondaryKey>>();
                        d.ConstructorDependency<LifecycleLog>();
                    });

                b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, LoggedConfigurableStorage, TertiaryKey>()
                    .Default()
                    .FromMethod(c => new LoggedConfigurableStorage("Tertiary", c.Resolve<LifecycleLog>()));
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<OrderedStorageCollectionConsumer>();
            Assert.That(consumer.PrimaryStorages.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "Cloud" }));
            Assert.That(consumer.OptionalSecondaryStorages, Is.Null);
            Assert.That(consumer.AllInitializedBeforeConsumerInit, Is.True);

            await container.DisposeAsync();

            Assert.That(log.Events.IndexOf("Sql.Init"), Is.LessThan(log.Events.IndexOf("CollectionConsumer.Init")));
            Assert.That(log.Events.IndexOf("Cloud.Init"), Is.LessThan(log.Events.IndexOf("CollectionConsumer.Init")));
        }

        [Test]
        public void TestResolveAllKeyed_CircularDependencyThroughSecondaryKeyedBindingThrows()
        {
            var log = new LifecycleLog();

            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await new DiContainerBindings().Install(b =>
                {
                    b.Bind<LifecycleLog>().FromInstance(log);
                    b.Bind<GeneratedKeyedCollectionConsumer>().Default().FromConstructor();
                    b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                    b.BindKeyed<IOrderedStorage, PrimaryDependsOnCollectionConsumerStorage, PrimaryKey>().Default().FromConstructor();
                }).Build(CancellationToken.None);
            });

            Assert.That(ex!.Message, Does.Contain("Circular dependency detected"));
        }

        [Test]
        public async Task TestResolveAllKeyed_SubContainerPropagatesToParentAndWiresAllBeforeSubContainer()
        {
            var log = new LifecycleLog();

            var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.BindSubContainer<GeneratedKeyedCollectionConsumer>(sub =>
                {
                    sub.Bind<GeneratedKeyedCollectionConsumer>().Default().FromConstructor();
                    sub.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                });

                b.BindKeyed<IOrderedStorage, OrderedCloudStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, LoggedConfigurableStorage, SecondaryKey>()
                    .Default()
                    .FromMethod(c => new LoggedConfigurableStorage("Secondary", c.Resolve<LifecycleLog>()));
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<GeneratedKeyedCollectionConsumer>();
            Assert.That(consumer.PrimaryStorages.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "Cloud" }));
            Assert.That(consumer.RequiredPrimaryArray.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "Cloud" }));
            Assert.That(consumer.InjectedPrimaryArray!.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "Cloud" }));
            Assert.That(consumer.OptionalSecondaryStorages!.Select(s => s.Name), Is.EqualTo(new[] { "Secondary" }));
            Assert.That(consumer.AllInitializedBeforeConsumerInit, Is.True);

            await container.DisposeAsync();

            Assert.That(log.Events.IndexOf("Cloud.Init"), Is.LessThan(log.Events.IndexOf("GeneratedCollectionConsumer.Init")));
            Assert.That(log.Events.IndexOf("GeneratedCollectionConsumer.Dispose"), Is.LessThan(log.Events.IndexOf("Cloud.Dispose")));
        }

        [Test]
        public async Task TestResolveAllKeyed_CyclicKeyedCollectionInjectBreaksCycle()
        {
            var log = new LifecycleLog();

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<CyclicKeyedCollectionConsumer>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, OrderedSqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IOrderedStorage, PrimaryDependsOnCyclicCollectionConsumerStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<CyclicKeyedCollectionConsumer>();
            Assert.That(consumer.Storages.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "PrimaryCyclic" }));
            Assert.That(((PrimaryDependsOnCyclicCollectionConsumerStorage)consumer.Storages[1]).Consumer, Is.SameAs(consumer));
        }

        [Test]
        public async Task TestResolveAllKeyed_ManualDiInjector_InjectsKeyedCollections()
        {
            await using var boundContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(new ConfigurableStorage("Unkeyed"));
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(new ConfigurableStorage("Sec"));
            }).Build(CancellationToken.None);

            var boundTarget = new InjectableKeyedCollectionTarget();
            ManualDiInjector.Inject(boundTarget, boundContainer);
            Assert.That(boundTarget.PrimaryStorages!.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "Cloud" }));
            Assert.That(boundTarget.SecondaryArray!.Select(s => s.Name), Is.EqualTo(new[] { "Sec" }));

            await using var missingOptionalContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(new ConfigurableStorage("Unkeyed"));
            }).Build(CancellationToken.None);

            var emptyTarget = new InjectableKeyedCollectionTarget();
            ManualDiInjector.Inject(emptyTarget, missingOptionalContainer);
            Assert.That(emptyTarget.PrimaryStorages, Is.Empty);
            Assert.That(emptyTarget.SecondaryArray, Is.Null);
        }

        [Test]
        public void TestKeyedCollection_GeneratorEmitsResolveAllKeyedAndKeyedDependencies_NoDiagnostics()
        {
            const string code = """
                using System.Collections.Generic;
                using ManualDi.Async;

                namespace TestNs
                {
                    public struct KeyA { }
                    public struct KeyB { }
                    public interface IDep { }

                    [ManualDi]
                    [ManualDiInjectable]
                    public class KeyedCollectionConsumer
                    {
                        [Keyed(typeof(KeyA))]
                        public required IDep[] RequiredKeyedArr { get; init; }

                        public KeyedCollectionConsumer(
                            [Keyed(typeof(KeyA))] IReadOnlyList<IDep> ctorList,
                            [Keyed(typeof(KeyB))] List<IDep>? optList,
                            [Keyed(typeof(KeyB))] IDep?[]? optNullableArr)
                        {
                        }

                        public void Inject(
                            [Keyed(typeof(KeyA))] IEnumerable<IDep> injectItems,
                            [Keyed(typeof(KeyB))] IDep[]? injectOptArr,
                            [CyclicDependency, Keyed(typeof(KeyA))] IReadOnlyList<IDep> cyclicItems)
                        {
                        }
                    }
                }
                """;

            var (diGenerated, diDiagnostics) = GeneratorTestHelper.Generate(code, LanguageVersion.Preview);
            Assert.That(diDiagnostics, Is.Empty);

            var diFile = diGenerated.Single();
            Assert.That(diFile, Does.Contain("c.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyA>().ToArray()"));
            Assert.That(diFile, Does.Contain("c.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyA>()"));
            Assert.That(diFile, Does.Contain("c.WouldResolveKeyed<global::TestNs.IDep, global::TestNs.KeyB>() ? c.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyB>() : null"));
            Assert.That(diFile, Does.Contain("c.WouldResolveKeyed<global::TestNs.IDep, global::TestNs.KeyB>() ? c.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyB>().ToArray() : null"));
            Assert.That(diFile, Does.Not.Contain("ConvertAll"));
            Assert.That(diFile, Does.Contain("d.AllConstructorDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyA>>();"));
            Assert.That(diFile, Does.Contain("d.AllConstructorDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyB>>();"));
            Assert.That(diFile, Does.Contain("d.NullableInjectionDependency<global::ManualDi.Async.Keyed<global::TestNs.IDep, global::TestNs.KeyA>>();"));
            Assert.That(diFile, Does.Not.Contain("ResolveAll<global::TestNs.IDep>"));
            Assert.That(diFile, Does.Not.Contain("WouldResolve<global::TestNs.IDep>"));
            Assert.That(diFile, Does.Not.Contain("AllConstructorDependency<global::TestNs.IDep>"));

            var (injGenerated, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.Preview);
            Assert.That(injDiagnostics, Is.Empty);

            var injFile = injGenerated.Single(x => x.Contains("public static class ") && x.Contains("KeyedCollectionConsumer_Injector"));
            Assert.That(injFile, Does.Contain("container.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyA>()"));
            Assert.That(injFile, Does.Contain("container.WouldResolveKeyed<global::TestNs.IDep, global::TestNs.KeyB>() ? container.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyB>().ToArray() : null"));
            Assert.That(injFile, Does.Not.Contain("ResolveAll<global::TestNs.IDep>"));
            Assert.That(injFile, Does.Not.Contain("WouldResolve<global::TestNs.IDep>"));
        }

        [Test]
        public async Task TestUnbindKeyed_RemovesKeyedAndAssociatedUnkeyedEntriesWithoutInstantiating()
        {
            var brokenFactoryInvoked = false;

            var bindings = new DiContainerBindings();
            bindings.BindKeyed<IStorage, SqlStorage, PrimaryKey>()
                .FromMethod(_ =>
                {
                    brokenFactoryInvoked = true;
                    throw new InvalidOperationException("Should not be constructed");
                });
            bindings.UnbindKeyed<IStorage, PrimaryKey>();

            await using var container = await bindings.Build(CancellationToken.None);

            Assert.That(brokenFactoryInvoked, Is.False);
            Assert.That(container.WouldResolveKeyed<IStorage, PrimaryKey>(), Is.False);
            Assert.That(container.TryResolveKeyed<IStorage, PrimaryKey>(out var keyed), Is.False);
            Assert.That(keyed, Is.Null);
            Assert.That(container.ResolveKeyedNullable<IStorage, PrimaryKey>(), Is.Null);
            Assert.That(container.ResolveAllKeyed<IStorage, PrimaryKey>(), Is.Empty);
            Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, PrimaryKey>());
            Assert.That(container.WouldResolve<IStorage>(), Is.False);
            Assert.That(container.WouldResolve<SqlStorage>(), Is.False);
            Assert.That(GetContainerBindings(container), Is.Empty);
        }

        [Test]
        public async Task TestUnbindKeyed_TwoArgAndMultipleSameKeyBindings_RemovesAllCleanly()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.UnbindKeyed<SqlStorage, PrimaryKey>();

                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(new ConfigurableStorage("A"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(new ConfigurableStorage("B"));
                b.UnbindKeyed<IStorage, SecondaryKey>();

                // No-op when not bound
                b.UnbindKeyed<IStorage, TertiaryKey>();
            }).Build(CancellationToken.None);

            Assert.That(container.WouldResolveKeyed<SqlStorage, PrimaryKey>(), Is.False);
            Assert.That(container.WouldResolve<SqlStorage>(), Is.False);
            Assert.That(container.WouldResolveKeyed<IStorage, SecondaryKey>(), Is.False);
            Assert.That(container.WouldResolve<IStorage>(), Is.False);
            Assert.That(container.WouldResolve<ConfigurableStorage>(), Is.False);
            Assert.That(GetContainerBindings(container), Is.Empty);
        }

        [Test]
        public async Task TestUnbindKeyed_PreservesOtherKeysAndUnkeyedBindingsAcrossAllChainPositions()
        {
            var unkeyedSharedSql = new SqlStorage();
            var s0 = new ConfigurableStorage("0-unkeyed");
            var s1 = new ConfigurableStorage("1-primary-head");
            var s2 = new ConfigurableStorage("2-secondary-middle");
            var s3 = new ConfigurableStorage("3-tertiary-tail");

            // Remove head, middle, tail from IStorage chain and append afterwards
            await using var container1 = await new DiContainerBindings().Install(b =>
            {
                b.Bind<SqlStorage>().FromInstance(unkeyedSharedSql);
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(s1); // head of IStorage and ConfigurableStorage
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(s2); // middle
                b.BindKeyed<IStorage, ConfigurableStorage, TertiaryKey>().FromInstance(s3); // tail

                b.UnbindKeyed<IStorage, PrimaryKey>(); // remove head
                b.UnbindKeyed<IStorage, TertiaryKey>(); // remove tail
                b.BindAll<IStorage, ConfigurableStorage>().FromInstance(s0); // append after tail removal
            }).Build(CancellationToken.None);

            Assert.That(container1.Resolve<SqlStorage>(), Is.SameAs(unkeyedSharedSql));
            Assert.That(container1.WouldResolveKeyed<IStorage, PrimaryKey>(), Is.False);
            Assert.That(container1.WouldResolveKeyed<IStorage, TertiaryKey>(), Is.False);
            Assert.That(container1.ResolveKeyed<IStorage, SecondaryKey>(), Is.SameAs(s2));
            Assert.That(container1.ResolveAll<IStorage>(), Is.EqualTo(new IStorage[] { s0 }));
            Assert.That(container1.ResolveAll<ConfigurableStorage>(), Is.EqualTo(new[] { s0 }));

            // Remove middle element when chain has 3+ elements
            await using var container2 = await new DiContainerBindings().Install(b =>
            {
                b.BindAll<IStorage, ConfigurableStorage>().FromInstance(s0);
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(s1);
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(s2);
                b.BindKeyed<IStorage, ConfigurableStorage, TertiaryKey>().FromInstance(s3);

                b.UnbindKeyed<IStorage, SecondaryKey>();
            }).Build(CancellationToken.None);

            Assert.That(container2.WouldResolveKeyed<IStorage, SecondaryKey>(), Is.False);
            Assert.That(container2.ResolveKeyed<IStorage, PrimaryKey>(), Is.SameAs(s1));
            Assert.That(container2.ResolveKeyed<IStorage, TertiaryKey>(), Is.SameAs(s3));
            Assert.That(container2.ResolveAll<IStorage>(), Is.EqualTo(new IStorage[] { s0 }));
            Assert.That(container2.ResolveAll<ConfigurableStorage>(), Is.EqualTo(new[] { s0 }));
        }

        [Test]
        public async Task TestUnbindKeyed_WithParentContainer_FallsBackToParentWithoutMutatingParent()
        {
            await using var parent = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            await using var child = await new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
                    b.UnbindKeyed<IStorage, PrimaryKey>();
                })
                .Build(CancellationToken.None);

            Assert.That(parent.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<SqlStorage>());
            Assert.That(child.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<SqlStorage>());
            Assert.That(child.WouldResolve<CloudStorage>(), Is.False);
        }

        [Test]
        public async Task TestRebindKeyed_ReplacesExistingAndPreservesOtherKeys()
        {
            var brokenFactoryInvoked = false;

            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>()
                    .FromMethod(_ =>
                    {
                        brokenFactoryInvoked = true;
                        throw new InvalidOperationException("Old binding should not run");
                    });
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>()
                    .FromInstance(new ConfigurableStorage("Secondary"));

                b.RebindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();

                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("OldConcrete"));
                b.RebindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("NewConcrete"));

                // Rebind when not yet bound behaves like BindKeyed
                b.RebindKeyed<string, TertiaryKey>().FromInstance("FreshRebind");
            }).Build(CancellationToken.None);

            Assert.That(brokenFactoryInvoked, Is.False);
            Assert.That(container.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<CloudStorage>());
            Assert.That(container.ResolveKeyed<IStorage, SecondaryKey>().Name, Is.EqualTo("Secondary"));
            Assert.That(container.WouldResolve<SqlStorage>(), Is.False);
            Assert.That(container.ResolveAll<IStorage>(), Is.Empty);
            Assert.That(container.ResolveKeyed<ConfigurableStorage, PrimaryKey>().Name, Is.EqualTo("NewConcrete"));
            Assert.That(container.ResolveAll<ConfigurableStorage>(), Is.Empty);
            Assert.That(container.ResolveKeyed<string, TertiaryKey>(), Is.EqualTo("FreshRebind"));
        }

        [Test]
        public async Task TestBindKeyed_TwoArg_ThrowsWhenNotBoundOrDifferentKeyOrOnlyUnkeyed()
        {
            await using var emptyContainer = await new DiContainerBindings().Build(CancellationToken.None);
            var unboundEx = Assert.Throws<InvalidOperationException>(() => emptyContainer.ResolveKeyed<SqlStorage, PrimaryKey>());
            Assert.That(unboundEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<SqlStorage, PrimaryKey>).FullName} injected into null"));
            Assert.That(emptyContainer.ResolveKeyedNullable<SqlStorage, PrimaryKey>(), Is.Null);

            await using var singleKeyContainer = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);
            var wrongKeyEx = Assert.Throws<InvalidOperationException>(() => singleKeyContainer.ResolveKeyed<SqlStorage, SecondaryKey>());
            Assert.That(wrongKeyEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<SqlStorage, SecondaryKey>).FullName} injected into null"));
            Assert.That(singleKeyContainer.ResolveKeyedNullable<SqlStorage, SecondaryKey>(), Is.Null);

            await using var unkeyedOnlyContainer = await new DiContainerBindings().Install(b =>
            {
                b.Bind<SqlStorage>().Default().FromConstructor();
            }).Build(CancellationToken.None);
            var unkeyedEx = Assert.Throws<InvalidOperationException>(() => unkeyedOnlyContainer.ResolveKeyed<SqlStorage, PrimaryKey>());
            Assert.That(unkeyedEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<SqlStorage, PrimaryKey>).FullName} injected into null"));
            Assert.That(unkeyedOnlyContainer.ResolveKeyedNullable<SqlStorage, PrimaryKey>(), Is.Null);
        }

        [Test]
        public async Task TestBindKeyed_ThreeArg_DoesNotRegisterConcreteKeyedLookup()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build(CancellationToken.None);

            var byKey = container.ResolveKeyed<IStorage, PrimaryKey>();

            Assert.That(byKey, Is.TypeOf<SqlStorage>());
            Assert.That(container.WouldResolve<IStorage>(), Is.False);
            Assert.That(container.WouldResolve<SqlStorage>(), Is.False);
            Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<SqlStorage, PrimaryKey>());
            Assert.That(container.ResolveKeyedNullable<SqlStorage, PrimaryKey>(), Is.Null);
        }

        [Test]
        public async Task TestBindKeyed_TwoArg_MixedWithUnkeyedAndMultiKey_ResolvesEachAndAll()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<ConfigurableStorage>().FromMethod(_ => new ConfigurableStorage("Unkeyed"));
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromMethod(_ => new ConfigurableStorage("Primary"));
                b.BindKeyed<ConfigurableStorage, SecondaryKey>().FromMethod(_ => new ConfigurableStorage("Secondary"));
            }).Build(CancellationToken.None);

            var unkeyed = container.Resolve<ConfigurableStorage>();
            var primary = container.ResolveKeyed<ConfigurableStorage, PrimaryKey>();
            var secondary = container.ResolveKeyed<ConfigurableStorage, SecondaryKey>();
            var all = container.ResolveAll<ConfigurableStorage>();

            Assert.That(unkeyed.Name, Is.EqualTo("Unkeyed"));
            Assert.That(primary.Name, Is.EqualTo("Primary"));
            Assert.That(secondary.Name, Is.EqualTo("Secondary"));
            Assert.That(all, Is.EqualTo(new[] { unkeyed }));
        }

        [Test]
        public async Task TestBindKeyed_TwoArg_DuplicateSameKey_ResolvesFirstForKeyAndAllInResolveAll()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromMethod(_ => new ConfigurableStorage("First"));
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromMethod(_ => new ConfigurableStorage("Second"));
            }).Build(CancellationToken.None);

            var resolved = container.ResolveKeyed<ConfigurableStorage, PrimaryKey>();
            var allKeyed = container.ResolveAllKeyed<ConfigurableStorage, PrimaryKey>();
            var all = container.ResolveAll<ConfigurableStorage>();

            Assert.That(resolved.Name, Is.EqualTo("First"));
            Assert.That(allKeyed, Has.Count.EqualTo(2));
            Assert.That(allKeyed[0].Name, Is.EqualTo("First"));
            Assert.That(allKeyed[1].Name, Is.EqualTo("Second"));
            Assert.That(all, Is.Empty);
        }

        [Test]
        public void TestBindKeyed_TwoArg_MissingFromDelegateOrNullFactory_ThrowsOnBuild()
        {
            var missingFrom = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<SqlStorage, PrimaryKey>();
            });
            var missingEx = Assert.ThrowsAsync<InvalidOperationException>(async () => await missingFrom.Build(CancellationToken.None));
            Assert.That(missingEx!.Message, Is.EqualTo($"The from delegate for Binding with Concrete type {typeof(SqlStorage)} is null"));

            var nullFactory = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromMethod(_ => null!);
            });
            var nullEx = Assert.ThrowsAsync<InvalidOperationException>(async () => await nullFactory.Build(CancellationToken.None));
            Assert.That(nullEx!.Message, Is.EqualTo($"Could not create object for Binding with Concrete type {typeof(ConfigurableStorage)}"));
        }

        private interface IApparent1 { }
        private interface IApparent2 { }
        private interface IApparent3 { }
        private interface IApparent4 { }

        private sealed class MultiApparentService : IApparent1, IApparent2, IApparent3, IApparent4, IAsyncDisposable
        {
            public string Name { get; }
            public int InjectCount { get; set; }
            public int InitializeCount { get; set; }
            public int DisposeCount { get; private set; }

            public MultiApparentService(string name)
            {
                Name = name;
            }

            public ValueTask DisposeAsync()
            {
                DisposeCount++;
                return ValueTask.CompletedTask;
            }
        }

        private sealed class FeatureConfig
        {
            public string Name { get; init; } = "";
        }

        [Test]
        public async Task TestBindKeyed_IsIsolatedFromUnkeyedLookupsAndDoesNotShadowLaterUnkeyedBind()
        {
            var keyedTwoArg = new ConfigurableStorage("KeyedTwoArg");
            var keyedThreeArg = new ConfigurableStorage("KeyedThreeArg");
            var unkeyed = new ConfigurableStorage("Unkeyed");
            var keyedConfig = new FeatureConfig { Name = "Keyed" };

            await using var keyedOnlyContainer = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(keyedTwoArg);
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(keyedThreeArg);
                b.BindKeyed<FeatureConfig, PrimaryKey>().FromInstance(keyedConfig);

                Assert.That(b.TryResolveInstance<FeatureConfig>(out _), Is.False);
                Assert.That(b.ResolveInstanceNullable<FeatureConfig>(), Is.Null);
                Assert.Throws<InvalidOperationException>(() => b.ResolveInstance<FeatureConfig>());
                Assert.That(b.ResolveInstanceKeyed<FeatureConfig, PrimaryKey>(), Is.SameAs(keyedConfig));
            }).Build(CancellationToken.None);

            Assert.That(keyedOnlyContainer.WouldResolve<ConfigurableStorage>(), Is.False);
            Assert.That(keyedOnlyContainer.TryResolve<ConfigurableStorage>(out var outConcrete), Is.False);
            Assert.That(outConcrete, Is.Null);
            Assert.That(keyedOnlyContainer.ResolveNullable<ConfigurableStorage>(), Is.Null);
            Assert.That(keyedOnlyContainer.ResolveAll<ConfigurableStorage>(), Is.Empty);
            Assert.Throws<InvalidOperationException>(() => keyedOnlyContainer.Resolve<ConfigurableStorage>());

            Assert.That(keyedOnlyContainer.WouldResolve<IStorage>(), Is.False);
            Assert.That(keyedOnlyContainer.TryResolve<IStorage>(out var outInterface), Is.False);
            Assert.That(outInterface, Is.Null);
            Assert.That(keyedOnlyContainer.ResolveNullable<IStorage>(), Is.Null);
            Assert.That(keyedOnlyContainer.ResolveAll<IStorage>(), Is.Empty);
            Assert.Throws<InvalidOperationException>(() => keyedOnlyContainer.Resolve<IStorage>());

            await using var nonShadowingContainer = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(keyedTwoArg);
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(keyedThreeArg);
                b.Bind<ConfigurableStorage>().FromInstance(unkeyed);
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(unkeyed);
            }).Build(CancellationToken.None);

            Assert.That(nonShadowingContainer.Resolve<ConfigurableStorage>(), Is.SameAs(unkeyed));
            Assert.That(nonShadowingContainer.Resolve<IStorage>(), Is.SameAs(unkeyed));
            Assert.That(nonShadowingContainer.ResolveKeyed<ConfigurableStorage, PrimaryKey>(), Is.SameAs(keyedTwoArg));
            Assert.That(nonShadowingContainer.ResolveKeyed<IStorage, SecondaryKey>(), Is.SameAs(keyedThreeArg));
        }

        [Test]
        public async Task TestFromKeyed_ForwardsToUnkeyedAliasesKeyOrdersDependenciesAndSkipsDoubleDispose()
        {
            LifecycleTrackingStorage instance;

            var container = await new DiContainerBindings().Install(b =>
            {
                // Registered BEFORE the keyed binding to verify DependsOn ordering
                b.Bind<IStorage>().FromKeyed<PrimaryKey>();
                b.BindKeyed<IStorage, SecondaryKey>().FromKeyed<PrimaryKey>();
                b.BindKeyed<IStorage, LifecycleTrackingStorage, PrimaryKey>()
                    .FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        return new LifecycleTrackingStorage("Forwarded");
                    });
            }).Build(CancellationToken.None);

            var keyed = container.ResolveKeyed<IStorage, PrimaryKey>();
            var unkeyed = container.Resolve<IStorage>();
            var aliased = container.ResolveKeyed<IStorage, SecondaryKey>();
            instance = (LifecycleTrackingStorage)keyed;

            Assert.That(unkeyed, Is.SameAs(keyed));
            Assert.That(aliased, Is.SameAs(keyed));
            Assert.That(instance.DisposeCount, Is.EqualTo(0));

            await container.DisposeAsync();
            Assert.That(instance.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public async Task TestFromKeyed_FromParentContainerDoesNotDisposeParentOnChildDispose_AndThrowsWhenMissing()
        {
            await using var parent = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, LifecycleTrackingStorage, PrimaryKey>()
                    .FromMethod(_ => new LifecycleTrackingStorage("Parent"));
            }).Build(CancellationToken.None);

            var parentInstance = (LifecycleTrackingStorage)parent.ResolveKeyed<IStorage, PrimaryKey>();

            await using (var child = await new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.Bind<IStorage>().FromKeyed<PrimaryKey>();
                })
                .Build(CancellationToken.None))
            {
                Assert.That(child.Resolve<IStorage>(), Is.SameAs(parentInstance));
            }

            Assert.That(parentInstance.DisposeCount, Is.EqualTo(0));

            var missing = new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage>().FromKeyed<PrimaryKey>();
            });
            var ex = Assert.ThrowsAsync<InvalidOperationException>(async () => await missing.Build(CancellationToken.None));
            Assert.That(ex!.Message, Does.Contain(typeof(Keyed<IStorage, PrimaryKey>).FullName!));
        }

        [Test]
        public async Task TestBindKeyed_MultiApparent_SharesSingleInstanceAndLifecycle()
        {
            int createCount2 = 0, createCount3 = 0, createCount4 = 0;
            MultiApparentService svc2, svc3, svc4;

            var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IApparent1, IApparent2, MultiApparentService, PrimaryKey>()
                    .FromMethod(_ =>
                    {
                        createCount2++;
                        return new MultiApparentService("Two");
                    })
                    .Inject((o, _) => ((MultiApparentService)o).InjectCount++)
                    .Initialize(o => ((MultiApparentService)o).InitializeCount++);

                b.BindKeyed<IApparent1, IApparent2, IApparent3, MultiApparentService, SecondaryKey>()
                    .FromMethod(_ =>
                    {
                        createCount3++;
                        return new MultiApparentService("Three");
                    })
                    .Inject((o, _) => ((MultiApparentService)o).InjectCount++)
                    .Initialize(o => ((MultiApparentService)o).InitializeCount++);

                b.BindKeyed<IApparent1, IApparent2, IApparent3, IApparent4, MultiApparentService, TertiaryKey>()
                    .FromMethod(_ =>
                    {
                        createCount4++;
                        return new MultiApparentService("Four");
                    })
                    .Inject((o, _) => ((MultiApparentService)o).InjectCount++)
                    .Initialize(o => ((MultiApparentService)o).InitializeCount++);
            }).Build(CancellationToken.None);

            svc2 = (MultiApparentService)container.ResolveKeyed<IApparent1, PrimaryKey>();
            Assert.That(container.ResolveKeyed<IApparent2, PrimaryKey>(), Is.SameAs(svc2));
            Assert.That(container.WouldResolveKeyed<IApparent3, PrimaryKey>(), Is.False);
            Assert.That(container.WouldResolve<IApparent1>(), Is.False);
            Assert.That(container.WouldResolve<MultiApparentService>(), Is.False);

            svc3 = (MultiApparentService)container.ResolveKeyed<IApparent1, SecondaryKey>();
            Assert.That(container.ResolveKeyed<IApparent2, SecondaryKey>(), Is.SameAs(svc3));
            Assert.That(container.ResolveKeyed<IApparent3, SecondaryKey>(), Is.SameAs(svc3));
            Assert.That(container.WouldResolveKeyed<IApparent4, SecondaryKey>(), Is.False);

            svc4 = (MultiApparentService)container.ResolveKeyed<IApparent1, TertiaryKey>();
            Assert.That(container.ResolveKeyed<IApparent2, TertiaryKey>(), Is.SameAs(svc4));
            Assert.That(container.ResolveKeyed<IApparent3, TertiaryKey>(), Is.SameAs(svc4));
            Assert.That(container.ResolveKeyed<IApparent4, TertiaryKey>(), Is.SameAs(svc4));

            Assert.That(createCount2, Is.EqualTo(1));
            Assert.That(createCount3, Is.EqualTo(1));
            Assert.That(createCount4, Is.EqualTo(1));
            Assert.That(svc2.InjectCount, Is.EqualTo(1));
            Assert.That(svc2.InitializeCount, Is.EqualTo(1));
            Assert.That(svc3.InjectCount, Is.EqualTo(1));
            Assert.That(svc3.InitializeCount, Is.EqualTo(1));
            Assert.That(svc4.InjectCount, Is.EqualTo(1));
            Assert.That(svc4.InitializeCount, Is.EqualTo(1));

            await container.DisposeAsync();

            Assert.That(svc2.DisposeCount, Is.EqualTo(1));
            Assert.That(svc3.DisposeCount, Is.EqualTo(1));
            Assert.That(svc4.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public async Task TestRebindKeyed_MultiApparent_ReplacesAllApparentKeysAndPreservesOtherKeys()
        {
            var oldFactoryCalled = false;
            var otherKeySvc = new MultiApparentService("OtherKey");
            var new2 = new MultiApparentService("New2");
            var new3 = new MultiApparentService("New3");
            var new4 = new MultiApparentService("New4");

            await using var container2 = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IApparent1, IApparent2, MultiApparentService, PrimaryKey>()
                    .FromMethod(_ => { oldFactoryCalled = true; throw new InvalidOperationException("Old 2"); });
                b.BindKeyed<IApparent1, IApparent2, MultiApparentService, SecondaryKey>().FromInstance(otherKeySvc);
                b.RebindKeyed<IApparent1, IApparent2, MultiApparentService, PrimaryKey>().FromInstance(new2);
            }).Build(CancellationToken.None);

            Assert.That(oldFactoryCalled, Is.False);
            Assert.That(container2.ResolveKeyed<IApparent1, PrimaryKey>(), Is.SameAs(new2));
            Assert.That(container2.ResolveKeyed<IApparent2, PrimaryKey>(), Is.SameAs(new2));
            Assert.That(container2.ResolveKeyed<IApparent1, SecondaryKey>(), Is.SameAs(otherKeySvc));

            await using var container3 = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IApparent1, IApparent2, IApparent3, MultiApparentService, PrimaryKey>()
                    .FromMethod(_ => { oldFactoryCalled = true; throw new InvalidOperationException("Old 3"); });
                b.BindKeyed<IApparent1, IApparent2, IApparent3, MultiApparentService, SecondaryKey>().FromInstance(otherKeySvc);
                b.RebindKeyed<IApparent1, IApparent2, IApparent3, MultiApparentService, PrimaryKey>().FromInstance(new3);
            }).Build(CancellationToken.None);

            Assert.That(oldFactoryCalled, Is.False);
            Assert.That(container3.ResolveKeyed<IApparent1, PrimaryKey>(), Is.SameAs(new3));
            Assert.That(container3.ResolveKeyed<IApparent2, PrimaryKey>(), Is.SameAs(new3));
            Assert.That(container3.ResolveKeyed<IApparent3, PrimaryKey>(), Is.SameAs(new3));
            Assert.That(container3.ResolveKeyed<IApparent3, SecondaryKey>(), Is.SameAs(otherKeySvc));

            await using var container4 = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IApparent1, IApparent2, IApparent3, IApparent4, MultiApparentService, PrimaryKey>()
                    .FromMethod(_ => { oldFactoryCalled = true; throw new InvalidOperationException("Old 4"); });
                b.BindKeyed<IApparent1, IApparent2, IApparent3, IApparent4, MultiApparentService, SecondaryKey>().FromInstance(otherKeySvc);
                b.RebindKeyed<IApparent1, IApparent2, IApparent3, IApparent4, MultiApparentService, PrimaryKey>().FromInstance(new4);
            }).Build(CancellationToken.None);

            Assert.That(oldFactoryCalled, Is.False);
            Assert.That(container4.ResolveKeyed<IApparent1, PrimaryKey>(), Is.SameAs(new4));
            Assert.That(container4.ResolveKeyed<IApparent2, PrimaryKey>(), Is.SameAs(new4));
            Assert.That(container4.ResolveKeyed<IApparent3, PrimaryKey>(), Is.SameAs(new4));
            Assert.That(container4.ResolveKeyed<IApparent4, PrimaryKey>(), Is.SameAs(new4));
            Assert.That(container4.ResolveKeyed<IApparent4, SecondaryKey>(), Is.SameAs(otherKeySvc));
        }

        [Test]
        public async Task TestResolveInstanceKeyed_LocalDisposeWrapperFromMethodParentBindingsParentContainerAndIsolation()
        {
            var localConfig = new FeatureConfig { Name = "Local" };
            var disposedConfig = new FeatureConfig { Name = "Disposed" };
            var unkeyedConfig = new FeatureConfig { Name = "Unkeyed" };
            var parentContainerConfig = new FeatureConfig { Name = "ParentContainer" };
            var disposedCount = 0;

            await using var parentContainer = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<FeatureConfig, TertiaryKey>().FromInstance(parentContainerConfig);
            }).Build(CancellationToken.None);

            var rootBindings = new DiContainerBindings().WithParentContainer(parentContainer);
            rootBindings.Bind<FeatureConfig>().FromInstance(unkeyedConfig);
            rootBindings.BindKeyed<FeatureConfig, PrimaryKey>().FromInstance(localConfig);
            rootBindings.BindKeyed<FeatureConfig, SecondaryKey>()
                .FromInstance(disposedConfig)
                .Dispose(_ => disposedCount++);

            Assert.That(rootBindings.ResolveInstanceKeyed<FeatureConfig, PrimaryKey>(), Is.SameAs(localConfig));
            Assert.That(rootBindings.TryResolveInstanceKeyed<FeatureConfig, PrimaryKey>(out var resolvedPrimary), Is.True);
            Assert.That(resolvedPrimary, Is.SameAs(localConfig));
            Assert.That(rootBindings.ResolveInstanceKeyedNullable<FeatureConfig, PrimaryKey>(), Is.SameAs(localConfig));

            // FromInstance wrapped with Dispose (FromWithDispose) must still unwrap in Async
            Assert.That(rootBindings.ResolveInstanceKeyed<FeatureConfig, SecondaryKey>(), Is.SameAs(disposedConfig));
            Assert.That(rootBindings.TryResolveInstanceKeyed<FeatureConfig, SecondaryKey>(out var resolvedSecondary), Is.True);
            Assert.That(resolvedSecondary, Is.SameAs(disposedConfig));

            // Cross-key and unkeyed isolation
            Assert.That(rootBindings.ResolveInstance<FeatureConfig>(), Is.SameAs(unkeyedConfig));
            rootBindings.BindKeyed<ConfigurableStorage, PrimaryKey>().FromMethod(_ => new ConfigurableStorage("Factory"));
            Assert.That(rootBindings.TryResolveInstanceKeyed<ConfigurableStorage, PrimaryKey>(out var factoryOut), Is.False);
            Assert.That(factoryOut, Is.Null);
            Assert.That(rootBindings.ResolveInstanceKeyedNullable<ConfigurableStorage, PrimaryKey>(), Is.Null);

            // Missing key throws with Keyed<TConfig, TKey> type name
            var missingEx = Assert.Throws<InvalidOperationException>(() => rootBindings.ResolveInstanceKeyed<ConfigurableStorage, SecondaryKey>());
            Assert.That(missingEx!.Message, Does.Contain(typeof(Keyed<ConfigurableStorage, SecondaryKey>).FullName!));

            // Fallback to parentContainer
            Assert.That(rootBindings.ResolveInstanceKeyed<FeatureConfig, TertiaryKey>(), Is.SameAs(parentContainerConfig));

            // Multi-level WithParentBindings shadowing and fallback
            var shadowConfig = new FeatureConfig { Name = "Shadow" };
            var middleBindings = new DiContainerBindings().WithParentBindings(rootBindings);
            middleBindings.BindKeyed<FeatureConfig, PrimaryKey>().FromInstance(shadowConfig);

            var leafBindings = new DiContainerBindings().WithParentBindings(middleBindings);
            Assert.That(leafBindings.ResolveInstanceKeyed<FeatureConfig, PrimaryKey>(), Is.SameAs(shadowConfig));
            Assert.That(leafBindings.ResolveInstanceKeyed<FeatureConfig, SecondaryKey>(), Is.SameAs(disposedConfig));
            Assert.That(leafBindings.ResolveInstanceKeyed<FeatureConfig, TertiaryKey>(), Is.SameAs(parentContainerConfig));
            Assert.That(leafBindings.ResolveInstance<FeatureConfig>(), Is.SameAs(unkeyedConfig));

            await using var builtRoot = await rootBindings.Build(CancellationToken.None);
            Assert.That(disposedCount, Is.EqualTo(0));
            await builtRoot.DisposeAsync();
            Assert.That(disposedCount, Is.EqualTo(1));
        }
    }
}
