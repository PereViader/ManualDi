using System.Collections.Generic;
using NUnit.Framework;

namespace ManualDi.Sync.Tests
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

        public sealed class LifecycleLog
        {
            public List<string> Events { get; } = [];
        }

        [ManualDi]
        public class ConfigurableStorage(string name, LifecycleLog log) : IStorage
        {
            public string Name => name;
            public bool IsInitialized { get; private set; }

            public void Initialize()
            {
                IsInitialized = true;
                log.Events.Add($"{name}.Init");
            }
        }

        [ManualDi]
        public class KeyedConsumer([Keyed(typeof(SecondaryKey))] IStorage ctorStorage, LifecycleLog log)
        {
            [Keyed(typeof(SecondaryKey))]
            public required IStorage RequiredStorage { get; init; }

            public IStorage CtorStorage => ctorStorage;
            public IStorage? InjectedStorage { get; private set; }
            public bool RequiredInitializedBeforeConsumerInit { get; private set; }

            public void Inject([Keyed(typeof(PrimaryKey))] IStorage injectedStorage)
            {
                InjectedStorage = injectedStorage;
            }

            public void Initialize()
            {
                RequiredInitializedBeforeConsumerInit = ((ConfigurableStorage)RequiredStorage).IsInitialized;
                log.Events.Add("Consumer.Init");
            }
        }

        [ManualDi]
        public class KeyedNullableConsumer([Keyed(typeof(SecondaryKey))] IStorage? storage)
        {
            public IStorage? Storage => storage;
        }

        [Test]
        public void TestBindKeyed_ResolvesCorrectInstances()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, CloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build();

            var primary = container.ResolveKeyed<IStorage, PrimaryKey>();
            var secondary = container.ResolveKeyed<IStorage, SecondaryKey>();

            Assert.That(primary, Is.TypeOf<SqlStorage>());
            Assert.That(primary.Name, Is.EqualTo("Sql"));

            Assert.That(secondary, Is.TypeOf<CloudStorage>());
            Assert.That(secondary.Name, Is.EqualTo("Cloud"));
        }

        [Test]
        public void TestBindKeyed_SingleLifecycleShared()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();

            var instance1 = container.ResolveKeyed<IStorage, PrimaryKey>();
            var instance2 = container.ResolveKeyed<IStorage, PrimaryKey>();
            var instanceDirect = container.Resolve<IStorage>();

            Assert.That(instance1, Is.SameAs(instance2));
            Assert.That(instance1, Is.SameAs(instanceDirect));
        }

        [Test]
        public void TestResolveKeyedNullable_ReturnsNullWhenNotBound()
        {
            using var container = new DiContainerBindings().Build();

            var result = container.ResolveKeyedNullable<IStorage, PrimaryKey>();

            Assert.That(result, Is.Null);
        }

        [Test]
        public void TestBindKeyed_SameConcreteTypeWithMultipleKeys_ResolvesDistinctInstancesAndOrdersInit()
        {
            var log = new LifecycleLog();

            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<LifecycleLog>().FromInstance(log);
                b.Bind<KeyedConsumer>().Default().FromConstructor();
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>()
                    .Default()
                    .FromMethod(c => new ConfigurableStorage("primary", c.Resolve<LifecycleLog>()));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>()
                    .Default()
                    .FromMethod(c => new ConfigurableStorage("secondary", c.Resolve<LifecycleLog>()));
                b.BindKeyed<string, PrimaryKey>().FromInstance("primary-str");
                b.BindKeyed<string, SecondaryKey>().FromInstance("secondary-str");
            }).Build();

            var consumer = container.Resolve<KeyedConsumer>();
            Assert.That(consumer.CtorStorage.Name, Is.EqualTo("secondary"));
            Assert.That(consumer.RequiredStorage.Name, Is.EqualTo("secondary"));
            Assert.That(consumer.InjectedStorage?.Name, Is.EqualTo("primary"));
            Assert.That(consumer.RequiredInitializedBeforeConsumerInit, Is.True);
            Assert.That(log.Events.IndexOf("secondary.Init"), Is.LessThan(log.Events.IndexOf("Consumer.Init")));
            Assert.That(container.ResolveKeyed<string, PrimaryKey>(), Is.EqualTo("primary-str"));
            Assert.That(container.ResolveKeyed<string, SecondaryKey>(), Is.EqualTo("secondary-str"));
        }

        [Test]
        public void TestKeyedNullable_ReturnsNullWhenRequestedKeyNotBoundEvenIfOtherKeyBound()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<KeyedNullableConsumer>().Default().FromConstructor();
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();

            var consumer = container.Resolve<KeyedNullableConsumer>();
            Assert.That(consumer.Storage, Is.Null);
        }

        [Test]
        public void TestKeyedWithParentContainer_ResolvesCorrectly()
        {
            using var parentContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, CloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build();

            using var childContainer = new DiContainerBindings()
                .WithParentContainer(parentContainer)
                .Install(b =>
                {
                    b.Bind<KeyedNullableConsumer>().Default().FromConstructor();
                })
                .Build();

            var childConsumer = childContainer.Resolve<KeyedNullableConsumer>();
            Assert.That(childConsumer.Storage, Is.TypeOf<CloudStorage>());
        }
    }
}
