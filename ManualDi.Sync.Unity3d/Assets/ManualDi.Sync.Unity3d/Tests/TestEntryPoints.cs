#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ManualDi.Sync.Unity3d.Tests.PlayMode
{
    public class TestEntryPoints
    {
        private sealed class TestData
        {
            public string Value { get; }

            public TestData(string value)
            {
                Value = value;
            }
        }

        private sealed class TestContext
        {
            public string Value { get; }

            public TestContext(string value)
            {
                Value = value;
            }
        }

        private sealed class TestInstallerData : IInstaller
        {
            private readonly InstallDelegate _install;

            public TestInstallerData(InstallDelegate install)
            {
                _install = install;
            }

            public void Install(DiContainerBindings bindings)
            {
                _install.Invoke(bindings);
            }
        }

        private sealed class TestMonoBehaviourRootEntryPoint : MonoBehaviourRootEntryPoint
        {
            public InstallDelegate? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }
        }

        private sealed class TestMonoBehaviourSubordinateDataEntryPoint : MonoBehaviourSubordinateEntryPoint<TestData>
        {
            public Action<TestData?, DiContainerBindings>? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(Data, b);
            }
        }

        private sealed class TestMonoBehaviourSubordinateInstallerEntryPoint : MonoBehaviourSubordinateEntryPoint<TestInstallerData>
        {
            public InstallDelegate? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }
        }

        private sealed class TestMonoBehaviourSubordinateDataContextEntryPoint : MonoBehaviourSubordinateEntryPoint<TestData, TestContext>
        {
            public Action<TestData?, DiContainerBindings>? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(Data, b);
            }
        }

        private sealed class TestMonoBehaviourSubordinateInstallerContextEntryPoint : MonoBehaviourSubordinateEntryPoint<TestInstallerData, TestContext>
        {
            public InstallDelegate? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }
        }

        private sealed class TestScriptableObjectRootEntryPoint : ScriptableObjectRootEntryPoint
        {
            public InstallDelegate? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }
        }

        private sealed class TestScriptableObjectSubordinateDataEntryPoint : ScriptableObjectSubordinateEntryPoint<TestData>
        {
            public Action<TestData?, DiContainerBindings>? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(Data, b);
            }
        }

        private sealed class TestScriptableObjectSubordinateInstallerEntryPoint : ScriptableObjectSubordinateEntryPoint<TestInstallerData>
        {
            public InstallDelegate? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }
        }

        private sealed class TestScriptableObjectSubordinateDataContextEntryPoint : ScriptableObjectSubordinateEntryPoint<TestData, TestContext>
        {
            public Action<TestData?, DiContainerBindings>? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(Data, b);
            }
        }

        private sealed class TestScriptableObjectSubordinateInstallerContextEntryPoint : ScriptableObjectSubordinateEntryPoint<TestInstallerData, TestContext>
        {
            public InstallDelegate? OnInstall;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }
        }

        [UnityTest]
        public IEnumerator MonoBehaviourRootEntryPoint_InitializeOnStartTrue_InitializesOnStartAndDisposesOnDestroy()
        {
            var go = new GameObject("RootEntryPoint");
            var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
            var installCount = 0;
            var disposed = false;

            entryPoint.OnInstall = b =>
            {
                installCount++;
                b.Bind<string>().FromInstance("root_value");
                b.QueueDispose(() => disposed = true);
            };

            Assert.That(entryPoint.InitializeOnStart, Is.True);
            Assert.That(entryPoint.IsInitialized, Is.False);
            Assert.That(entryPoint.Container, Is.Null);

            yield return null;

            Assert.That(installCount, Is.EqualTo(1));
            Assert.That(entryPoint.IsInitialized, Is.True);
            Assert.That(entryPoint.Container, Is.Not.Null);
            Assert.That(entryPoint.Container!.Resolve<string>(), Is.EqualTo("root_value"));
            Assert.That(disposed, Is.False);

            Object.Destroy(go);
            yield return null;

            Assert.That(disposed, Is.True);
            Assert.That(entryPoint.Container, Is.Null);
            Assert.That(entryPoint.IsInitialized, Is.False);
        }

        [UnityTest]
        public IEnumerator MonoBehaviourRootEntryPoint_InitializeOnStartFalse_DoesNotInitializeOnStartUntilInitiateCalled()
        {
            var go = new GameObject("RootEntryPointManual");
            var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
            entryPoint.InitializeOnStart = false;
            var installCount = 0;
            var disposed = false;

            entryPoint.OnInstall = b =>
            {
                installCount++;
                b.Bind<string>().FromInstance("manual_root");
                b.QueueDispose(() => disposed = true);
            };

            yield return null;

            Assert.That(installCount, Is.EqualTo(0));
            Assert.That(entryPoint.IsInitialized, Is.False);
            Assert.That(entryPoint.Container, Is.Null);

            entryPoint.Initiate();

            Assert.That(installCount, Is.EqualTo(1));
            Assert.That(entryPoint.IsInitialized, Is.True);
            Assert.That(entryPoint.Container!.Resolve<string>(), Is.EqualTo("manual_root"));

            Object.Destroy(go);
            yield return null;

            Assert.That(disposed, Is.True);
            Assert.That(entryPoint.Container, Is.Null);
            Assert.That(entryPoint.IsInitialized, Is.False);
        }

        [Test]
        public void MonoBehaviourRootEntryPoint_InitiateTwiceAndDisposeLifecycle_BehavesCorrectly()
        {
            var go = new GameObject("RootEntryPointSync");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                entryPoint.InitializeOnStart = false;
                var disposeCount = 0;
                var containerVisibleDuringDispose = false;

                entryPoint.OnInstall = b =>
                {
                    b.QueueDispose(() =>
                    {
                        if (entryPoint.Container is not null)
                        {
                            containerVisibleDuringDispose = true;
                        }
                        disposeCount++;
                    });
                };

                Assert.DoesNotThrow(() => entryPoint.Dispose());
                Assert.That(disposeCount, Is.EqualTo(0));

                entryPoint.Initiate();
                Assert.Throws<InvalidOperationException>(() => entryPoint.Initiate());

                entryPoint.Dispose();
                Assert.That(containerVisibleDuringDispose, Is.True);
                Assert.That(disposeCount, Is.EqualTo(1));
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);

                Assert.DoesNotThrow(() => entryPoint.Dispose());
                Assert.That(disposeCount, Is.EqualTo(1));

                entryPoint.Initiate();
                Assert.That(entryPoint.IsInitialized, Is.True);
                entryPoint.Dispose();
                Assert.That(disposeCount, Is.EqualTo(2));
                Assert.That(entryPoint.Container, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MonoBehaviourSubordinateEntryPoint_TData_NonInstallerData_SetsAndClearsData()
        {
            var go = new GameObject("SubordinateData");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataEntryPoint>();
                var disposed = false;
                TestData? observedDataInInstall = null;

                entryPoint.OnInstall = (data, b) =>
                {
                    observedDataInInstall = data;
                    b.Bind<string>().FromInstance(data!.Value);
                    b.QueueDispose(() => disposed = true);
                };

                Assert.DoesNotThrow(() => entryPoint.Dispose());

                var input = new TestData("sub_value");
                entryPoint.Initiate(input);

                Assert.That(observedDataInInstall, Is.SameAs(input));
                Assert.That(entryPoint.Data, Is.SameAs(input));
                Assert.That(entryPoint.IsInitialized, Is.True);
                Assert.That(entryPoint.Container!.Resolve<string>(), Is.EqualTo("sub_value"));
                Assert.Throws<InvalidOperationException>(() => entryPoint.Initiate(input));

                entryPoint.Dispose();

                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MonoBehaviourSubordinateEntryPoint_TData_InstallerData_InstallsDataBeforeEntryPoint()
        {
            var go = new GameObject("SubordinateInstallerData");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateInstallerEntryPoint>();
                var installOrder = new List<string>();

                var data = new TestInstallerData(b =>
                {
                    installOrder.Add("data");
                    b.Bind<string>().FromInstance("from_data");
                });

                entryPoint.OnInstall = b =>
                {
                    installOrder.Add("entryPoint");
                    b.Bind<TestContext>().FromInstance(new TestContext("from_entry_point"));
                };

                entryPoint.Initiate(data);

                CollectionAssert.AreEqual(new[] { "data", "entryPoint" }, installOrder);
                Assert.That(entryPoint.Container!.Resolve<string>(), Is.EqualTo("from_data"));
                Assert.That(entryPoint.Container!.Resolve<TestContext>().Value, Is.EqualTo("from_entry_point"));

                entryPoint.Dispose();
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.Container, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TDataTContext_LifecycleAndOnDestroy_WorksCorrectly()
        {
            var go = new GameObject("SubordinateContext");
            var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateInstallerContextEntryPoint>();
            var installOrder = new List<string>();
            var disposed = false;

            var data = new TestInstallerData(b =>
            {
                installOrder.Add("data");
                b.Bind<string>().FromInstance("ctx_from_data");
            });

            entryPoint.OnInstall = b =>
            {
                installOrder.Add("entryPoint");
                b.Bind<TestContext>().FromMethod(c => new TestContext(c.Resolve<string>()));
                b.QueueDispose(() => disposed = true);
            };

            Assert.That(entryPoint.IsInitialized, Is.False);
            Assert.That(entryPoint.Context, Is.Null);
            Assert.That(entryPoint.Data, Is.Null);

            var context = entryPoint.Initiate(data);

            CollectionAssert.AreEqual(new[] { "data", "entryPoint" }, installOrder);
            Assert.That(context, Is.Not.Null);
            Assert.That(context.Value, Is.EqualTo("ctx_from_data"));
            Assert.That(entryPoint.Context, Is.SameAs(context));
            Assert.That(entryPoint.Data, Is.SameAs(data));
            Assert.That(entryPoint.IsInitialized, Is.True);
            Assert.That(entryPoint.Container, Is.Not.Null);
            Assert.Throws<InvalidOperationException>(() => entryPoint.Initiate(data));

            Object.Destroy(go);
            yield return null;

            Assert.That(disposed, Is.True);
            Assert.That(entryPoint.Container, Is.Null);
            Assert.That(entryPoint.Data, Is.Null);
            Assert.That(entryPoint.Context, Is.Null);
            Assert.That(entryPoint.IsInitialized, Is.False);
        }

        [Test]
        public void MonoBehaviourSubordinateEntryPoint_TDataTContext_NonInstallerData_AndReInitiate_Works()
        {
            var go = new GameObject("SubordinateDataContext");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataContextEntryPoint>();
                var disposeCount = 0;

                entryPoint.OnInstall = (data, b) =>
                {
                    b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                    b.QueueDispose(() => disposeCount++);
                };

                Assert.DoesNotThrow(() => entryPoint.Dispose());

                var context1 = entryPoint.Initiate(new TestData("first"));
                Assert.That(context1.Value, Is.EqualTo("first"));
                Assert.That(entryPoint.Context, Is.SameAs(context1));

                entryPoint.Dispose();
                Assert.That(disposeCount, Is.EqualTo(1));
                Assert.That(entryPoint.Context, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.Container, Is.Null);

                var context2 = entryPoint.Initiate(new TestData("second"));
                Assert.That(context2.Value, Is.EqualTo("second"));
                Assert.That(entryPoint.Context, Is.SameAs(context2));

                entryPoint.Dispose();
                Assert.That(disposeCount, Is.EqualTo(2));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MonoBehaviourSubordinateEntryPoint_TDataTContext_ViaBaseReference_SetsAndClearsContext()
        {
            var go = new GameObject("SubordinateDataContextBase");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataContextEntryPoint>();
                entryPoint.OnInstall = (data, b) =>
                {
                    b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                };

                MonoBehaviourSubordinateEntryPoint<TestData> asBase = entryPoint;
                asBase.Initiate(new TestData("via_base"));

                Assert.That(entryPoint.IsInitialized, Is.True);
                Assert.That(entryPoint.Context, Is.Not.Null);
                Assert.That(entryPoint.Context!.Value, Is.EqualTo("via_base"));

                asBase.Dispose();

                Assert.That(entryPoint.Context, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ScriptableObjectRootEntryPoint_InitiateAndDispose_ManagesLifecycleAndReInitiate()
        {
            var so = ScriptableObject.CreateInstance<TestScriptableObjectRootEntryPoint>();
            var disposeCount = 0;
            var containerVisibleDuringDispose = false;

            so.OnInstall = b =>
            {
                b.Bind<string>().FromInstance("so_root");
                b.QueueDispose(() =>
                {
                    if (so.Container is not null)
                    {
                        containerVisibleDuringDispose = true;
                    }
                    disposeCount++;
                });
            };

            try
            {
                Assert.That(so.IsInitialized, Is.False);
                Assert.That(so.Container, Is.Null);
                Assert.DoesNotThrow(() => so.Dispose());

                so.Initiate();
                Assert.That(so.IsInitialized, Is.True);
                Assert.That(so.Container!.Resolve<string>(), Is.EqualTo("so_root"));
                Assert.Throws<InvalidOperationException>(() => so.Initiate());

                so.Dispose();
                Assert.That(containerVisibleDuringDispose, Is.True);
                Assert.That(disposeCount, Is.EqualTo(1));
                Assert.That(so.Container, Is.Null);
                Assert.That(so.IsInitialized, Is.False);

                Assert.DoesNotThrow(() => so.Dispose());
                Assert.That(disposeCount, Is.EqualTo(1));

                so.Initiate();
                Assert.That(so.IsInitialized, Is.True);
                so.Dispose();
                Assert.That(disposeCount, Is.EqualTo(2));
                Assert.That(so.Container, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(so);
            }
        }

        [Test]
        public void ScriptableObjectSubordinateEntryPoint_TData_InstallerAndNonInstaller_LifecycleWorks()
        {
            var soInstaller = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateInstallerEntryPoint>();
            var soData = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataEntryPoint>();
            try
            {
                var installOrder = new List<string>();
                var disposedCount = 0;

                var installerData = new TestInstallerData(b =>
                {
                    installOrder.Add("data");
                    b.Bind<string>().FromInstance("so_sub_installer");
                });
                soInstaller.OnInstall = b =>
                {
                    installOrder.Add("entryPoint");
                    b.QueueDispose(() => disposedCount++);
                };

                Assert.DoesNotThrow(() => soInstaller.Dispose());
                soInstaller.Initiate(installerData);

                CollectionAssert.AreEqual(new[] { "data", "entryPoint" }, installOrder);
                Assert.That(soInstaller.Data, Is.SameAs(installerData));
                Assert.That(soInstaller.Container!.Resolve<string>(), Is.EqualTo("so_sub_installer"));
                Assert.Throws<InvalidOperationException>(() => soInstaller.Initiate(installerData));

                soInstaller.Dispose();
                Assert.That(disposedCount, Is.EqualTo(1));
                Assert.That(soInstaller.Data, Is.Null);
                Assert.That(soInstaller.Container, Is.Null);
                Assert.That(soInstaller.IsInitialized, Is.False);

                soData.OnInstall = (data, b) => b.Bind<string>().FromInstance(data!.Value);
                soData.Initiate(new TestData("plain_1"));
                Assert.That(soData.Container!.Resolve<string>(), Is.EqualTo("plain_1"));
                soData.Dispose();
                Assert.That(soData.Data, Is.Null);

                soData.Initiate(new TestData("plain_2"));
                Assert.That(soData.Container!.Resolve<string>(), Is.EqualTo("plain_2"));
                soData.Dispose();
            }
            finally
            {
                Object.DestroyImmediate(soInstaller);
                Object.DestroyImmediate(soData);
            }
        }

        [Test]
        public void ScriptableObjectSubordinateEntryPoint_TDataTContext_InstallerAndNonInstaller_LifecycleWorks()
        {
            var soInstaller = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateInstallerContextEntryPoint>();
            var soData = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataContextEntryPoint>();
            try
            {
                var installOrder = new List<string>();
                var disposedCount = 0;

                var installerData = new TestInstallerData(b =>
                {
                    installOrder.Add("data");
                    b.Bind<string>().FromInstance("so_ctx_value");
                });
                soInstaller.OnInstall = b =>
                {
                    installOrder.Add("entryPoint");
                    b.Bind<TestContext>().FromMethod(c => new TestContext(c.Resolve<string>()));
                    b.QueueDispose(() => disposedCount++);
                };

                Assert.That(soInstaller.IsInitialized, Is.False);
                Assert.That(soInstaller.Context, Is.Null);
                Assert.That(soInstaller.Data, Is.Null);
                Assert.DoesNotThrow(() => soInstaller.Dispose());

                var ctx = soInstaller.Initiate(installerData);
                CollectionAssert.AreEqual(new[] { "data", "entryPoint" }, installOrder);
                Assert.That(ctx.Value, Is.EqualTo("so_ctx_value"));
                Assert.That(soInstaller.Context, Is.SameAs(ctx));
                Assert.That(soInstaller.Data, Is.SameAs(installerData));
                Assert.That(soInstaller.IsInitialized, Is.True);
                Assert.Throws<InvalidOperationException>(() => soInstaller.Initiate(installerData));

                soInstaller.Dispose();
                Assert.That(disposedCount, Is.EqualTo(1));
                Assert.That(soInstaller.Context, Is.Null);
                Assert.That(soInstaller.Data, Is.Null);
                Assert.That(soInstaller.Container, Is.Null);
                Assert.That(soInstaller.IsInitialized, Is.False);

                soData.OnInstall = (data, b) => b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                var ctx1 = soData.Initiate(new TestData("d1"));
                Assert.That(ctx1.Value, Is.EqualTo("d1"));
                soData.Dispose();
                Assert.That(soData.Context, Is.Null);
                Assert.That(soData.Data, Is.Null);

                var ctx2 = soData.Initiate(new TestData("d2"));
                Assert.That(ctx2.Value, Is.EqualTo("d2"));
                soData.Dispose();
            }
            finally
            {
                Object.DestroyImmediate(soInstaller);
                Object.DestroyImmediate(soData);
            }
        }

        [Test]
        public void MonoBehaviourSubordinateEntryPoint_TDataTContext_MissingContext_DisposesContainerAndResetsState()
        {
            var go = new GameObject("SubordinateMissingContext");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataContextEntryPoint>();
                var disposed = false;
                var containerVisibleDuringDispose = false;
                var dataVisibleDuringDispose = false;
                var shouldBindContext = false;

                entryPoint.OnInstall = (data, b) =>
                {
                    if (shouldBindContext)
                    {
                        b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                    }
                    b.QueueDispose(() =>
                    {
                        containerVisibleDuringDispose = entryPoint.Container is not null;
                        dataVisibleDuringDispose = entryPoint.Data is not null;
                        disposed = true;
                    });
                };

                Assert.Throws<InvalidOperationException>(() => entryPoint.Initiate(new TestData("missing")));

                Assert.That(disposed, Is.True);
                Assert.That(containerVisibleDuringDispose, Is.False);
                Assert.That(dataVisibleDuringDispose, Is.True);
                Assert.That(entryPoint.IsInitialized, Is.False);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.Context, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);

                shouldBindContext = true;
                disposed = false;
                var context = entryPoint.Initiate(new TestData("recovered"));
                Assert.That(context.Value, Is.EqualTo("recovered"));
                Assert.That(entryPoint.IsInitialized, Is.True);
                Assert.That(entryPoint.Context, Is.SameAs(context));

                entryPoint.Dispose();
                Assert.That(disposed, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MonoBehaviourSubordinateEntryPoint_TDataTContext_MissingContextAndDisposeThrows_ThrowsAggregateExceptionAndResetsState()
        {
            var go = new GameObject("SubordinateMissingContextDisposeThrows");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataContextEntryPoint>();
                var disposeException = new InvalidOperationException("dispose failed");

                entryPoint.OnInstall = (_, b) =>
                {
                    b.QueueDispose(() => throw disposeException);
                };

                var thrown = Assert.Throws<AggregateException>(() => entryPoint.Initiate(new TestData("missing")))!;
                Assert.That(thrown.InnerExceptions, Has.Count.EqualTo(2));
                Assert.That(thrown.InnerExceptions[0], Is.InstanceOf<InvalidOperationException>());
                Assert.That(thrown.InnerExceptions[1], Is.SameAs(disposeException));
                Assert.That(entryPoint.IsInitialized, Is.False);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.Context, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ScriptableObjectSubordinateEntryPoint_TDataTContext_MissingContext_DisposesContainerAndResetsState()
        {
            var so = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataContextEntryPoint>();
            try
            {
                var disposed = false;
                var containerVisibleDuringDispose = false;
                var dataVisibleDuringDispose = false;
                var shouldBindContext = false;

                so.OnInstall = (data, b) =>
                {
                    if (shouldBindContext)
                    {
                        b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                    }
                    b.QueueDispose(() =>
                    {
                        containerVisibleDuringDispose = so.Container is not null;
                        dataVisibleDuringDispose = so.Data is not null;
                        disposed = true;
                    });
                };

                Assert.Throws<InvalidOperationException>(() => so.Initiate(new TestData("missing")));

                Assert.That(disposed, Is.True);
                Assert.That(containerVisibleDuringDispose, Is.False);
                Assert.That(dataVisibleDuringDispose, Is.True);
                Assert.That(so.IsInitialized, Is.False);
                Assert.That(so.Container, Is.Null);
                Assert.That(so.Context, Is.Null);
                Assert.That(so.Data, Is.Null);

                shouldBindContext = true;
                disposed = false;
                var context = so.Initiate(new TestData("recovered"));
                Assert.That(context.Value, Is.EqualTo("recovered"));
                Assert.That(so.IsInitialized, Is.True);
                Assert.That(so.Context, Is.SameAs(context));

                so.Dispose();
                Assert.That(disposed, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(so);
            }
        }

        [Test]
        public void ScriptableObjectSubordinateEntryPoint_TDataTContext_MissingContextAndDisposeThrows_ThrowsAggregateExceptionAndResetsState()
        {
            var so = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataContextEntryPoint>();
            try
            {
                var disposeException = new InvalidOperationException("dispose failed");

                so.OnInstall = (_, b) =>
                {
                    b.QueueDispose(() => throw disposeException);
                };

                var thrown = Assert.Throws<AggregateException>(() => so.Initiate(new TestData("missing")))!;
                Assert.That(thrown.InnerExceptions, Has.Count.EqualTo(2));
                Assert.That(thrown.InnerExceptions[0], Is.InstanceOf<InvalidOperationException>());
                Assert.That(thrown.InnerExceptions[1], Is.SameAs(disposeException));
                Assert.That(so.IsInitialized, Is.False);
                Assert.That(so.Container, Is.Null);
                Assert.That(so.Context, Is.Null);
                Assert.That(so.Data, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(so);
            }
        }

        [Test]
        public void ScriptableObjectSubordinateEntryPoint_TDataTContext_ViaBaseReference_SetsAndClearsContext()
        {
            var soData = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataContextEntryPoint>();
            try
            {
                soData.OnInstall = (data, b) =>
                {
                    b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                };

                ScriptableObjectSubordinateEntryPoint<TestData> asBase = soData;
                asBase.Initiate(new TestData("so_via_base"));

                Assert.That(soData.IsInitialized, Is.True);
                Assert.That(soData.Context, Is.Not.Null);
                Assert.That(soData.Context!.Value, Is.EqualTo("so_via_base"));

                asBase.Dispose();

                Assert.That(soData.Context, Is.Null);
                Assert.That(soData.Data, Is.Null);
                Assert.That(soData.Container, Is.Null);
                Assert.That(soData.IsInitialized, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(soData);
            }
        }

        [Test]
        public void MonoBehaviourSubordinateEntryPoint_TData_BuildThrows_ResetsDataAndAllowsReInitiate()
        {
            var go = new GameObject("SubordinateBuildThrows");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataEntryPoint>();
                var shouldThrow = true;
                var disposed = false;

                entryPoint.OnInstall = (data, b) =>
                {
                    b.Bind<string>().FromMethod(_ =>
                    {
                        if (shouldThrow)
                        {
                            throw new InvalidOperationException("build failed");
                        }
                        return data!.Value;
                    });
                    b.QueueDispose(() => disposed = true);
                };

                Assert.Throws<InvalidOperationException>(() => entryPoint.Initiate(new TestData("failed")));

                Assert.That(entryPoint.IsInitialized, Is.False);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);

                shouldThrow = false;
                entryPoint.Initiate(new TestData("recovered"));
                Assert.That(entryPoint.IsInitialized, Is.True);
                Assert.That(entryPoint.Container!.Resolve<string>(), Is.EqualTo("recovered"));

                entryPoint.Dispose();
                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.Container, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ScriptableObjectSubordinateEntryPoint_TData_BuildThrows_ResetsDataAndAllowsReInitiate()
        {
            var so = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataEntryPoint>();
            try
            {
                var shouldThrow = true;
                var disposed = false;

                so.OnInstall = (data, b) =>
                {
                    b.Bind<string>().FromMethod(_ =>
                    {
                        if (shouldThrow)
                        {
                            throw new InvalidOperationException("build failed");
                        }
                        return data!.Value;
                    });
                    b.QueueDispose(() => disposed = true);
                };

                Assert.Throws<InvalidOperationException>(() => so.Initiate(new TestData("failed")));

                Assert.That(so.IsInitialized, Is.False);
                Assert.That(so.Container, Is.Null);
                Assert.That(so.Data, Is.Null);

                shouldThrow = false;
                so.Initiate(new TestData("recovered"));
                Assert.That(so.IsInitialized, Is.True);
                Assert.That(so.Container!.Resolve<string>(), Is.EqualTo("recovered"));

                so.Dispose();
                Assert.That(disposed, Is.True);
                Assert.That(so.Data, Is.Null);
                Assert.That(so.Container, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(so);
            }
        }

        [Test]
        public void MonoBehaviourRootEntryPoint_DisposeReentrant_DisposesOnceAndClearsState()
        {
            var go = new GameObject("RootReentrantDispose");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                entryPoint.InitializeOnStart = false;
                var disposeCount = 0;

                entryPoint.OnInstall = b =>
                {
                    b.QueueDispose(() =>
                    {
                        disposeCount++;
                        entryPoint.Dispose();
                    });
                };

                entryPoint.Initiate();
                entryPoint.Dispose();

                Assert.That(disposeCount, Is.EqualTo(1));
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MonoBehaviourRootEntryPoint_DisposeThrows_ClearsStateAndAllowsReInitiate()
        {
            var go = new GameObject("RootDisposeThrows");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                entryPoint.InitializeOnStart = false;
                var shouldThrow = true;

                entryPoint.OnInstall = b =>
                {
                    b.QueueDispose(() =>
                    {
                        if (shouldThrow)
                        {
                            throw new InvalidOperationException("dispose failed");
                        }
                    });
                };

                entryPoint.Initiate();
                Assert.Throws<InvalidOperationException>(() => entryPoint.Dispose());
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);

                shouldThrow = false;
                entryPoint.Initiate();
                Assert.That(entryPoint.IsInitialized, Is.True);
                entryPoint.Dispose();
                Assert.That(entryPoint.Container, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MonoBehaviourSubordinateEntryPoint_DisposeReentrantAndThrows_ClearsStateAndAllowsReInitiate()
        {
            var go = new GameObject("SubordinateDisposeGuards");
            try
            {
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataContextEntryPoint>();
                var disposeCount = 0;
                var shouldThrow = false;

                entryPoint.OnInstall = (data, b) =>
                {
                    b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                    b.QueueDispose(() =>
                    {
                        disposeCount++;
                        entryPoint.Dispose();
                        if (shouldThrow)
                        {
                            throw new InvalidOperationException("dispose failed");
                        }
                    });
                };

                entryPoint.Initiate(new TestData("first"));
                entryPoint.Dispose();

                Assert.That(disposeCount, Is.EqualTo(1));
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.Context, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);

                shouldThrow = true;
                entryPoint.Initiate(new TestData("second"));
                Assert.Throws<InvalidOperationException>(() => entryPoint.Dispose());

                Assert.That(disposeCount, Is.EqualTo(2));
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.Context, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);

                shouldThrow = false;
                entryPoint.Initiate(new TestData("third"));
                Assert.That(entryPoint.IsInitialized, Is.True);
                entryPoint.Dispose();
                Assert.That(disposeCount, Is.EqualTo(3));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ScriptableObjectRootEntryPoint_DisposeReentrantAndThrows_ClearsStateAndAllowsReInitiate()
        {
            var so = ScriptableObject.CreateInstance<TestScriptableObjectRootEntryPoint>();
            try
            {
                var disposeCount = 0;
                var shouldThrow = false;

                so.OnInstall = b =>
                {
                    b.QueueDispose(() =>
                    {
                        disposeCount++;
                        so.Dispose();
                        if (shouldThrow)
                        {
                            throw new InvalidOperationException("dispose failed");
                        }
                    });
                };

                so.Initiate();
                so.Dispose();

                Assert.That(disposeCount, Is.EqualTo(1));
                Assert.That(so.Container, Is.Null);
                Assert.That(so.IsInitialized, Is.False);

                shouldThrow = true;
                so.Initiate();
                Assert.Throws<InvalidOperationException>(() => so.Dispose());

                Assert.That(disposeCount, Is.EqualTo(2));
                Assert.That(so.Container, Is.Null);
                Assert.That(so.IsInitialized, Is.False);

                shouldThrow = false;
                so.Initiate();
                Assert.That(so.IsInitialized, Is.True);
                so.Dispose();
                Assert.That(disposeCount, Is.EqualTo(3));
            }
            finally
            {
                Object.DestroyImmediate(so);
            }
        }

        [Test]
        public void ScriptableObjectSubordinateEntryPoint_DisposeReentrantAndThrows_ClearsStateAndAllowsReInitiate()
        {
            var so = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataContextEntryPoint>();
            try
            {
                var disposeCount = 0;
                var shouldThrow = false;

                so.OnInstall = (data, b) =>
                {
                    b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                    b.QueueDispose(() =>
                    {
                        disposeCount++;
                        so.Dispose();
                        if (shouldThrow)
                        {
                            throw new InvalidOperationException("dispose failed");
                        }
                    });
                };

                so.Initiate(new TestData("first"));
                so.Dispose();

                Assert.That(disposeCount, Is.EqualTo(1));
                Assert.That(so.Container, Is.Null);
                Assert.That(so.Data, Is.Null);
                Assert.That(so.Context, Is.Null);
                Assert.That(so.IsInitialized, Is.False);

                shouldThrow = true;
                so.Initiate(new TestData("second"));
                Assert.Throws<InvalidOperationException>(() => so.Dispose());

                Assert.That(disposeCount, Is.EqualTo(2));
                Assert.That(so.Container, Is.Null);
                Assert.That(so.Data, Is.Null);
                Assert.That(so.Context, Is.Null);
                Assert.That(so.IsInitialized, Is.False);

                shouldThrow = false;
                so.Initiate(new TestData("third"));
                Assert.That(so.IsInitialized, Is.True);
                so.Dispose();
                Assert.That(disposeCount, Is.EqualTo(3));
            }
            finally
            {
                Object.DestroyImmediate(so);
            }
        }
    }
}
