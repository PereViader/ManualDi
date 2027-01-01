#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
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
            public Func<ValueTask<IDiContainer>, ValueTask<IDiContainer>>? OnInitiateWrapper;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }

            protected override ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
            {
                return OnInitiateWrapper is not null ? OnInitiateWrapper(task) : base.InitiateWrapper(task);
            }
        }

        private sealed class TestMonoBehaviourSubordinateEntryPoint : MonoBehaviourSubordinateEntryPoint<TestInstallerData>
        {
            public InstallDelegate? OnInstall;
            public Func<ValueTask<IDiContainer>, ValueTask<IDiContainer>>? OnInitiateWrapper;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }

            protected override ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
            {
                return OnInitiateWrapper is not null ? OnInitiateWrapper(task) : base.InitiateWrapper(task);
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
            public Func<ValueTask<IDiContainer>, ValueTask<IDiContainer>>? OnInitiateWrapper;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }

            protected override ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
            {
                return OnInitiateWrapper is not null ? OnInitiateWrapper(task) : base.InitiateWrapper(task);
            }
        }

        private sealed class TestScriptableObjectRootEntryPoint : ScriptableObjectRootEntryPoint
        {
            public InstallDelegate? OnInstall;
            public Func<ValueTask<IDiContainer>, ValueTask<IDiContainer>>? OnInitiateWrapper;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }

            protected override ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
            {
                return OnInitiateWrapper is not null ? OnInitiateWrapper(task) : base.InitiateWrapper(task);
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
            public Func<ValueTask<IDiContainer>, ValueTask<IDiContainer>>? OnInitiateWrapper;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }

            protected override ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
            {
                return OnInitiateWrapper is not null ? OnInitiateWrapper(task) : base.InitiateWrapper(task);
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
            public Func<ValueTask<IDiContainer>, ValueTask<IDiContainer>>? OnInitiateWrapper;

            public override void Install(DiContainerBindings b)
            {
                OnInstall?.Invoke(b);
            }

            protected override ValueTask<IDiContainer> InitiateWrapper(ValueTask<IDiContainer> task)
            {
                return OnInitiateWrapper is not null ? OnInitiateWrapper(task) : base.InitiateWrapper(task);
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
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TData_DestroyDuringCancellableInitiate_CancelsBuildAndSkipsSubsequentBindings()
        {
            yield return TestExtensions.Async(async ct =>
            {
                using var externalCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var go = new GameObject("TestSubordinateCancellableDestroy");
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateEntryPoint>();

                var buildStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var subsequentBindingRan = false;
                var disposed = false;

                var data = new TestInstallerData(b =>
                {
                    b.QueueDispose(() => disposed = true);
                    b.Bind<object>().FromMethodAsync(async (_, token) =>
                    {
                        buildStarted.TrySetResult(true);
                        await Task.Delay(Timeout.Infinite, token);
                        return new object();
                    });
                    b.Bind<string>().FromMethodAsync(async (_, _) =>
                    {
                        subsequentBindingRan = true;
                        await Task.Yield();
                        return "should_not_run";
                    });
                });

                var initTask = entryPoint.Initiate(data, externalCts.Token).AsTask();
                await buildStarted.Task;

                Object.Destroy(go);

                try
                {
                    await initTask;
                    Assert.Fail("Expected OperationCanceledException");
                }
                catch (OperationCanceledException)
                {
                }

                Assert.That(subsequentBindingRan, Is.False);
                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
                Assert.That(externalCts.IsCancellationRequested, Is.False);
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

        [UnityTest]
        public IEnumerator MonoBehaviourRootEntryPoint_InitializeOnStartTrue_InitializesOnStartAndDisposesOnDestroy()
        {
            yield return TestExtensions.Async(async _ =>
            {
                var go = new GameObject("TestStartInit");
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                var disposed = false;

                entryPoint.OnInstall = b =>
                {
                    b.Bind<string>().FromMethodAsync(async (_, _) =>
                    {
                        await Task.Yield();
                        return "async_root_value";
                    });
                    b.QueueDispose(() => disposed = true);
                };

                Assert.That(entryPoint.InitializeOnStart, Is.True);
                Assert.That(entryPoint.IsInitialized, Is.False);
                Assert.That(entryPoint.Container, Is.Null);

                while (!entryPoint.IsInitialized)
                {
                    await Task.Yield();
                }

                Assert.That(entryPoint.Container!.Resolve<string>(), Is.EqualTo("async_root_value"));
                Assert.That(disposed, Is.False);

                Object.Destroy(go);
                await Task.Yield();
                await Task.Yield();

                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourRootEntryPoint_InitializeOnStartFalse_DoesNotInitializeOnStartUntilInitiateCalled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("TestRootManual");
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                entryPoint.InitializeOnStart = false;
                var installCount = 0;
                var disposed = false;

                entryPoint.OnInstall = b =>
                {
                    installCount++;
                    b.Bind<string>().FromInstance("manual_async_root");
                    b.QueueDispose(() => disposed = true);
                };

                await Task.Yield();
                await Task.Yield();

                Assert.That(installCount, Is.EqualTo(0));
                Assert.That(entryPoint.IsInitialized, Is.False);
                Assert.That(entryPoint.Container, Is.Null);

                await entryPoint.Initiate(ct);

                Assert.That(installCount, Is.EqualTo(1));
                Assert.That(entryPoint.IsInitialized, Is.True);
                Assert.That(entryPoint.Container!.Resolve<string>(), Is.EqualTo("manual_async_root"));

                Object.Destroy(go);
                await Task.Yield();
                await Task.Yield();

                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourRootEntryPoint_InitiateTwice_InitiateWrapper_AndReInitiate_Work()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("TestRootWrapper");
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                entryPoint.InitializeOnStart = false;
                var events = new List<string>();
                var disposeCount = 0;

                try
                {
                    entryPoint.OnInstall = b =>
                    {
                        b.Bind<string>().FromInstance("wrapped_root");
                        b.QueueDispose(() => disposeCount++);
                    };
                    entryPoint.OnInitiateWrapper = async task =>
                    {
                        events.Add("before");
                        var container = await task;
                        Assert.That(entryPoint.Container, Is.Null);
                        events.Add("after:" + container.Resolve<string>());
                        return container;
                    };

                    await entryPoint.DisposeAsync();
                    Assert.That(disposeCount, Is.EqualTo(0));

                    await entryPoint.Initiate(ct);
                    CollectionAssert.AreEqual(new[] { "before", "after:wrapped_root" }, events);

                    try
                    {
                        await entryPoint.Initiate(ct);
                        Assert.Fail("Expected InvalidOperationException");
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    await entryPoint.DisposeAsync();
                    Assert.That(disposeCount, Is.EqualTo(1));
                    Assert.That(entryPoint.IsInitialized, Is.False);

                    await entryPoint.Initiate(ct);
                    Assert.That(entryPoint.IsInitialized, Is.True);
                    await entryPoint.DisposeAsync();
                    Assert.That(disposeCount, Is.EqualTo(2));
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourRootEntryPoint_DestroyDuringNonCancellableInitiate_DisposesBuiltContainerWithoutLeak()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("TestRootCancelLeak");
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                entryPoint.InitializeOnStart = false;

                var buildStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var releaseBuild = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var disposed = false;

                entryPoint.OnInstall = b =>
                {
                    b.QueueDispose(() => disposed = true);
                    b.Bind<object>().FromMethodAsync(async (_, _) =>
                    {
                        buildStarted.TrySetResult(true);
                        await releaseBuild.Task;
                        return new object();
                    });
                };

                var initTask = entryPoint.Initiate(ct).AsTask();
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
        public IEnumerator MonoBehaviourRootEntryPoint_DestroyDuringCancellableInitiate_CancelsBuildAndSkipsSubsequentBindings()
        {
            yield return TestExtensions.Async(async ct =>
            {
                using var externalCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var go = new GameObject("TestRootCancellableDestroy");
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                entryPoint.InitializeOnStart = false;

                var buildStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var subsequentBindingRan = false;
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
                    b.Bind<string>().FromMethodAsync(async (_, _) =>
                    {
                        subsequentBindingRan = true;
                        await Task.Yield();
                        return "should_not_run";
                    });
                };

                var initTask = entryPoint.Initiate(externalCts.Token).AsTask();
                await buildStarted.Task;

                Object.Destroy(go);

                try
                {
                    await initTask;
                    Assert.Fail("Expected OperationCanceledException");
                }
                catch (OperationCanceledException)
                {
                }

                Assert.That(subsequentBindingRan, Is.False);
                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
                Assert.That(externalCts.IsCancellationRequested, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourRootEntryPoint_DestroyDuringCancellableInitiate_WithNoneToken_CancelsBuildAndDisposes()
        {
            yield return TestExtensions.Async(async _ =>
            {
                var go = new GameObject("TestRootCancellableDestroyNone");
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                entryPoint.InitializeOnStart = false;

                var buildStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var subsequentBindingRan = false;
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
                    b.Bind<string>().FromMethodAsync(async (_, _) =>
                    {
                        subsequentBindingRan = true;
                        await Task.Yield();
                        return "should_not_run";
                    });
                };

                var initTask = entryPoint.Initiate(CancellationToken.None).AsTask();
                await buildStarted.Task;

                Object.Destroy(go);

                try
                {
                    await initTask;
                    Assert.Fail("Expected OperationCanceledException");
                }
                catch (OperationCanceledException)
                {
                }

                Assert.That(subsequentBindingRan, Is.False);
                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourRootEntryPoint_ExternalCancellationAfterInitiate_CancelsContainerToken()
        {
            yield return TestExtensions.Async(async ct =>
            {
                using var externalCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var go = new GameObject("TestRootExternalCancelAfterInit");
                var entryPoint = go.AddComponent<TestMonoBehaviourRootEntryPoint>();
                entryPoint.InitializeOnStart = false;

                try
                {
                    entryPoint.OnInstall = b => b.Bind<string>().FromInstance("alive");
                    await entryPoint.Initiate(externalCts.Token);

                    var containerCt = entryPoint.Container!.CancellationToken;
                    Assert.That(containerCt.IsCancellationRequested, Is.False);

                    externalCts.Cancel();
                    Assert.That(containerCt.IsCancellationRequested, Is.True);
                }
                finally
                {
                    await entryPoint.DisposeAsync();
                    Object.DestroyImmediate(go);
                }
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TData_InstallerAndNonInstaller_LifecycleWorks()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("TestSubordinateLifecycle");
                try
                {
                    var installerEntryPoint = go.AddComponent<TestMonoBehaviourSubordinateEntryPoint>();
                    var dataEntryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataEntryPoint>();
                    var installOrder = new List<string>();
                    var wrapperEvents = new List<string>();
                    var disposeStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var releaseDispose = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var disposeCount = 0;

                    var installerData = new TestInstallerData(b =>
                    {
                        installOrder.Add("data");
                        b.Bind<string>().FromInstance("sub_data");
                    });
                    installerEntryPoint.OnInstall = b =>
                    {
                        installOrder.Add("entryPoint");
                        b.QueueAsyncDispose(async () =>
                        {
                            Interlocked.Increment(ref disposeCount);
                            disposeStarted.TrySetResult(true);
                            await releaseDispose.Task;
                        });
                    };
                    installerEntryPoint.OnInitiateWrapper = async task =>
                    {
                        wrapperEvents.Add("before");
                        var container = await task;
                        wrapperEvents.Add("after");
                        return container;
                    };

                    await installerEntryPoint.DisposeAsync();
                    await installerEntryPoint.Initiate(installerData, ct);

                    CollectionAssert.AreEqual(new[] { "data", "entryPoint" }, installOrder);
                    CollectionAssert.AreEqual(new[] { "before", "after" }, wrapperEvents);
                    Assert.That(installerEntryPoint.Data, Is.SameAs(installerData));
                    Assert.That(installerEntryPoint.Container!.Resolve<string>(), Is.EqualTo("sub_data"));

                    try
                    {
                        await installerEntryPoint.Initiate(installerData, ct);
                        Assert.Fail("Expected InvalidOperationException");
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    var dispose1 = installerEntryPoint.DisposeAsync().AsTask();
                    await disposeStarted.Task;
                    await installerEntryPoint.DisposeAsync();
                    releaseDispose.TrySetResult(true);
                    await dispose1;

                    Assert.That(disposeCount, Is.EqualTo(1));
                    Assert.That(installerEntryPoint.Data, Is.Null);
                    Assert.That(installerEntryPoint.Container, Is.Null);

                    dataEntryPoint.OnInstall = (d, b) => b.Bind<string>().FromInstance(d!.Value);
                    await dataEntryPoint.Initiate(new TestData("plain_sub"), ct);
                    Assert.That(dataEntryPoint.Container!.Resolve<string>(), Is.EqualTo("plain_sub"));
                    await dataEntryPoint.DisposeAsync();
                    Assert.That(dataEntryPoint.Data, Is.Null);
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TDataTContext_LifecycleAndOnDestroy_Works()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("TestSubordinateContext");
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateInstallerContextEntryPoint>();
                var installOrder = new List<string>();
                var wrapperCalled = false;
                var disposed = false;

                var data = new TestInstallerData(b =>
                {
                    installOrder.Add("data");
                    b.Bind<string>().FromInstance("ctx_value");
                });
                entryPoint.OnInstall = b =>
                {
                    installOrder.Add("entryPoint");
                    b.Bind<TestContext>().FromMethod(c => new TestContext(c.Resolve<string>()));
                    b.QueueDispose(() => disposed = true);
                };
                entryPoint.OnInitiateWrapper = async task =>
                {
                    wrapperCalled = true;
                    return await task;
                };

                var context = await entryPoint.Initiate(data, ct);

                CollectionAssert.AreEqual(new[] { "data", "entryPoint" }, installOrder);
                Assert.That(wrapperCalled, Is.True);
                Assert.That(context.Value, Is.EqualTo("ctx_value"));
                Assert.That(entryPoint.Context, Is.SameAs(context));
                Assert.That(entryPoint.Data, Is.SameAs(data));
                Assert.That(entryPoint.IsInitialized, Is.True);

                try
                {
                    await entryPoint.Initiate(data, ct);
                    Assert.Fail("Expected InvalidOperationException");
                }
                catch (InvalidOperationException)
                {
                }

                Object.Destroy(go);
                await Task.Yield();
                await Task.Yield();

                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.Context, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TDataTContext_NonInstallerData_AndConcurrentDispose_Works()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("TestSubordinateDataContext");
                try
                {
                    var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataContextEntryPoint>();
                    var disposeStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var releaseDispose = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var disposeCount = 0;

                    entryPoint.OnInstall = (data, b) =>
                    {
                        b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                        b.QueueAsyncDispose(async () =>
                        {
                            Interlocked.Increment(ref disposeCount);
                            disposeStarted.TrySetResult(true);
                            await releaseDispose.Task;
                        });
                    };

                    await entryPoint.DisposeAsync();
                    var context1 = await entryPoint.Initiate(new TestData("first_ctx"), ct);
                    Assert.That(context1.Value, Is.EqualTo("first_ctx"));

                    var dispose1 = entryPoint.DisposeAsync().AsTask();
                    await disposeStarted.Task;
                    await entryPoint.DisposeAsync();
                    releaseDispose.TrySetResult(true);
                    await dispose1;

                    Assert.That(disposeCount, Is.EqualTo(1));
                    Assert.That(entryPoint.Context, Is.Null);
                    Assert.That(entryPoint.Data, Is.Null);
                    Assert.That(entryPoint.Container, Is.Null);
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TDataTContext_ViaBaseReference_SetsAndClearsContext()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("TestSubordinateDataContextBase");
                try
                {
                    var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataContextEntryPoint>();
                    entryPoint.OnInstall = (data, b) =>
                    {
                        b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                    };

                    MonoBehaviourSubordinateEntryPoint<TestData> asBase = entryPoint;
                    await asBase.Initiate(new TestData("via_base"), ct);

                    Assert.That(entryPoint.IsInitialized, Is.True);
                    Assert.That(entryPoint.Context, Is.Not.Null);
                    Assert.That(entryPoint.Context!.Value, Is.EqualTo("via_base"));

                    await asBase.DisposeAsync();

                    Assert.That(entryPoint.Context, Is.Null);
                    Assert.That(entryPoint.Data, Is.Null);
                    Assert.That(entryPoint.Container, Is.Null);
                    Assert.That(entryPoint.IsInitialized, Is.False);
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TDataTContext_DestroyDuringNonCancellableInitiate_DisposesWithoutLeak()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("TestSubordinateContextCancel");
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateInstallerContextEntryPoint>();

                var buildStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var releaseBuild = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var disposed = false;

                var data = new TestInstallerData(b =>
                {
                    b.QueueDispose(() => disposed = true);
                    b.Bind<TestContext>().FromMethodAsync(async (_, _) =>
                    {
                        buildStarted.TrySetResult(true);
                        await releaseBuild.Task;
                        return new TestContext("leaked");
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
                Assert.That(entryPoint.Context, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TDataTContext_DestroyDuringCancellableInitiate_CancelsBuildAndSkipsSubsequentBindings()
        {
            yield return TestExtensions.Async(async ct =>
            {
                using var externalCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var go = new GameObject("TestSubordinateContextCancellableDestroy");
                var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateInstallerContextEntryPoint>();

                var buildStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var subsequentBindingRan = false;
                var disposed = false;

                var data = new TestInstallerData(b =>
                {
                    b.QueueDispose(() => disposed = true);
                    b.Bind<TestContext>().FromMethodAsync(async (_, token) =>
                    {
                        buildStarted.TrySetResult(true);
                        await Task.Delay(Timeout.Infinite, token);
                        return new TestContext("should_not_finish");
                    });
                    b.Bind<string>().FromMethodAsync(async (_, _) =>
                    {
                        subsequentBindingRan = true;
                        await Task.Yield();
                        return "should_not_run";
                    });
                });

                var initTask = entryPoint.Initiate(data, externalCts.Token).AsTask();
                await buildStarted.Task;

                Object.Destroy(go);

                try
                {
                    await initTask;
                    Assert.Fail("Expected OperationCanceledException");
                }
                catch (OperationCanceledException)
                {
                }

                Assert.That(subsequentBindingRan, Is.False);
                Assert.That(disposed, Is.True);
                Assert.That(entryPoint.Container, Is.Null);
                Assert.That(entryPoint.Context, Is.Null);
                Assert.That(entryPoint.Data, Is.Null);
                Assert.That(entryPoint.IsInitialized, Is.False);
                Assert.That(externalCts.IsCancellationRequested, Is.False);
            });
        }

        [UnityTest]
        public IEnumerator ScriptableObjectRootEntryPoint_InitiateTwice_InitiateWrapper_AndCancellation_Work()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var so = ScriptableObject.CreateInstance<TestScriptableObjectRootEntryPoint>();
                var wrapperEvents = new List<string>();
                var disposed = false;

                try
                {
                    await so.DisposeAsync();

                    so.OnInstall = b =>
                    {
                        b.Bind<string>().FromInstance("so_root_async");
                        b.QueueDispose(() => disposed = true);
                    };
                    so.OnInitiateWrapper = async task =>
                    {
                        wrapperEvents.Add("before");
                        var container = await task;
                        wrapperEvents.Add("after");
                        return container;
                    };

                    await so.Initiate(ct);
                    CollectionAssert.AreEqual(new[] { "before", "after" }, wrapperEvents);
                    Assert.That(so.Container!.Resolve<string>(), Is.EqualTo("so_root_async"));

                    try
                    {
                        await so.Initiate(ct);
                        Assert.Fail("Expected InvalidOperationException");
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    await so.DisposeAsync();
                    Assert.That(disposed, Is.True);
                    Assert.That(so.IsInitialized, Is.False);

                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var cancelDisposed = false;
                    so.OnInitiateWrapper = null;
                    so.OnInstall = b =>
                    {
                        b.QueueDispose(() => cancelDisposed = true);
                        b.Bind<object>().FromMethodAsync(async (_, token) =>
                        {
                            cts.Cancel();
                            await Task.Delay(Timeout.Infinite, token);
                            return new object();
                        });
                    };

                    try
                    {
                        await so.Initiate(cts.Token);
                        Assert.Fail("Expected OperationCanceledException");
                    }
                    catch (OperationCanceledException)
                    {
                    }

                    Assert.That(cancelDisposed, Is.True);
                    Assert.That(so.IsInitialized, Is.False);
                    Assert.That(so.Container, Is.Null);
                }
                finally
                {
                    Object.DestroyImmediate(so);
                }
            });
        }

        [UnityTest]
        public IEnumerator ScriptableObjectSubordinateEntryPoint_TData_InstallerAndNonInstaller_LifecycleWorks()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var soInstaller = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateInstallerEntryPoint>();
                var soData = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataEntryPoint>();
                try
                {
                    var installOrder = new List<string>();
                    var wrapperCalled = false;
                    var disposeStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var releaseDispose = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var disposeCount = 0;

                    var installerData = new TestInstallerData(b =>
                    {
                        installOrder.Add("data");
                        b.Bind<string>().FromInstance("so_sub_async");
                    });
                    soInstaller.OnInstall = b =>
                    {
                        installOrder.Add("entryPoint");
                        b.QueueAsyncDispose(async () =>
                        {
                            Interlocked.Increment(ref disposeCount);
                            disposeStarted.TrySetResult(true);
                            await releaseDispose.Task;
                        });
                    };
                    soInstaller.OnInitiateWrapper = async task =>
                    {
                        wrapperCalled = true;
                        return await task;
                    };

                    await soInstaller.DisposeAsync();
                    await soInstaller.Initiate(installerData, ct);

                    CollectionAssert.AreEqual(new[] { "data", "entryPoint" }, installOrder);
                    Assert.That(wrapperCalled, Is.True);
                    Assert.That(soInstaller.Data, Is.SameAs(installerData));
                    Assert.That(soInstaller.Container!.Resolve<string>(), Is.EqualTo("so_sub_async"));

                    try
                    {
                        await soInstaller.Initiate(installerData, ct);
                        Assert.Fail("Expected InvalidOperationException");
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    var dispose1 = soInstaller.DisposeAsync().AsTask();
                    await disposeStarted.Task;
                    await soInstaller.DisposeAsync();
                    releaseDispose.TrySetResult(true);
                    await dispose1;

                    Assert.That(disposeCount, Is.EqualTo(1));
                    Assert.That(soInstaller.Data, Is.Null);
                    Assert.That(soInstaller.Container, Is.Null);
                    Assert.That(soInstaller.IsInitialized, Is.False);

                    soData.OnInstall = (d, b) => b.Bind<string>().FromInstance(d!.Value);
                    await soData.Initiate(new TestData("plain_1"), ct);
                    Assert.That(soData.Container!.Resolve<string>(), Is.EqualTo("plain_1"));
                    await soData.DisposeAsync();
                    Assert.That(soData.Data, Is.Null);

                    await soData.Initiate(new TestData("plain_2"), ct);
                    Assert.That(soData.Container!.Resolve<string>(), Is.EqualTo("plain_2"));
                    await soData.DisposeAsync();

                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var cancelDisposed = false;
                    soData.OnInstall = (_, b) =>
                    {
                        b.QueueDispose(() => cancelDisposed = true);
                        b.Bind<string>().FromMethodAsync(async (_, token) =>
                        {
                            cts.Cancel();
                            await Task.Delay(Timeout.Infinite, token);
                            return "cancelled";
                        });
                    };

                    try
                    {
                        await soData.Initiate(new TestData("cancelled"), cts.Token);
                        Assert.Fail("Expected OperationCanceledException");
                    }
                    catch (OperationCanceledException)
                    {
                    }

                    Assert.That(cancelDisposed, Is.True);
                    Assert.That(soData.IsInitialized, Is.False);
                    Assert.That(soData.Container, Is.Null);
                    Assert.That(soData.Data, Is.Null);
                }
                finally
                {
                    Object.DestroyImmediate(soInstaller);
                    Object.DestroyImmediate(soData);
                }
            });
        }

        [UnityTest]
        public IEnumerator ScriptableObjectSubordinateEntryPoint_TDataTContext_InstallerAndNonInstaller_LifecycleWorks()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var soInstaller = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateInstallerContextEntryPoint>();
                var soData = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataContextEntryPoint>();
                try
                {
                    var installOrder = new List<string>();
                    var wrapperCalled = false;
                    var disposeStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var releaseDispose = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var disposeCount = 0;

                    var installerData = new TestInstallerData(b =>
                    {
                        installOrder.Add("data");
                        b.Bind<string>().FromInstance("so_ctx_async");
                    });
                    soInstaller.OnInstall = b =>
                    {
                        installOrder.Add("entryPoint");
                        b.Bind<TestContext>().FromMethod(c => new TestContext(c.Resolve<string>()));
                        b.QueueAsyncDispose(async () =>
                        {
                            Interlocked.Increment(ref disposeCount);
                            disposeStarted.TrySetResult(true);
                            await releaseDispose.Task;
                        });
                    };
                    soInstaller.OnInitiateWrapper = async task =>
                    {
                        wrapperCalled = true;
                        return await task;
                    };

                    await soInstaller.DisposeAsync();
                    var ctx = await soInstaller.Initiate(installerData, ct);

                    CollectionAssert.AreEqual(new[] { "data", "entryPoint" }, installOrder);
                    Assert.That(wrapperCalled, Is.True);
                    Assert.That(ctx.Value, Is.EqualTo("so_ctx_async"));
                    Assert.That(soInstaller.Context, Is.SameAs(ctx));
                    Assert.That(soInstaller.Data, Is.SameAs(installerData));
                    Assert.That(soInstaller.IsInitialized, Is.True);

                    try
                    {
                        await soInstaller.Initiate(installerData, ct);
                        Assert.Fail("Expected InvalidOperationException");
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    var dispose1 = soInstaller.DisposeAsync().AsTask();
                    await disposeStarted.Task;
                    await soInstaller.DisposeAsync();
                    releaseDispose.TrySetResult(true);
                    await dispose1;

                    Assert.That(disposeCount, Is.EqualTo(1));
                    Assert.That(soInstaller.Context, Is.Null);
                    Assert.That(soInstaller.Data, Is.Null);
                    Assert.That(soInstaller.Container, Is.Null);
                    Assert.That(soInstaller.IsInitialized, Is.False);

                    soData.OnInstall = (d, b) => b.Bind<TestContext>().FromInstance(new TestContext(d!.Value));
                    var ctx1 = await soData.Initiate(new TestData("d1"), ct);
                    Assert.That(ctx1.Value, Is.EqualTo("d1"));
                    await soData.DisposeAsync();
                    Assert.That(soData.Context, Is.Null);
                    Assert.That(soData.Data, Is.Null);

                    var ctx2 = await soData.Initiate(new TestData("d2"), ct);
                    Assert.That(ctx2.Value, Is.EqualTo("d2"));
                    await soData.DisposeAsync();

                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var cancelDisposed = false;
                    soData.OnInstall = (_, b) =>
                    {
                        b.QueueDispose(() => cancelDisposed = true);
                        b.Bind<TestContext>().FromMethodAsync(async (_, token) =>
                        {
                            cts.Cancel();
                            await Task.Delay(Timeout.Infinite, token);
                            return new TestContext("cancelled");
                        });
                    };

                    try
                    {
                        await soData.Initiate(new TestData("cancelled"), cts.Token);
                        Assert.Fail("Expected OperationCanceledException");
                    }
                    catch (OperationCanceledException)
                    {
                    }

                    Assert.That(cancelDisposed, Is.True);
                    Assert.That(soData.IsInitialized, Is.False);
                    Assert.That(soData.Container, Is.Null);
                    Assert.That(soData.Data, Is.Null);
                }
                finally
                {
                    Object.DestroyImmediate(soInstaller);
                    Object.DestroyImmediate(soData);
                }
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TDataTContext_MissingContext_DisposesContainerAndResetsState()
        {
            yield return TestExtensions.Async(async ct =>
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

                    try
                    {
                        await entryPoint.Initiate(new TestData("missing"), ct);
                        Assert.Fail("Expected InvalidOperationException");
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    Assert.That(disposed, Is.True);
                    Assert.That(containerVisibleDuringDispose, Is.False);
                    Assert.That(dataVisibleDuringDispose, Is.True);
                    Assert.That(entryPoint.IsInitialized, Is.False);
                    Assert.That(entryPoint.Container, Is.Null);
                    Assert.That(entryPoint.Context, Is.Null);
                    Assert.That(entryPoint.Data, Is.Null);

                    shouldBindContext = true;
                    disposed = false;
                    var context = await entryPoint.Initiate(new TestData("recovered"), ct);
                    Assert.That(context.Value, Is.EqualTo("recovered"));
                    Assert.That(entryPoint.IsInitialized, Is.True);
                    Assert.That(entryPoint.Context, Is.SameAs(context));

                    await entryPoint.DisposeAsync();
                    Assert.That(disposed, Is.True);
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TDataTContext_MissingContextAndDisposeThrows_ThrowsAggregateExceptionAndResetsState()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("SubordinateMissingContextDisposeThrows");
                try
                {
                    var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataContextEntryPoint>();
                    var disposeException = new InvalidOperationException("dispose failed");

                    entryPoint.OnInstall = (_, b) =>
                    {
                        b.QueueAsyncDispose(async () =>
                        {
                            await Task.Yield();
                            throw disposeException;
                        });
                    };

                    AggregateException? thrown = null;
                    try
                    {
                        await entryPoint.Initiate(new TestData("missing"), ct);
                        Assert.Fail("Expected AggregateException");
                    }
                    catch (AggregateException ex)
                    {
                        thrown = ex;
                    }

                    Assert.That(thrown, Is.Not.Null);
                    Assert.That(thrown!.InnerExceptions, Has.Count.EqualTo(2));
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
            });
        }

        [UnityTest]
        public IEnumerator ScriptableObjectSubordinateEntryPoint_TDataTContext_MissingContext_DisposesContainerAndResetsState()
        {
            yield return TestExtensions.Async(async ct =>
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

                    try
                    {
                        await so.Initiate(new TestData("missing"), ct);
                        Assert.Fail("Expected InvalidOperationException");
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    Assert.That(disposed, Is.True);
                    Assert.That(containerVisibleDuringDispose, Is.False);
                    Assert.That(dataVisibleDuringDispose, Is.True);
                    Assert.That(so.IsInitialized, Is.False);
                    Assert.That(so.Container, Is.Null);
                    Assert.That(so.Context, Is.Null);
                    Assert.That(so.Data, Is.Null);

                    shouldBindContext = true;
                    disposed = false;
                    var context = await so.Initiate(new TestData("recovered"), ct);
                    Assert.That(context.Value, Is.EqualTo("recovered"));
                    Assert.That(so.IsInitialized, Is.True);
                    Assert.That(so.Context, Is.SameAs(context));

                    await so.DisposeAsync();
                    Assert.That(disposed, Is.True);
                }
                finally
                {
                    Object.DestroyImmediate(so);
                }
            });
        }

        [UnityTest]
        public IEnumerator ScriptableObjectSubordinateEntryPoint_TDataTContext_MissingContextAndDisposeThrows_ThrowsAggregateExceptionAndResetsState()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var so = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataContextEntryPoint>();
                try
                {
                    var disposeException = new InvalidOperationException("dispose failed");

                    so.OnInstall = (_, b) =>
                    {
                        b.QueueAsyncDispose(async () =>
                        {
                            await Task.Yield();
                            throw disposeException;
                        });
                    };

                    AggregateException? thrown = null;
                    try
                    {
                        await so.Initiate(new TestData("missing"), ct);
                        Assert.Fail("Expected AggregateException");
                    }
                    catch (AggregateException ex)
                    {
                        thrown = ex;
                    }

                    Assert.That(thrown, Is.Not.Null);
                    Assert.That(thrown!.InnerExceptions, Has.Count.EqualTo(2));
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
            });
        }

        [UnityTest]
        public IEnumerator ScriptableObjectSubordinateEntryPoint_TDataTContext_ViaBaseReference_SetsAndClearsContext()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var soData = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataContextEntryPoint>();
                try
                {
                    soData.OnInstall = (data, b) =>
                    {
                        b.Bind<TestContext>().FromInstance(new TestContext(data!.Value));
                    };

                    ScriptableObjectSubordinateEntryPoint<TestData> asBase = soData;
                    await asBase.Initiate(new TestData("so_via_base"), ct);

                    Assert.That(soData.IsInitialized, Is.True);
                    Assert.That(soData.Context, Is.Not.Null);
                    Assert.That(soData.Context!.Value, Is.EqualTo("so_via_base"));

                    await asBase.DisposeAsync();

                    Assert.That(soData.Context, Is.Null);
                    Assert.That(soData.Data, Is.Null);
                    Assert.That(soData.Container, Is.Null);
                    Assert.That(soData.IsInitialized, Is.False);
                }
                finally
                {
                    Object.DestroyImmediate(soData);
                }
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TData_BuildThrows_ResetsDataAndAllowsReInitiate()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("SubordinateBuildThrows");
                try
                {
                    var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataEntryPoint>();
                    var shouldThrow = true;
                    var disposed = false;

                    entryPoint.OnInstall = (data, b) =>
                    {
                        b.Bind<string>().FromMethodAsync(async (_, _) =>
                        {
                            await Task.Yield();
                            if (shouldThrow)
                            {
                                throw new InvalidOperationException("build failed");
                            }
                            return data!.Value;
                        });
                        b.QueueDispose(() => disposed = true);
                    };

                    try
                    {
                        await entryPoint.Initiate(new TestData("failed"), ct);
                        Assert.Fail("Expected InvalidOperationException");
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    Assert.That(entryPoint.IsInitialized, Is.False);
                    Assert.That(entryPoint.Container, Is.Null);
                    Assert.That(entryPoint.Data, Is.Null);

                    shouldThrow = false;
                    await entryPoint.Initiate(new TestData("recovered"), ct);
                    Assert.That(entryPoint.IsInitialized, Is.True);
                    Assert.That(entryPoint.Container!.Resolve<string>(), Is.EqualTo("recovered"));

                    await entryPoint.DisposeAsync();
                    Assert.That(disposed, Is.True);
                    Assert.That(entryPoint.Data, Is.Null);
                    Assert.That(entryPoint.Container, Is.Null);
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            });
        }

        [UnityTest]
        public IEnumerator MonoBehaviourSubordinateEntryPoint_TData_ExternalCancellationDuringBuild_ResetsDataAndAllowsReInitiate()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var go = new GameObject("SubordinateExternalCancelDuringBuild");
                try
                {
                    var entryPoint = go.AddComponent<TestMonoBehaviourSubordinateDataEntryPoint>();
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var shouldCancel = true;
                    var disposed = false;

                    entryPoint.OnInstall = (data, b) =>
                    {
                        b.QueueDispose(() => disposed = true);
                        b.Bind<string>().FromMethodAsync(async (_, token) =>
                        {
                            if (shouldCancel)
                            {
                                cts.Cancel();
                                await Task.Delay(Timeout.Infinite, token);
                            }
                            await Task.Yield();
                            return data!.Value;
                        });
                    };

                    try
                    {
                        await entryPoint.Initiate(new TestData("cancelled"), cts.Token);
                        Assert.Fail("Expected OperationCanceledException");
                    }
                    catch (OperationCanceledException)
                    {
                    }

                    Assert.That(disposed, Is.True);
                    Assert.That(entryPoint.IsInitialized, Is.False);
                    Assert.That(entryPoint.Container, Is.Null);
                    Assert.That(entryPoint.Data, Is.Null);

                    shouldCancel = false;
                    disposed = false;
                    await entryPoint.Initiate(new TestData("recovered"), ct);
                    Assert.That(entryPoint.IsInitialized, Is.True);
                    Assert.That(entryPoint.Container!.Resolve<string>(), Is.EqualTo("recovered"));

                    await entryPoint.DisposeAsync();
                    Assert.That(disposed, Is.True);
                    Assert.That(entryPoint.Data, Is.Null);
                    Assert.That(entryPoint.Container, Is.Null);
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            });
        }

        [UnityTest]
        public IEnumerator ScriptableObjectSubordinateEntryPoint_TData_BuildThrows_ResetsDataAndAllowsReInitiate()
        {
            yield return TestExtensions.Async(async ct =>
            {
                var so = ScriptableObject.CreateInstance<TestScriptableObjectSubordinateDataEntryPoint>();
                try
                {
                    var shouldThrow = true;
                    var disposed = false;

                    so.OnInstall = (data, b) =>
                    {
                        b.Bind<string>().FromMethodAsync(async (_, _) =>
                        {
                            await Task.Yield();
                            if (shouldThrow)
                            {
                                throw new InvalidOperationException("build failed");
                            }
                            return data!.Value;
                        });
                        b.QueueDispose(() => disposed = true);
                    };

                    try
                    {
                        await so.Initiate(new TestData("failed"), ct);
                        Assert.Fail("Expected InvalidOperationException");
                    }
                    catch (InvalidOperationException)
                    {
                    }

                    Assert.That(so.IsInitialized, Is.False);
                    Assert.That(so.Container, Is.Null);
                    Assert.That(so.Data, Is.Null);

                    shouldThrow = false;
                    await so.Initiate(new TestData("recovered"), ct);
                    Assert.That(so.IsInitialized, Is.True);
                    Assert.That(so.Container!.Resolve<string>(), Is.EqualTo("recovered"));

                    await so.DisposeAsync();
                    Assert.That(disposed, Is.True);
                    Assert.That(so.Data, Is.Null);
                    Assert.That(so.Container, Is.Null);
                }
                finally
                {
                    Object.DestroyImmediate(so);
                }
            });
        }
    }
}
