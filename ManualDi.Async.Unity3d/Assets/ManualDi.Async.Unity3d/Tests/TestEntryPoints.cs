#nullable enable
using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ManualDi.Async.Unity3d.Tests.PlayMode
{
    public class TestEntryPoints
    {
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

        private sealed class TestMonoBehaviourSubordinateEntryPoint : MonoBehaviourSubordinateEntryPoint<TestInstallerData>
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

        [UnityTest]
        public IEnumerator Destroy_DuringNonCancellableInitiate_DisposesBuiltContainerWithoutLeak()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("TestSubordinate");
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateEntryPoint>();

                var buildStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var releaseBuild = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var disposed = false;

                var data = new TestInstallerData(b =>
                {
                    b.QueueDispose(() => disposed = true);
                    b.Bind<object>().FromMethodAsync(async (_, _) =>
                    {
                        buildStarted.TrySetResult(true);
                        await releaseBuild.Task;
                        return new object();
                    });
                });

                var initTask = entryPoint.Initiate(data, ct).AsTask();
                await buildStarted.Task;

                Object.Destroy(go);
                await Task.Yield();

                Assert.That(disposed, Is.False);
                releaseBuild.TrySetResult(true);

                try
                {
                    await initTask;
                    Assert.Fail("Expected OperationCanceledException");
                }
                catch (OperationCanceledException)
                {
                }

                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator ScriptableObject_ReInitiateAfterDisposeAsync_DisposesSecondContainer()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var so = ScriptableObject.CreateInstance<TestScriptableObjectRootEntryPoint>();
                var disposeCount = 0;
                var containerVisibleDuringDispose = false;

                so.OnInstall = b =>
                {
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
                    await so.Initiate(ct);
                    await so.DisposeAsync();
                    Assert.That(containerVisibleDuringDispose, Is.True);
                    Assert.That(disposeCount, Is.EqualTo(1));
                    Assert.That(so.Container, Is.Null);

                    await so.Initiate(ct);
                    Assert.That(so.IsInitialized, Is.True);
                    await so.DisposeAsync();
                    Assert.That(disposeCount, Is.EqualTo(2));
                    Assert.That(so.Container, Is.Null);
                }
                finally
                {
                    Object.DestroyImmediate(so);
                }
            });
        }

        [UnityTest]
        public IEnumerator ConcurrentDisposeAsync_DisposesContainerOnce()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var so = ScriptableObject.CreateInstance<TestScriptableObjectRootEntryPoint>();
                var disposeStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var releaseDispose = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var disposeCount = 0;

                so.OnInstall = b =>
                {
                    b.QueueAsyncDispose(async () =>
                    {
                        Interlocked.Increment(ref disposeCount);
                        disposeStarted.TrySetResult(true);
                        await releaseDispose.Task;
                    });
                };

                try
                {
                    await so.Initiate(ct);

                    var dispose1 = so.DisposeAsync().AsTask();
                    await disposeStarted.Task;

                    await so.DisposeAsync();
                    releaseDispose.TrySetResult(true);
                    await dispose1;

                    Assert.That(disposeCount, Is.EqualTo(1));
                    Assert.That(so.Container, Is.Null);
                    Assert.That(so.IsInitialized, Is.False);
                }
                finally
                {
                    Object.DestroyImmediate(so);
                }
            });
        }

        [UnityTest]
        public IEnumerator Start_DestroyedDuringInitiate_DoesNotLogUnhandledException()
        {
            yield return TestExtensions.Async(async _ =>
            {
                var go = new GameObject("TestStartCancel");
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();

                var buildStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var disposed = false;

                entryPoint.OnInstall = b =>
                {
                    b.QueueDispose(() => disposed = true);
                    b.Bind<object>().FromMethodAsync(async (_, token) =>
                    {
                        buildStarted.TrySetResult(true);
                        await Task.Delay(Timeout.Infinite, token);
                        return new object();
                    });
                };

                await buildStarted.Task;
                Object.Destroy(go);

                await Task.Yield();
                await Task.Yield();

                Assert.That(disposed, Is.True);
                LogAssert.NoUnexpectedReceived();
            });
        }
    }
}
