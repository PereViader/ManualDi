using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ManualDi.Sync.Tests
{
    public class TestDiContainerKeyed
    {
        public struct PrimaryKey { }
        public struct SecondaryKey { }

        public readonly struct CustomValue
        {
            public int Number { get; }

            public CustomValue(int number)
            {
                Number = number;
            }
        }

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

        private class KeyedValueConsumer
        {
            public KeyedValueConsumer(int value) { }
        }

        [ManualDi]
        public class GeneratedKeyedValueConsumer
        {
            public int Value { get; }

            public GeneratedKeyedValueConsumer([Keyed(typeof(PrimaryKey))] int value)
            {
                Value = value;
            }
        }

        [ManualDiInjectable]
        public class InjectableKeyedValueTarget
        {
            public int Value { get; private set; }

            public void Inject([Keyed(typeof(PrimaryKey))] int value)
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
            var instanceDirect = container.Resolve<IStorage>();

            Assert.That(instance1, Is.SameAs(instance2));
            Assert.That(instance1, Is.SameAs(instanceDirect));
        }

        [Test]
        public void TestBindKeyed_ValueType_ResolvesCorrectValues()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<int, PrimaryKey>().FromInstance(42);
                b.BindKeyed<CustomValue, SecondaryKey>().FromInstance(new CustomValue(7));
            }).Build();

            Assert.That(container.ResolveKeyed<int, PrimaryKey>(), Is.EqualTo(42));
            Assert.That(container.ResolveKeyed<CustomValue, SecondaryKey>().Number, Is.EqualTo(7));
        }

        [Test]
        public void TestBindKeyed_ValueType_DefaultValue_ResolvesDefault()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<int, PrimaryKey>().FromInstance(0);
                b.BindKeyed<CustomValue, SecondaryKey>().FromInstance(default);
            }).Build();

            Assert.That(container.ResolveKeyed<int, PrimaryKey>(), Is.EqualTo(0));
            Assert.That(container.ResolveKeyed<CustomValue, SecondaryKey>(), Is.EqualTo(default(CustomValue)));
        }

        [Test]
        public void TestResolveKeyed_ReferenceType_ThrowsWhenNotBound()
        {
            using var container = new DiContainerBindings().Build();

            var ex = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, PrimaryKey>());

            Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into null"));
        }

        [Test]
        public void TestResolveKeyed_ValueType_ThrowsInvalidOperationExceptionWhenNotBound()
        {
            using var container = new DiContainerBindings().Build();

            var intEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<int, PrimaryKey>());
            Assert.That(intEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<int, PrimaryKey>).FullName} injected into null"));

            var structEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<CustomValue, PrimaryKey>());
            Assert.That(structEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<CustomValue, PrimaryKey>).FullName} injected into null"));
        }

        [Test]
        public void TestResolveKeyed_ThrowsWhenDifferentKeyBound()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<IStorage, SqlStorage, PrimaryKey>().Default().FromConstructor();
                b.BindKeyed<int, PrimaryKey>().FromInstance(42);
            }).Build();

            var refEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, SecondaryKey>());
            Assert.That(refEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, SecondaryKey>).FullName} injected into null"));

            var valEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<int, SecondaryKey>());
            Assert.That(valEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<int, SecondaryKey>).FullName} injected into null"));
        }

        [Test]
        public void TestResolveKeyed_ThrowsWhenOnlyUnkeyedBound()
        {
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<IStorage, SqlStorage>().Default().FromConstructor();
                b.Bind<int>().FromInstance(42);
            }).Build();

            var refEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<IStorage, PrimaryKey>());
            Assert.That(refEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<IStorage, PrimaryKey>).FullName} injected into null"));

            var valEx = Assert.Throws<InvalidOperationException>(() => container.ResolveKeyed<int, PrimaryKey>());
            Assert.That(valEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<int, PrimaryKey>).FullName} injected into null"));
        }

        [Test]
        public void TestResolveKeyed_NestedResolutionFailure_IncludesInjectedIntoType()
        {
            var ex = Assert.Throws<InvalidOperationException>(() =>
            {
                new DiContainerBindings().Install(b =>
                {
                    b.Bind<KeyedValueConsumer>().FromMethod(c => new KeyedValueConsumer(c.ResolveKeyed<int, PrimaryKey>()));
                }).Build();
            });

            Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<int, PrimaryKey>).FullName} injected into {typeof(KeyedValueConsumer).FullName}"));
        }

        [Test]
        public void TestResolveKeyed_SourceGeneratedConstructor_ValueType_ResolvesAndThrowsWhenMissing()
        {
            using var boundContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<int, PrimaryKey>().FromInstance(123);
                b.Bind<GeneratedKeyedValueConsumer>().Default().FromConstructor();
            }).Build();

            Assert.That(boundContainer.Resolve<GeneratedKeyedValueConsumer>().Value, Is.EqualTo(123));

            var ex = Assert.Throws<InvalidOperationException>(() =>
            {
                new DiContainerBindings().Install(b =>
                {
                    b.BindKeyed<int, SecondaryKey>().FromInstance(456);
                    b.Bind<GeneratedKeyedValueConsumer>().Default().FromConstructor();
                }).Build();
            });

            Assert.That(ex!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<int, PrimaryKey>).FullName} injected into {typeof(GeneratedKeyedValueConsumer).FullName}"));
        }

        [Test]
        public void TestResolveKeyed_ManualDiInjector_ValueType_ResolvesAndThrowsWhenNotBound()
        {
            using var boundContainer = new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<int, PrimaryKey>().FromInstance(77);
            }).Build();

            var boundTarget = new InjectableKeyedValueTarget();
            ManualDiInjector.Inject(boundTarget, boundContainer);
            Assert.That(boundTarget.Value, Is.EqualTo(77));

            using var emptyContainer = new DiContainerBindings().Build();

            var valueTarget = new InjectableKeyedValueTarget();
            var valEx = Assert.Throws<InvalidOperationException>(() => ManualDiInjector.Inject(valueTarget, emptyContainer));
            Assert.That(valEx!.Message, Is.EqualTo($"Could not resolve element of type {typeof(Keyed<int, PrimaryKey>).FullName} injected into null"));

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
                b.BindKeyed<int, PrimaryKey>().FromInstance(99);
            }).Build();

            using var childContainer = new DiContainerBindings()
                .WithParentContainer(parentContainer)
                .Build();

            Assert.That(childContainer.ResolveKeyed<IStorage, PrimaryKey>(), Is.TypeOf<SqlStorage>());
            Assert.That(childContainer.ResolveKeyed<int, PrimaryKey>(), Is.EqualTo(99));

            Assert.Throws<InvalidOperationException>(() => childContainer.ResolveKeyed<IStorage, SecondaryKey>());
            Assert.Throws<InvalidOperationException>(() => childContainer.ResolveKeyed<int, SecondaryKey>());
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
    }
}
