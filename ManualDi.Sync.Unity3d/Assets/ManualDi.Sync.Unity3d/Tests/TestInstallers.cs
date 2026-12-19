#nullable enable
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ManualDi.Sync.Unity3d.Tests.PlayMode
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
                b.Bind<string>().FromInstance(BoundValue);
                b.QueueDispose(() => Disposed = true);
            }
        }

        private sealed class DependentMonoBehaviourInstaller : MonoBehaviourInstaller
        {
            public override void Install(DiContainerBindings b)
            {
                b.Bind<TestService>().FromMethod(c => new TestService(c.Resolve<string>()));
            }
        }

        private sealed class TestScriptableObjectInstaller : ScriptableObjectInstaller
        {
            public string BoundValue = "so_installer_value";
            public bool Disposed;

            public override void Install(DiContainerBindings b)
            {
                b.Bind<string>().FromInstance(BoundValue);
                b.QueueDispose(() => Disposed = true);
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
        public void MonoBehaviourInstaller_ImplementsIInstallerAndInstallsBindings()
        {
            var go = new GameObject("MonoInstaller");
            try
            {
                var installer = go.AddComponent<TestMonoBehaviourInstaller>();
                installer.BoundValue = "hello_mono";
                Assert.That(installer, Is.InstanceOf<IInstaller>());

                var container = new DiContainerBindings().Install(installer).Build();
                Assert.That(container.Resolve<string>(), Is.EqualTo("hello_mono"));
                Assert.That(installer.Disposed, Is.False);

                container.Dispose();
                Assert.That(installer.Disposed, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MonoBehaviourInstaller_MultipleInstallers_InstalledViaEnumerable()
        {
            var go = new GameObject("MultiMonoInstaller");
            try
            {
                var first = go.AddComponent<TestMonoBehaviourInstaller>();
                first.BoundValue = "chained_value";
                var second = go.AddComponent<DependentMonoBehaviourInstaller>();

                IInstaller[] installers = { first, second };
                using var container = new DiContainerBindings().Install((IEnumerable<IInstaller>)installers).Build();

                Assert.That(container.Resolve<TestService>().Value, Is.EqualTo("chained_value"));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ScriptableObjectInstaller_ImplementsIInstallerAndInstallsBindings()
        {
            var installer = ScriptableObject.CreateInstance<TestScriptableObjectInstaller>();
            try
            {
                installer.BoundValue = "hello_so";
                Assert.That(installer, Is.InstanceOf<IInstaller>());

                var container = new DiContainerBindings().Install(installer).Build();
                Assert.That(container.Resolve<string>(), Is.EqualTo("hello_so"));
                Assert.That(installer.Disposed, Is.False);

                container.Dispose();
                Assert.That(installer.Disposed, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(installer);
            }
        }

        [Test]
        public void Installers_UsedTogetherInMonoBehaviourRootEntryPoint_ResolveAndDispose()
        {
            var go = new GameObject("EntryPointWithInstallers");
            var soInstaller = ScriptableObject.CreateInstance<TestScriptableObjectInstaller>();
            try
            {
                soInstaller.BoundValue = "from_so_installer";
                var dependentMonoInstaller = go.AddComponent<DependentMonoBehaviourInstaller>();
                var entryPoint = go.AddComponent<TestRootEntryPointWithInstallers>();
                entryPoint.InitializeOnStart = false;
                entryPoint.SoInstaller = soInstaller;
                entryPoint.MonoInstaller = dependentMonoInstaller;

                entryPoint.Initiate();
                Assert.That(entryPoint.Container!.Resolve<TestService>().Value, Is.EqualTo("from_so_installer"));
                Assert.That(soInstaller.Disposed, Is.False);

                entryPoint.Dispose();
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
