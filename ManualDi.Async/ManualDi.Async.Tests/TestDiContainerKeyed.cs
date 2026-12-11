using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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
            Assert.That(all, Is.EqualTo(new[] { primary1, secondary1 }));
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
            Assert.That(allByApparent, Is.EqualTo(new IStorage[] { primary1, secondary1 }));
            Assert.That(allByConcrete, Is.EqualTo(new[] { primary1, secondary1 }));
        }

        [Test]
        public async Task TestBindKeyed_FromInstance_SameTypeMultipleKeys_ResolvesCorrectValues()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.BindKeyed<string, PrimaryKey>().FromInstance("Alpha");
                b.BindKeyed<string, SecondaryKey>().FromInstance("Beta");
                b.BindKeyed<int, PrimaryKey>().FromInstance(10);
                b.BindKeyed<int, SecondaryKey>().FromInstance(20);
            }).Build(CancellationToken.None);

            Assert.That(container.ResolveKeyed<string, PrimaryKey>(), Is.EqualTo("Alpha"));
            Assert.That(container.ResolveKeyed<string, SecondaryKey>(), Is.EqualTo("Beta"));
            Assert.That(container.ResolveKeyed<int, PrimaryKey>(), Is.EqualTo(10));
            Assert.That(container.ResolveKeyed<int, SecondaryKey>(), Is.EqualTo(20));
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
            Assert.That(all, Has.Count.EqualTo(3));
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
                    .InjectAsync(async (o, _, _) =>
                    {
                        await Task.Yield();
                        ((LifecycleTrackingStorage)o).InjectCount++;
                    })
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
                    .InjectAsync(async (o, _, _) =>
                    {
                        await Task.Yield();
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
    }
}
