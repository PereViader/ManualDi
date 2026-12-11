using System;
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

        public sealed class ConfigurableStorage : IStorage
        {
            public string Name { get; }

            public ConfigurableStorage(string name)
            {
                Name = name;
            }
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

        public sealed class LifecycleTrackingStorage : IStorage, IDisposable
        {
            public string Name { get; }
            public int InjectCount { get; set; }
            public int InitializeCount { get; set; }
            public int DisposeCount { get; private set; }

            public LifecycleTrackingStorage(string name)
            {
                Name = name;
            }

            public void Dispose()
            {
                DisposeCount++;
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
        public void TestBindKeyed_TwoArg_SameConcreteFromConstructorMultipleKeys_ResolvesDistinctInstances()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<SqlStorage, SecondaryKey>().Default().FromConstructor();
            }).Build();

            var primary = container.ResolveKeyed<SqlStorage, PrimaryKey>();
            var secondary = container.ResolveKeyed<SqlStorage, SecondaryKey>();

            Assert.That(primary, Is.Not.Null);
            Assert.That(secondary, Is.Not.Null);
            Assert.That(primary, Is.Not.SameAs(secondary));
            Assert.That(container.ResolveKeyed<SqlStorage, PrimaryKey>(), Is.SameAs(primary));
            Assert.That(container.ResolveKeyed<SqlStorage, SecondaryKey>(), Is.SameAs(secondary));
        }

        [Test]
        public void TestBindKeyed_TwoArg_SameConcreteMultipleKeys_ResolvesDistinctInstances()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Primary"));
                b.BindKeyed<ConfigurableStorage, SecondaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Secondary"));
            }).Build();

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
            Assert.That(all, Is.EqualTo(new[] { primary1, secondary1 }));
        }

        [Test]
        public void TestBindKeyed_ThreeArg_SameConcreteMultipleKeys_ResolvesDistinctInstances()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Primary"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Secondary"));
            }).Build();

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
            Assert.That(allByApparent, Is.EqualTo(new IStorage[] { primary1, secondary1 }));
            Assert.That(allByConcrete, Is.EqualTo(new[] { primary1, secondary1 }));
        }

        [Test]
        public void TestBindKeyed_FromInstance_SameTypeMultipleKeys_ResolvesCorrectValues()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<string, PrimaryKey>().FromInstance("Alpha");
                b.BindKeyed<string, SecondaryKey>().FromInstance("Beta");
                b.BindKeyed<int, PrimaryKey>().FromInstance(10);
                b.BindKeyed<int, SecondaryKey>().FromInstance(20);
            }).Build();

            Assert.That(container.ResolveKeyed<string, PrimaryKey>(), Is.EqualTo("Alpha"));
            Assert.That(container.ResolveKeyed<string, SecondaryKey>(), Is.EqualTo("Beta"));
            Assert.That(container.ResolveKeyed<int, PrimaryKey>(), Is.EqualTo(10));
            Assert.That(container.ResolveKeyed<int, SecondaryKey>(), Is.EqualTo(20));
        }

        [Test]
        public void TestBindKeyed_MixedWithNonKeyedAndGeneratedConsumer_ResolvesAll()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<KeyedStorageConsumer>().Default().FromConstructor();
                b.Bind<IStorage, CloudStorage>().Default().FromConstructor();
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Primary"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("Secondary"));
            }).Build();

            var consumer = container.Resolve<KeyedStorageConsumer>();
            var direct = container.Resolve<IStorage>();
            var all = container.ResolveAll<IStorage>();

            Assert.That(consumer.Primary.Name, Is.EqualTo("Primary"));
            Assert.That(consumer.Secondary.Name, Is.EqualTo("Secondary"));
            Assert.That(direct, Is.TypeOf<CloudStorage>());
            Assert.That(all, Has.Count.EqualTo(3));
        }

        [Test]
        public void TestBindKeyed_LifecycleInvokedOnceAndDisposedOnce()
        {
            int createCountA = 0;
            int createCountB = 0;
            LifecycleTrackingStorage instanceA;
            LifecycleTrackingStorage instanceB;

            using (var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, LifecycleTrackingStorage, PrimaryKey>()
                    .FromMethod(_ =>
                    {
                        createCountA++;
                        return new LifecycleTrackingStorage("Primary");
                    })
                    .Inject((o, _) => ((LifecycleTrackingStorage)o).InjectCount++)
                    .Initialize((o, _) => ((LifecycleTrackingStorage)o).InitializeCount++);

                b.BindKeyed<IStorage, LifecycleTrackingStorage, SecondaryKey>()
                    .FromMethod(_ =>
                    {
                        createCountB++;
                        return new LifecycleTrackingStorage("Secondary");
                    })
                    .Inject((o, _) => ((LifecycleTrackingStorage)o).InjectCount++)
                    .Initialize((o, _) => ((LifecycleTrackingStorage)o).InitializeCount++)
                    .SkipDisposable();
            }).Build())
            {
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
            }

            Assert.That(instanceA.DisposeCount, Is.EqualTo(1));
            Assert.That(instanceB.DisposeCount, Is.EqualTo(0));
        }

        [Test]
        public void TestBindKeyed_ParentAndChildContainerInheritanceAndOverride()
        {
            using var parent = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("ParentPrimary"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>()
                    .FromMethod(_ => new ConfigurableStorage("ParentSecondary"));
            }).Build();

            using var child = new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
                })
                .Build();

            Assert.That(child.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<CloudStorage>());
            Assert.That(child.ResolveKeyed<IStorage, SecondaryKey>().Name, Is.EqualTo("ParentSecondary"));
            Assert.That(parent.ResolveKeyed<IStorage, PrimaryKey>().Name, Is.EqualTo("ParentPrimary"));
        }

        [Test]
        public void TestBindKeyed_SameConcreteKeyedDependencyChainAndCycleDetection()
        {
            using var validContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ChainedStorage, PrimaryKey>()
                    .FromMethod(c => new ChainedStorage("Primary", c.ResolveKeyed<ChainedStorage, SecondaryKey>()));
                b.BindKeyed<ChainedStorage, SecondaryKey>()
                    .FromMethod(_ => new ChainedStorage("Secondary"));
            }).Build();

            var primary = validContainer.ResolveKeyed<ChainedStorage, PrimaryKey>();
            var secondary = validContainer.ResolveKeyed<ChainedStorage, SecondaryKey>();
            Assert.That(primary.Name, Is.EqualTo("Primary"));
            Assert.That(primary.Next, Is.SameAs(secondary));

            Assert.Throws<InvalidOperationException>(() =>
            {
                using var _ = new DiContainerBindings().Install(b =>
                {
                    b.BindKeyed<ChainedStorage, PrimaryKey>()
                        .FromMethod(c => new ChainedStorage("Self", c.ResolveKeyed<ChainedStorage, PrimaryKey>()));
                }).Build();
            });

            Assert.Throws<InvalidOperationException>(() =>
            {
                using var _ = new DiContainerBindings().Install(b =>
                {
                    b.BindKeyed<ChainedStorage, PrimaryKey>()
                        .FromMethod(c => new ChainedStorage("A", c.ResolveKeyed<ChainedStorage, SecondaryKey>()));
                    b.BindKeyed<ChainedStorage, SecondaryKey>()
                        .FromMethod(c => new ChainedStorage("B", c.ResolveKeyed<ChainedStorage, PrimaryKey>()));
                }).Build();
            });
        }
    }
}
