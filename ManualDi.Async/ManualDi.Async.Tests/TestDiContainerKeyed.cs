using System;
using System.Collections.Generic;
using System.Linq;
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

        [ManualDi]
        public class ConfigurableStorage(string name, LifecycleLog log) : IOrderedStorage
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
        public class KeyedValueConsumer([Keyed(typeof(SecondaryKey))] int value)
        {
            public int Value => value;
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
            var instanceDirect = container.Resolve<IStorage>();

            Assert.That(instance1, Is.SameAs(instance2));
            Assert.That(instance1, Is.SameAs(instanceDirect));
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
                b.BindKeyed<IOrderedStorage, ConfigurableStorage, PrimaryKey>()
                    .Default()
                    .FromMethod(c => new ConfigurableStorage("primary", c.Resolve<LifecycleLog>()));
                b.BindKeyed<IOrderedStorage, ConfigurableStorage, SecondaryKey>()
                    .Default()
                    .FromMethod(c => new ConfigurableStorage("secondary", c.Resolve<LifecycleLog>()));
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
        public async Task TestKeyedValueType_ResolvesAndOrdersCorrectly()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<KeyedValueConsumer>().Default().FromConstructor();
                b.BindKeyed<int, PrimaryKey>().FromInstance(10);
                b.BindKeyed<int, SecondaryKey>().FromInstance(20);
            }).Build(CancellationToken.None);

            var consumer = container.Resolve<KeyedValueConsumer>();
            Assert.That(consumer.Value, Is.EqualTo(20));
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
    }
}
