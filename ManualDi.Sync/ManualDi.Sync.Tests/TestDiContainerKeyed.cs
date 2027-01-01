using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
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
        public class LoggedConfigurableStorage(string name, LifecycleLog log) : IStorage
        {
            public string Name => name;
            public bool IsInitialized { get; private set; }

            public void Initialize()
            {
                IsInitialized = true;
                log.Events.Add($"{name}.Init");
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
                RequiredInitializedBeforeConsumerInit = ((LoggedConfigurableStorage)RequiredStorage).IsInitialized;
                log.Events.Add("Consumer.Init");
            }
        }

        [ManualDi]
        public class KeyedNullableConsumer([Keyed(typeof(SecondaryKey))] IStorage? storage)
        {
            public IStorage? Storage => storage;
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

            Assert.That(instance1, Is.SameAs(instance2));
            Assert.That(container.WouldResolve<IStorage>(), Is.False);
            Assert.Throws<InvalidOperationException>(() => container.Resolve<IStorage>());
        }

        [Test]
        public void TestResolveKeyed_ReferenceType_ThrowsWhenNotBound()
        {
            using var container = new DiContainerBindings().Build();

            var ex = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, PrimaryKey>());

            Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into null"));
        }

        [Test]
        public void TestResolveKeyed_ThrowsWhenDifferentKeyBound()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();

            var refEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, SecondaryKey>());
            Assert.That(refEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, SecondaryKey>).FullName} injected into null"));
        }

        [Test]
        public void TestResolveKeyed_ThrowsWhenOnlyUnkeyedBound()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, SqlStorage>().Default().FromConstructor();
            }).Build();

            var refEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, PrimaryKey>());
            Assert.That(refEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into null"));
        }

        [Test]
        public void TestResolveKeyed_NestedResolutionFailure_IncludesInjectedIntoType()
        {
            var ex = Assert.Throws<InvalidOperationException>(() =>
            {
                new DiContainerBindings().Install(b =>
                {
                    b.Bind<ManualKeyedConsumer>().FromMethod(c => new ManualKeyedConsumer(c.ResolveKeyed<IStorage, PrimaryKey>()));
                }).Build();
            });

            Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into {typeof(ManualKeyedConsumer).FullName}"));
        }

        [Test]
        public void TestResolveKeyed_SourceGeneratedConstructor_ResolvesAndThrowsWhenMissing()
        {
            using var boundContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<string, PrimaryKey>().FromInstance("123");
                b.Bind<GeneratedKeyedConsumer>().Default().FromConstructor();
            }).Build();

            Assert.That(boundContainer.Resolve<GeneratedKeyedConsumer>().Value, Is.EqualTo("123"));

            var ex = Assert.Throws<InvalidOperationException>(() =>
            {
                new DiContainerBindings().Install(b =>
                {
                    b.BindKeyed<string, SecondaryKey>().FromInstance("456");
                    b.Bind<GeneratedKeyedConsumer>().Default().FromConstructor();
                }).Build();
            });

            Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<string, PrimaryKey>).FullName} injected into {typeof(GeneratedKeyedConsumer).FullName}"));
        }

        [Test]
        public void TestResolveKeyed_ManualDiInjector_ResolvesAndThrowsWhenNotBound()
        {
            using var boundContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();

            var boundTarget = new InjectableKeyedRefTarget();
            ManualDiInjector.Inject(boundTarget, boundContainer);
            Assert.That(boundTarget.Storage, Is.TypeOf<SqlStorage>());

            using var emptyContainer = new DiContainerBindings().Build();

            var refTarget = new InjectableKeyedRefTarget();
            var refEx = Assert.Throws<InvalidOperationException>(() => ManualDiInjector.Inject(refTarget, emptyContainer));
            Assert.That(refEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into null"));
        }

        [Test]
        public void TestResolveKeyed_ParentContainer_ResolvesAndThrowsWhenMissing()
        {
            using var parentContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();

            using var childContainer = new DiContainerBindings()
                .WithParentContainer(parentContainer)
                .Build();

            Assert.That(childContainer.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<SqlStorage>());

            Assert.Throws<InvalidOperationException>(() => childContainer.ResolveKeyed<IStorage, SecondaryKey>());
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
                b.BindKeyed<IStorage, LoggedConfigurableStorage, PrimaryKey>()
                    .Default()
                    .FromMethod(c => new LoggedConfigurableStorage("primary", c.Resolve<LifecycleLog>()));
                b.BindKeyed<IStorage, LoggedConfigurableStorage, SecondaryKey>()
                    .Default()
                    .FromMethod(c => new LoggedConfigurableStorage("secondary", c.Resolve<LifecycleLog>()));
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
            Assert.That(all, Is.Empty);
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
            Assert.That(allByApparent, Is.Empty);
            Assert.That(allByConcrete, Is.Empty);
        }

        [Test]
        public void TestBindKeyed_FromInstance_SameTypeMultipleKeys_ResolvesCorrectValues()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<string, PrimaryKey>().FromInstance("Alpha");
                b.BindKeyed<string, SecondaryKey>().FromInstance("Beta");
            }).Build();

            Assert.That(container.ResolveKeyed<string, PrimaryKey>(), Is.EqualTo("Alpha"));
            Assert.That(container.ResolveKeyed<string, SecondaryKey>(), Is.EqualTo("Beta"));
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
            Assert.That(all, Has.Count.EqualTo(1));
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

        [Test]
        public void TestResolveKeyedNullable_ReturnsInstanceWhenBound()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();

            var result = container.ResolveKeyedNullable<IStorage, PrimaryKey>();

            Assert.That(result, Is.TypeOf<SqlStorage>());
        }

        public struct TertiaryKey { }

        [ManualDi]
        public sealed class GeneratedKeyedCollectionConsumer(
            [Keyed(typeof(PrimaryKey))] IReadOnlyList<IStorage> primaryStorages,
            [Keyed(typeof(SecondaryKey))] List<IStorage>? optionalSecondaryStorages)
        {
            [Keyed(typeof(PrimaryKey))]
            public required IStorage[] RequiredPrimaryArray { get; init; }

            public IReadOnlyList<IStorage> PrimaryStorages => primaryStorages;
            public List<IStorage>? OptionalSecondaryStorages => optionalSecondaryStorages;
            public IStorage[]? InjectedPrimaryArray { get; private set; }

            public void Inject([Keyed(typeof(PrimaryKey))] IStorage[] injectedPrimaryArray)
            {
                InjectedPrimaryArray = injectedPrimaryArray;
            }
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

        [Test]
        public void TestTryResolveKeyed_ResolvesWhenBoundAndReturnsFalseOtherwise()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(new ConfigurableStorage("Unkeyed"));
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();

            Assert.That(container.TryResolveKeyed<IStorage, PrimaryKey>(out var primary), Is.True);
            Assert.That(primary, Is.TypeOf<SqlStorage>());

            Assert.That(container.TryResolveKeyed<IStorage, SecondaryKey>(out var secondary), Is.False);
            Assert.That(secondary, Is.Null);

            Assert.That(container.TryResolveKeyed<SqlStorage, PrimaryKey>(out var wrongApparent), Is.False);
            Assert.That(wrongApparent, Is.Null);
        }

        [Test]
        public void TestTryResolveKeyed_ParentContainer_ResolvesAndRespectsChildOverride()
        {
            using var parent = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, CloudStorage, SecondaryKey>().Default().FromConstructor();
            }).Build();

            using var child = new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
                })
                .Build();

            Assert.That(child.TryResolveKeyed<IStorage, PrimaryKey>(out var primary), Is.True);
            Assert.That(primary, Is.TypeOf<CloudStorage>());

            Assert.That(child.TryResolveKeyed<IStorage, SecondaryKey>(out var secondary), Is.True);
            Assert.That(secondary, Is.TypeOf<CloudStorage>());

            Assert.That(child.TryResolveKeyed<IStorage, TertiaryKey>(out var missing), Is.False);
            Assert.That(missing, Is.Null);
        }

        [Test]
        public void TestWouldResolveKeyed_ChecksKeyAndParentWithoutInvokingFactory()
        {
            bool? wouldResolveDuringEarlyBinding = null;
            bool secondaryFactoryInvokedBeforeCheck = false;
            bool? secondaryInvokedAtCheckTime = null;

            using var parent = new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, CloudStorage>().Default().FromConstructor();
                b.BindKeyed<IStorage, SqlStorage, SecondaryKey>().Default().FromConstructor();
            }).Build();

            using var child = new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.Bind<string>().FromMethod(c =>
                    {
                        wouldResolveDuringEarlyBinding = c.WouldResolveKeyed<IStorage, PrimaryKey>();
                        secondaryInvokedAtCheckTime = secondaryFactoryInvokedBeforeCheck;
                        return "early";
                    });
                    b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>()
                        .FromMethod(_ =>
                        {
                            secondaryFactoryInvokedBeforeCheck = true;
                            return new ConfigurableStorage("Primary");
                        });
                })
                .Build();

            Assert.That(wouldResolveDuringEarlyBinding, Is.True);
            Assert.That(secondaryInvokedAtCheckTime, Is.False);
            Assert.That(child.WouldResolveKeyed<IStorage, PrimaryKey>(), Is.True);
            Assert.That(child.WouldResolveKeyed<IStorage, SecondaryKey>(), Is.True);
            Assert.That(child.WouldResolveKeyed<IStorage, TertiaryKey>(), Is.False);
            Assert.That(parent.WouldResolveKeyed<IStorage, PrimaryKey>(), Is.False);
            Assert.That(parent.WouldResolveKeyed<IStorage, SecondaryKey>(), Is.True);
        }

        [Test]
        public void TestResolveAllKeyed_ResolvesOnlyMatchingKeyInOrderIncludingParent()
        {
            using var parent = new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(new ConfigurableStorage("ParentUnkeyed"));
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ParentPrimary1"));
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ParentPrimary2"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(new ConfigurableStorage("ParentSecondary"));
            }).Build();

            using var child = new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ChildPrimary"));
                    b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ConcretePrimary1"));
                    b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(new ConfigurableStorage("ConcretePrimary2"));
                })
                .Build();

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
        public void TestResolveAllKeyed_GeneratedAndManualDiInjector_InjectsKeyedCollections()
        {
            using var boundContainer = new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(new ConfigurableStorage("Unkeyed"));
                b.Bind<GeneratedKeyedCollectionConsumer>().Default().FromConstructor();
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(new ConfigurableStorage("Sec"));
            }).Build();

            var consumer = boundContainer.Resolve<GeneratedKeyedCollectionConsumer>();
            Assert.That(consumer.PrimaryStorages.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "Cloud" }));
            Assert.That(consumer.RequiredPrimaryArray.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "Cloud" }));
            Assert.That(consumer.InjectedPrimaryArray!.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "Cloud" }));
            Assert.That(consumer.OptionalSecondaryStorages!.Select(s => s.Name), Is.EqualTo(new[] { "Sec" }));

            var target = new InjectableKeyedCollectionTarget();
            ManualDiInjector.Inject(target, boundContainer);
            Assert.That(target.PrimaryStorages!.Select(s => s.Name), Is.EqualTo(new[] { "Sql", "Cloud" }));
            Assert.That(target.SecondaryArray!.Select(s => s.Name), Is.EqualTo(new[] { "Sec" }));

            using var missingOptionalContainer = new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(new ConfigurableStorage("Unkeyed"));
                b.Bind<GeneratedKeyedCollectionConsumer>().Default().FromConstructor();
            }).Build();

            var missingConsumer = missingOptionalContainer.Resolve<GeneratedKeyedCollectionConsumer>();
            Assert.That(missingConsumer.PrimaryStorages, Is.Empty);
            Assert.That(missingConsumer.RequiredPrimaryArray, Is.Empty);
            Assert.That(missingConsumer.InjectedPrimaryArray, Is.Empty);
            Assert.That(missingConsumer.OptionalSecondaryStorages, Is.Null);

            var emptyTarget = new InjectableKeyedCollectionTarget();
            ManualDiInjector.Inject(emptyTarget, missingOptionalContainer);
            Assert.That(emptyTarget.PrimaryStorages, Is.Empty);
            Assert.That(emptyTarget.SecondaryArray, Is.Null);
        }

        [Test]
        public void TestKeyedCollection_GeneratorEmitsResolveAllKeyed_NoDiagnostics()
        {
            const string code = """
                using System.Collections.Generic;
                using ManualDi.Sync;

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
                            [Keyed(typeof(KeyB))] IDep[]? injectOptArr)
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
            Assert.That(diFile, Does.Not.Contain("ResolveAll<global::TestNs.IDep>"));
            Assert.That(diFile, Does.Not.Contain("WouldResolve<global::TestNs.IDep>"));

            var (injGenerated, injDiagnostics) = GeneratorTestHelper.GenerateInjectable(code, LanguageVersion.Preview);
            Assert.That(injDiagnostics, Is.Empty);

            var injFile = injGenerated.Single(x => x.Contains("public static class ") && x.Contains("KeyedCollectionConsumer_Injector"));
            Assert.That(injFile, Does.Contain("container.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyA>()"));
            Assert.That(injFile, Does.Contain("container.WouldResolveKeyed<global::TestNs.IDep, global::TestNs.KeyB>() ? container.ResolveAllKeyed<global::TestNs.IDep, global::TestNs.KeyB>().ToArray() : null"));
            Assert.That(injFile, Does.Not.Contain("ResolveAll<global::TestNs.IDep>"));
            Assert.That(injFile, Does.Not.Contain("WouldResolve<global::TestNs.IDep>"));
        }

        [Test]
        public void TestUnbindKeyed_RemovesKeyedAndAssociatedUnkeyedEntriesWithoutInstantiating()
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

            using var container = bindings.Build();

            Assert.That(brokenFactoryInvoked, Is.False);
            Assert.That(container.WouldResolveKeyed<IStorage, PrimaryKey>(), Is.False);
            Assert.That(container.TryResolveKeyed<IStorage, PrimaryKey>(out var keyed), Is.False);
            Assert.That(keyed, Is.Null);
            Assert.That(container.ResolveKeyedNullable<IStorage, PrimaryKey>(), Is.Null);
            Assert.That(container.ResolveAllKeyed<IStorage, PrimaryKey>(), Is.Empty);
            Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, PrimaryKey>());
            Assert.That(container.WouldResolve<IStorage>(), Is.False);
            Assert.That(container.WouldResolve<SqlStorage>(), Is.False);
        }

        [Test]
        public void TestUnbindKeyed_TwoArgAndMultipleSameKeyBindings_RemovesAllCleanly()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.UnbindKeyed<SqlStorage, PrimaryKey>();

                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(new ConfigurableStorage("A"));
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(new ConfigurableStorage("B"));
                b.UnbindKeyed<IStorage, SecondaryKey>();

                b.UnbindKeyed<IStorage, TertiaryKey>();
            }).Build();

            Assert.That(container.WouldResolveKeyed<SqlStorage, PrimaryKey>(), Is.False);
            Assert.That(container.WouldResolve<SqlStorage>(), Is.False);
            Assert.That(container.WouldResolveKeyed<IStorage, SecondaryKey>(), Is.False);
            Assert.That(container.WouldResolve<IStorage>(), Is.False);
            Assert.That(container.WouldResolve<ConfigurableStorage>(), Is.False);
        }

        [Test]
        public void TestUnbindKeyed_PreservesOtherKeysAndUnkeyedBindingsAcrossAllChainPositions()
        {
            var unkeyedSharedSql = new SqlStorage();
            var s0 = new ConfigurableStorage("0-unkeyed");
            var s1 = new ConfigurableStorage("1-primary-head");
            var s2 = new ConfigurableStorage("2-secondary-middle");
            var s3 = new ConfigurableStorage("3-tertiary-tail");

            using var container1 = new DiContainerBindings().Install(b =>
            {
                b.Bind<SqlStorage>().FromInstance(unkeyedSharedSql);
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(s1);
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(s2);
                b.BindKeyed<IStorage, ConfigurableStorage, TertiaryKey>().FromInstance(s3);

                b.UnbindKeyed<IStorage, PrimaryKey>();
                b.UnbindKeyed<IStorage, TertiaryKey>();
                b.BindAll<IStorage, ConfigurableStorage>().FromInstance(s0);
            }).Build();

            Assert.That(container1.Resolve<SqlStorage>(), Is.SameAs(unkeyedSharedSql));
            Assert.That(container1.WouldResolveKeyed<IStorage, PrimaryKey>(), Is.False);
            Assert.That(container1.WouldResolveKeyed<IStorage, TertiaryKey>(), Is.False);
            Assert.That(container1.ResolveKeyed<IStorage, SecondaryKey>(), Is.SameAs(s2));
            Assert.That(container1.ResolveAll<IStorage>(), Is.EqualTo(new IStorage[] { s0 }));
            Assert.That(container1.ResolveAll<ConfigurableStorage>(), Is.EqualTo(new[] { s0 }));

            using var container2 = new DiContainerBindings().Install(b =>
            {
                b.BindAll<IStorage, ConfigurableStorage>().FromInstance(s0);
                b.BindKeyed<IStorage, ConfigurableStorage, PrimaryKey>().FromInstance(s1);
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(s2);
                b.BindKeyed<IStorage, ConfigurableStorage, TertiaryKey>().FromInstance(s3);

                b.UnbindKeyed<IStorage, SecondaryKey>();
            }).Build();

            Assert.That(container2.WouldResolveKeyed<IStorage, SecondaryKey>(), Is.False);
            Assert.That(container2.ResolveKeyed<IStorage, PrimaryKey>(), Is.SameAs(s1));
            Assert.That(container2.ResolveKeyed<IStorage, TertiaryKey>(), Is.SameAs(s3));
            Assert.That(container2.ResolveAll<IStorage>(), Is.EqualTo(new IStorage[] { s0 }));
            Assert.That(container2.ResolveAll<ConfigurableStorage>(), Is.EqualTo(new[] { s0 }));
        }

        [Test]
        public void TestUnbindKeyed_WithParentContainer_FallsBackToParentWithoutMutatingParent()
        {
            using var parent = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();

            using var child = new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.BindKeyed<IStorage, CloudStorage, PrimaryKey>().Default().FromConstructor();
                    b.UnbindKeyed<IStorage, PrimaryKey>();
                })
                .Build();

            Assert.That(parent.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<SqlStorage>());
            Assert.That(child.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<SqlStorage>());
            Assert.That(child.WouldResolve<CloudStorage>(), Is.False);
        }

        [Test]
        public void TestRebindKeyed_ReplacesExistingAndPreservesOtherKeys()
        {
            var brokenFactoryInvoked = false;

            using var container = new DiContainerBindings().Install(b =>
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

                b.RebindKeyed<string, TertiaryKey>().FromInstance("FreshRebind");
            }).Build();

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
        public void TestBindKeyed_TwoArg_ThrowsWhenNotBoundOrDifferentKeyOrOnlyUnkeyed()
        {
            using var emptyContainer = new DiContainerBindings().Build();
            var unboundEx = Assert.Throws<InvalidOperationException>(() => emptyContainer.ResolveKeyed<SqlStorage, PrimaryKey>());
            Assert.That(unboundEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<SqlStorage, PrimaryKey>).FullName} injected into null"));
            Assert.That(emptyContainer.ResolveKeyedNullable<SqlStorage, PrimaryKey>(), Is.Null);

            using var singleKeyContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();
            var wrongKeyEx = Assert.Throws<InvalidOperationException>(() => singleKeyContainer.ResolveKeyed<SqlStorage, SecondaryKey>());
            Assert.That(wrongKeyEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<SqlStorage, SecondaryKey>).FullName} injected into null"));
            Assert.That(singleKeyContainer.ResolveKeyedNullable<SqlStorage, SecondaryKey>(), Is.Null);

            using var unkeyedOnlyContainer = new DiContainerBindings().Install(b =>
            {
                b.Bind<SqlStorage>().Default().FromConstructor();
            }).Build();
            var unkeyedEx = Assert.Throws<InvalidOperationException>(() => unkeyedOnlyContainer.ResolveKeyed<SqlStorage, PrimaryKey>());
            Assert.That(unkeyedEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<SqlStorage, PrimaryKey>).FullName} injected into null"));
            Assert.That(unkeyedOnlyContainer.ResolveKeyedNullable<SqlStorage, PrimaryKey>(), Is.Null);
        }

        [Test]
        public void TestBindKeyed_ThreeArg_DoesNotRegisterConcreteKeyedLookup()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
            }).Build();

            var byKey = container.ResolveKeyed<IStorage, PrimaryKey>();

            Assert.That(byKey, Is.TypeOf<SqlStorage>());
            Assert.That(container.WouldResolve<IStorage>(), Is.False);
            Assert.That(container.WouldResolve<SqlStorage>(), Is.False);
            Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<SqlStorage, PrimaryKey>());
            Assert.That(container.ResolveKeyedNullable<SqlStorage, PrimaryKey>(), Is.Null);
        }

        [Test]
        public void TestBindKeyed_TwoArg_MixedWithUnkeyedAndMultiKey_ResolvesEachAndAll()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<ConfigurableStorage>().FromMethod(_ => new ConfigurableStorage("Unkeyed"));
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromMethod(_ => new ConfigurableStorage("Primary"));
                b.BindKeyed<ConfigurableStorage, SecondaryKey>().FromMethod(_ => new ConfigurableStorage("Secondary"));
            }).Build();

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
        public void TestBindKeyed_TwoArg_DuplicateSameKey_ResolvesFirstForKeyAndAllInResolveAll()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromMethod(_ => new ConfigurableStorage("First"));
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromMethod(_ => new ConfigurableStorage("Second"));
            }).Build();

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
            var missingEx = Assert.Throws<InvalidOperationException>(() => missingFrom.Build());
            Assert.That(missingEx!.Message, Is.EqualTo($"The from delegate for Binding with Concrete type {typeof(SqlStorage)} is null"));

            var nullFactory = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromMethod(_ => null!);
            });
            var nullEx = Assert.Throws<InvalidOperationException>(() => nullFactory.Build());
            Assert.That(nullEx!.Message, Is.EqualTo($"Could not create object for Binding with Concrete type {typeof(ConfigurableStorage)}"));
        }

        private interface IApparent1 { }
        private interface IApparent2 { }
        private interface IApparent3 { }
        private interface IApparent4 { }

        private sealed class MultiApparentService : IApparent1, IApparent2, IApparent3, IApparent4, IDisposable
        {
            public string Name { get; }
            public int InjectCount { get; set; }
            public int InitializeCount { get; set; }
            public int DisposeCount { get; private set; }

            public MultiApparentService(string name)
            {
                Name = name;
            }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class FeatureConfig
        {
            public string Name { get; init; } = "";
        }

        [Test]
        public void TestBindKeyed_IsIsolatedFromUnkeyedLookupsAndDoesNotShadowLaterUnkeyedBind()
        {
            var keyedTwoArg = new ConfigurableStorage("KeyedTwoArg");
            var keyedThreeArg = new ConfigurableStorage("KeyedThreeArg");
            var unkeyed = new ConfigurableStorage("Unkeyed");
            var keyedConfig = new FeatureConfig { Name = "Keyed" };

            using var keyedOnlyContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(keyedTwoArg);
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(keyedThreeArg);
                b.BindKeyed<FeatureConfig, PrimaryKey>().FromInstance(keyedConfig);

                Assert.That(b.TryResolveInstance<FeatureConfig>(out _), Is.False);
                Assert.That(b.ResolveInstanceNullable<FeatureConfig>(), Is.Null);
                Assert.Throws<InvalidOperationException>(() => b.ResolveInstance<FeatureConfig>());
                Assert.That(b.ResolveInstanceKeyed<FeatureConfig, PrimaryKey>(), Is.SameAs(keyedConfig));
            }).Build();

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

            using var nonShadowingContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<ConfigurableStorage, PrimaryKey>().FromInstance(keyedTwoArg);
                b.BindKeyed<IStorage, ConfigurableStorage, SecondaryKey>().FromInstance(keyedThreeArg);
                b.Bind<ConfigurableStorage>().FromInstance(unkeyed);
                b.Bind<IStorage, ConfigurableStorage>().FromInstance(unkeyed);
            }).Build();

            Assert.That(nonShadowingContainer.Resolve<ConfigurableStorage>(), Is.SameAs(unkeyed));
            Assert.That(nonShadowingContainer.Resolve<IStorage>(), Is.SameAs(unkeyed));
            Assert.That(nonShadowingContainer.ResolveKeyed<ConfigurableStorage, PrimaryKey>(), Is.SameAs(keyedTwoArg));
            Assert.That(nonShadowingContainer.ResolveKeyed<IStorage, SecondaryKey>(), Is.SameAs(keyedThreeArg));
        }

        [Test]
        public void TestFromKeyed_ForwardsToUnkeyedAliasesKeyAndSkipsDoubleDispose()
        {
            LifecycleTrackingStorage instance;

            using (var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, LifecycleTrackingStorage, PrimaryKey>()
                    .FromMethod(_ => new LifecycleTrackingStorage("Forwarded"));
                b.Bind<IStorage>().FromKeyed<PrimaryKey>();
                b.BindKeyed<IStorage, SecondaryKey>().FromKeyed<PrimaryKey>();
            }).Build())
            {
                var keyed = container.ResolveKeyed<IStorage, PrimaryKey>();
                var unkeyed = container.Resolve<IStorage>();
                var aliased = container.ResolveKeyed<IStorage, SecondaryKey>();
                instance = (LifecycleTrackingStorage)keyed;

                Assert.That(unkeyed, Is.SameAs(keyed));
                Assert.That(aliased, Is.SameAs(keyed));
                Assert.That(instance.DisposeCount, Is.EqualTo(0));
            }

            Assert.That(instance.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void TestFromKeyed_FromParentContainerDoesNotDisposeParentOnChildDispose_AndThrowsWhenMissing()
        {
            LifecycleTrackingStorage parentInstance;

            using var parent = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, LifecycleTrackingStorage, PrimaryKey>()
                    .FromMethod(_ => new LifecycleTrackingStorage("Parent"));
            }).Build();

            parentInstance = (LifecycleTrackingStorage)parent.ResolveKeyed<IStorage, PrimaryKey>();

            using (var child = new DiContainerBindings()
                .WithParentContainer(parent)
                .Install(b =>
                {
                    b.Bind<IStorage>().FromKeyed<PrimaryKey>();
                })
                .Build())
            {
                Assert.That(child.Resolve<IStorage>(), Is.SameAs(parentInstance));
            }

            Assert.That(parentInstance.DisposeCount, Is.EqualTo(0));

            var missing = new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage>().FromKeyed<PrimaryKey>();
            });
            var ex = Assert.Throws<InvalidOperationException>(() => missing.Build());
            Assert.That(ex!.Message, Does.Contain(typeof(Keyed<IStorage, PrimaryKey>).FullName!));
        }

        [Test]
        public void TestBindKeyed_MultiApparent_SharesSingleInstanceAndLifecycle()
        {
            int createCount2 = 0, createCount3 = 0, createCount4 = 0;
            MultiApparentService svc2, svc3, svc4;

            using (var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IApparent1, IApparent2, MultiApparentService, PrimaryKey>()
                    .FromMethod(_ =>
                    {
                        createCount2++;
                        return new MultiApparentService("Two");
                    })
                    .Inject((o, _) => ((MultiApparentService)o).InjectCount++)
                    .Initialize((o, _) => ((MultiApparentService)o).InitializeCount++);

                b.BindKeyed<IApparent1, IApparent2, IApparent3, MultiApparentService, SecondaryKey>()
                    .FromMethod(_ =>
                    {
                        createCount3++;
                        return new MultiApparentService("Three");
                    })
                    .Inject((o, _) => ((MultiApparentService)o).InjectCount++)
                    .Initialize((o, _) => ((MultiApparentService)o).InitializeCount++);

                b.BindKeyed<IApparent1, IApparent2, IApparent3, IApparent4, MultiApparentService, TertiaryKey>()
                    .FromMethod(_ =>
                    {
                        createCount4++;
                        return new MultiApparentService("Four");
                    })
                    .Inject((o, _) => ((MultiApparentService)o).InjectCount++)
                    .Initialize((o, _) => ((MultiApparentService)o).InitializeCount++);
            }).Build())
            {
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
            }

            Assert.That(svc2.DisposeCount, Is.EqualTo(1));
            Assert.That(svc3.DisposeCount, Is.EqualTo(1));
            Assert.That(svc4.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void TestRebindKeyed_MultiApparent_ReplacesAllApparentKeysAndPreservesOtherKeys()
        {
            var oldFactoryCalled = false;
            var otherKeySvc = new MultiApparentService("OtherKey");
            var new2 = new MultiApparentService("New2");
            var new3 = new MultiApparentService("New3");
            var new4 = new MultiApparentService("New4");

            using var container2 = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IApparent1, IApparent2, MultiApparentService, PrimaryKey>()
                    .FromMethod(_ => { oldFactoryCalled = true; throw new InvalidOperationException("Old 2"); });
                b.BindKeyed<IApparent1, IApparent2, MultiApparentService, SecondaryKey>().FromInstance(otherKeySvc);
                b.RebindKeyed<IApparent1, IApparent2, MultiApparentService, PrimaryKey>().FromInstance(new2);
            }).Build();

            Assert.That(oldFactoryCalled, Is.False);
            Assert.That(container2.ResolveKeyed<IApparent1, PrimaryKey>(), Is.SameAs(new2));
            Assert.That(container2.ResolveKeyed<IApparent2, PrimaryKey>(), Is.SameAs(new2));
            Assert.That(container2.ResolveKeyed<IApparent1, SecondaryKey>(), Is.SameAs(otherKeySvc));

            using var container3 = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IApparent1, IApparent2, IApparent3, MultiApparentService, PrimaryKey>()
                    .FromMethod(_ => { oldFactoryCalled = true; throw new InvalidOperationException("Old 3"); });
                b.BindKeyed<IApparent1, IApparent2, IApparent3, MultiApparentService, SecondaryKey>().FromInstance(otherKeySvc);
                b.RebindKeyed<IApparent1, IApparent2, IApparent3, MultiApparentService, PrimaryKey>().FromInstance(new3);
            }).Build();

            Assert.That(oldFactoryCalled, Is.False);
            Assert.That(container3.ResolveKeyed<IApparent1, PrimaryKey>(), Is.SameAs(new3));
            Assert.That(container3.ResolveKeyed<IApparent2, PrimaryKey>(), Is.SameAs(new3));
            Assert.That(container3.ResolveKeyed<IApparent3, PrimaryKey>(), Is.SameAs(new3));
            Assert.That(container3.ResolveKeyed<IApparent3, SecondaryKey>(), Is.SameAs(otherKeySvc));

            using var container4 = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IApparent1, IApparent2, IApparent3, IApparent4, MultiApparentService, PrimaryKey>()
                    .FromMethod(_ => { oldFactoryCalled = true; throw new InvalidOperationException("Old 4"); });
                b.BindKeyed<IApparent1, IApparent2, IApparent3, IApparent4, MultiApparentService, SecondaryKey>().FromInstance(otherKeySvc);
                b.RebindKeyed<IApparent1, IApparent2, IApparent3, IApparent4, MultiApparentService, PrimaryKey>().FromInstance(new4);
            }).Build();

            Assert.That(oldFactoryCalled, Is.False);
            Assert.That(container4.ResolveKeyed<IApparent1, PrimaryKey>(), Is.SameAs(new4));
            Assert.That(container4.ResolveKeyed<IApparent2, PrimaryKey>(), Is.SameAs(new4));
            Assert.That(container4.ResolveKeyed<IApparent3, PrimaryKey>(), Is.SameAs(new4));
            Assert.That(container4.ResolveKeyed<IApparent4, PrimaryKey>(), Is.SameAs(new4));
            Assert.That(container4.ResolveKeyed<IApparent4, SecondaryKey>(), Is.SameAs(otherKeySvc));
        }

        [Test]
        public void TestResolveInstanceKeyed_LocalFromMethodParentBindingsParentContainerAndIsolation()
        {
            var localConfig = new FeatureConfig { Name = "Local" };
            var secondaryConfig = new FeatureConfig { Name = "Secondary" };
            var unkeyedConfig = new FeatureConfig { Name = "Unkeyed" };
            var parentContainerConfig = new FeatureConfig { Name = "ParentContainer" };

            using var parentContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<FeatureConfig, TertiaryKey>().FromInstance(parentContainerConfig);
            }).Build();

            var rootBindings = new DiContainerBindings().WithParentContainer(parentContainer);
            rootBindings.Bind<FeatureConfig>().FromInstance(unkeyedConfig);
            rootBindings.BindKeyed<FeatureConfig, PrimaryKey>().FromInstance(localConfig);
            rootBindings.BindKeyed<FeatureConfig, SecondaryKey>().FromInstance(secondaryConfig);

            Assert.That(rootBindings.ResolveInstanceKeyed<FeatureConfig, PrimaryKey>(), Is.SameAs(localConfig));
            Assert.That(rootBindings.TryResolveInstanceKeyed<FeatureConfig, PrimaryKey>(out var resolvedPrimary), Is.True);
            Assert.That(resolvedPrimary, Is.SameAs(localConfig));
            Assert.That(rootBindings.ResolveInstanceKeyedNullable<FeatureConfig, PrimaryKey>(), Is.SameAs(localConfig));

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
            Assert.That(leafBindings.ResolveInstanceKeyed<FeatureConfig, SecondaryKey>(), Is.SameAs(secondaryConfig));
            Assert.That(leafBindings.ResolveInstanceKeyed<FeatureConfig, TertiaryKey>(), Is.SameAs(parentContainerConfig));
            Assert.That(leafBindings.ResolveInstance<FeatureConfig>(), Is.SameAs(unkeyedConfig));
        }
    }
}
