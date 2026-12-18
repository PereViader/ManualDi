#nullable enable
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ManualDi.Async.Unity3d.Tests.PlayMode
{
    public class TestInstallers
    {
        private sealed class TestService
        {
            public string Value { get; }

            public TestService(string value)
            {
                Value = value;
            }
        }

        private sealed class TestMonoBehaviourInstaller : MonoBehaviourInstaller
        {
            public string BoundValue = "mono_installer_value";
            public bool Disposed;

            public override void Install(DiContainerBindings b)
            {
                b.Bind<string>().FromMethodAsync(async (_, _) =>
                {
                    await Task.Yield();
                    return BoundValue;
                });
                b.QueueAsyncDispose(() =>
                {
                    Disposed = true;
                    return default;
                });
            }
        }

        private sealed class DependentMonoBehaviourInstaller : MonoBehaviourInstaller
        {
            public override void Install(DiContainerBindings b)
            {
                b.Bind<TestService>()
                    .FromMethod(c => new TestService(c.Resolve<string>()))
                    .DependsOn(d => d.ConstructorDependency<string>());
            }
        }

        private sealed class TestScriptableObjectInstaller : ScriptableObjectInstaller
        {
            public string BoundValue = "so_installer_value";
            public bool Disposed;

            public override void Install(DiContainerBindings b)
            {
                b.Bind<string>().FromMethodAsync(async (_, _) =>
                {
                    await Task.Yield();
                    return BoundValue;
                });
                b.QueueAsyncDispose(() =>
                {
                    Disposed = true;
                    return default;
                });
            }
        }

        private sealed class TestRootEntryPointWithInstallers : MonoBehaviourRootEntryPoint
        {
            public MonoBehaviourInstaller? MonoInstaller;
            public ScriptableObjectInstaller? SoInstaller;

            public override void Install(DiContainerBindings b)
            {
                if (MonoInstaller != null)
                {
                    b.Install(MonoInstaller);
                }

                if (SoInstaller != null)
                {
                    b.Install(SoInstaller);
                }
            }
        }

        [Test]
        public async Task MonoBehaviourInstaller_ImplementsIInstallerAndInstallsAsyncBindings()
        {
            var go = new GameObject("MonoInstaller");
            try
            {
                var installer = go.AddComponent<TestMonoBehaviourInstaller>();
                installer.BoundValue = "hello_mono_async";
                Assert.That(installer, Is.InstanceOf<IInstaller>());

                var container = await new DiContainerBindings().Install(installer).Build(CancellationToken.None);
                Assert.That(container.Resolve<string>(), Is.EqualTo("hello_mono_async"));
                Assert.That(installer.Disposed, Is.False);

                await container.DisposeAsync();
                Assert.That(installer.Disposed, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public async Task MonoBehaviourInstaller_MultipleInstallers_InstalledViaEnumerable()
        {
            var go = new GameObject("MultiMonoInstaller");
            try
            {
                var first = go.AddComponent<TestMonoBehaviourInstaller>();
                first.BoundValue = "chained_async_value";
                var second = go.AddComponent<DependentMonoBehaviourInstaller>();

                IInstaller[] installers = { first, second };
                await using var container = await new DiContainerBindings().Install((IEnumerable<IInstaller>)installers).Build(CancellationToken.None);

                Assert.That(container.Resolve<TestService>().Value, Is.EqualTo("chained_async_value"));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public async Task ScriptableObjectInstaller_ImplementsIInstallerAndInstallsAsyncBindings()
        {
            var installer = ScriptableObject.CreateInstance<TestScriptableObjectInstaller>();
            try
            {
                installer.BoundValue = "hello_so_async";
                Assert.That(installer, Is.InstanceOf<IInstaller>());

                var container = await new DiContainerBindings().Install(installer).Build(CancellationToken.None);
                Assert.That(container.Resolve<string>(), Is.EqualTo("hello_so_async"));
                Assert.That(installer.Disposed, Is.False);

                await container.DisposeAsync();
                Assert.That(installer.Disposed, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(installer);
            }
        }

        [Test]
        public async Task Installers_UsedTogetherInMonoBehaviourRootEntryPoint_ResolveAndDispose()
        {
            var go = new GameObject("EntryPointWithInstallers");
            var soInstaller = ScriptableObject.CreateInstance<TestScriptableObjectInstaller>();
            try
            {
                soInstaller.BoundValue = "from_so_async_installer";
                var dependentMonoInstaller = go.AddComponent<DependentMonoBehaviourInstaller>();
                var entryPoint = go.AddComponent<TestRootEntryPointWithInstallers>();
                entryPoint.InitializeOnStart = false;
                entryPoint.SoInstaller = soInstaller;
                entryPoint.MonoInstaller = dependentMonoInstaller;

                await entryPoint.Initiate(CancellationToken.None);
                Assert.That(entryPoint.Container!.Resolve<TestService>().Value, Is.EqualTo("from_so_async_installer"));
                Assert.That(soInstaller.Disposed, Is.False);

                await entryPoint.DisposeAsync();
                Assert.That(soInstaller.Disposed, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(soInstaller);
            }
        }
    }
}
