using System;
using System.Collections;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ManualDi.Async.Unity3d.Tests.PlayMode
{
    public class TestBindingAsyncExtensions
    {
        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponent_Resolves_WhenNotCancelled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperationGetComponent(() => Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab));
                }).Build(ct);

                var image = container.Resolve<Image>();
                Assert.IsNotNull(image);
            });
        }
        
        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponent_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>()
                            .FromAsyncInstantiateOperationGetComponent(() => Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab));

                        //Intercept delegate and use it to cancel the token on the same frame after starting the load
                        FromAsyncDelegate<Image> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
                        binding.FromMethodAsync((c, ct) =>
                        {
                            var task = fromDelegate(c, ct);
                            cts.Cancel();
                            return task;
                        });
                        
                    }).Build(cts.Token);
                    
                    Assert.Fail("Because it is cancelled during loading, this should never happen"); 
                }
                catch (OperationCanceledException)
                {
                }
                
                var gameObject = Object.FindFirstObjectByType<Image>();
                Assert.IsNull(gameObject);
            });
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperation_ResolvesAndDestroysGameObjectOnDispose()
        {
            Image? image = null;
            GameObject? gameObject = null;

            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperation(() =>
                        Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab.GetComponent<Image>()));
                }).Build(ct))
                {
                    image = container.Resolve<Image>();
                    Assert.IsNotNull(image);
                    gameObject = image.gameObject;
                    Assert.IsNotNull(gameObject);
                }
            });

            yield return null;

            Assert.That(image == null, Is.True);
            Assert.That(gameObject == null, Is.True);
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperation_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>().FromAsyncInstantiateOperation(() =>
                            Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab.GetComponent<Image>()));

                        FromAsyncDelegate<Image> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
                        binding.FromMethodAsync((c, token) =>
                        {
                            var task = fromDelegate(c, token);
                            cts.Cancel();
                            return task;
                        });
                    }).Build(cts.Token);

                    Assert.Fail("Because it is cancelled during loading, this should never happen");
                }
                catch (OperationCanceledException)
                {
                }
            });

            yield return null;

            Assert.IsNull(Object.FindFirstObjectByType<Image>());
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponent_DisposesGameObject()
        {
            GameObject? gameObject = null;

            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperationGetComponent(() =>
                        Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab));
                }).Build(ct))
                {
                    var image = container.Resolve<Image>();
                    Assert.IsNotNull(image);
                    gameObject = image.gameObject;
                    Assert.IsNotNull(gameObject);
                }
            });

            yield return null;

            Assert.That(gameObject == null, Is.True);
        }
        
        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponent_Resolves_WhenNotCancelled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneName);
                }).Build(ct);

                var image = container.Resolve<Image>();
                Assert.IsNotNull(image);
            });
        }
        
        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponent_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                CancellationToken containerToken = default;
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>()
                            .FromLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneName);

                        //Intercept delegate and use it to cancel the token on the same frame after starting the load
                        FromAsyncDelegate<Image> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
                        binding.FromMethodAsync((c, ct) =>
                        {
                            containerToken = ct;
                            var task = fromDelegate(c, ct);
                            cts.Cancel();
                            return task;
                        });
                        
                    }).Build(cts.Token);
                    
                    Assert.Fail("Because it is cancelled during loading, this should never happen"); 
                }
                catch (OperationCanceledException ex)
                {
                    Assert.That(ex.CancellationToken, Is.EqualTo(containerToken));
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponent_PreCancelledToken_ThrowsAndUnloadsScene()
        {
            yield return TestExtensions.Async(async ct =>
            {
                CancellationToken containerToken = default;
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    cts.Cancel();

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>()
                            .FromLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneName);

                        FromAsyncDelegate<Image> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
                        binding.FromMethodAsync((c, token) =>
                        {
                            containerToken = token;
                            return fromDelegate(c, token);
                        });
                    }).Build(cts.Token);

                    Assert.Fail("Because it is pre-cancelled before loading, this should never happen");
                }
                catch (OperationCanceledException ex)
                {
                    Assert.That(ex.CancellationToken, Is.EqualTo(containerToken));
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponent_AlreadyUnloadedScene_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneName);
                }).Build(ct))
                {
                    var image = container.Resolve<Image>();
                    Assert.IsNotNull(image);

                    await UnloadSceneAsync(image.gameObject.scene);
                    Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponentInChildren_Resolves_WhenNotCancelled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneName);
                }).Build(ct))
                {
                    var image = container.Resolve<Image>();
                    Assert.IsNotNull(image);
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponentInChildren_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>()
                            .FromLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneName);

                        //Intercept delegate and use it to cancel the token on the same frame after starting the load
                        FromAsyncDelegate<Image> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
                        binding.FromMethodAsync((c, ct) =>
                        {
                            var task = fromDelegate(c, ct);
                            cts.Cancel();
                            return task;
                        });
                    }).Build(cts.Token);

                    Assert.Fail("Because it is cancelled during loading, this should never happen");
                }
                catch (OperationCanceledException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponentInChildren_AlreadyUnloadedScene_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneName);
                }).Build(ct))
                {
                    var image = container.Resolve<Image>();
                    Assert.IsNotNull(image);

                    await UnloadSceneAsync(image.gameObject.scene);
                    Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        private static System.Threading.Tasks.Task UnloadSceneAsync(Scene scene)
        {
            var tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();
            var operation = SceneManager.UnloadSceneAsync(scene)!;
            operation.completed += _ => tcs.TrySetResult(true);
            return tcs.Task;
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperation_WhenDestroyOnDisposeFalse_KeepsGameObjectOnDispose()
        {
            Image image = null!;
            GameObject gameObject = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperation(
                        () => Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab.GetComponent<Image>()),
                        destroyOnDispose: false);
                }).Build(ct))
                {
                    image = container.Resolve<Image>();
                    Assert.IsNotNull(image);
                    gameObject = image.gameObject;
                }
            });

            yield return null;

            Assert.That(image != null, Is.True);
            Assert.That(gameObject != null, Is.True);
            Object.Destroy(gameObject);
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponent_WhenDestroyOnDisposeFalse_KeepsGameObjectOnDispose()
        {
            Image image = null!;
            GameObject gameObject = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperationGetComponent(
                        () => Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab),
                        destroyOnDispose: false);
                }).Build(ct))
                {
                    image = container.Resolve<Image>();
                    Assert.IsNotNull(image);
                    gameObject = image.gameObject;
                }
            });

            yield return null;

            Assert.That(image != null, Is.True);
            Assert.That(gameObject != null, Is.True);
            Object.Destroy(gameObject);
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperation_WhenMultipleObjectsInstantiated_ThrowsAndDestroysAllObjects()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAsyncInstantiateOperation(() =>
                            Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab.GetComponent<Image>(), 2));
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when instantiating more than 1 object");
                }
                catch (InvalidOperationException)
                {
                }
            });

            yield return null;
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponent_WhenMultipleObjectsInstantiated_ThrowsAndDestroysAllObjects()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAsyncInstantiateOperationGetComponent(() =>
                            Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab, 2));
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when instantiating more than 1 object");
                }
                catch (InvalidOperationException)
                {
                }
            });

            yield return null;
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperation_WhenGameObjectAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperation(() =>
                        Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab.GetComponent<Image>()));
                }).Build(ct);
            });

            var image = container.Resolve<Image>();
            Object.Destroy(image.gameObject);
            yield return null;

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponent_WhenGameObjectAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperationGetComponent(() =>
                        Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentPrefab));
                }).Build(ct);
            });

            var image = container.Resolve<Image>();
            Object.Destroy(image.gameObject);
            yield return null;

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponentInChildren_ResolvesChildObjectComponent()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<CanvasGroup>().FromLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneName);
                }).Build(ct))
                {
                    var canvasGroup = container.Resolve<CanvasGroup>();
                    Assert.IsNotNull(canvasGroup);
                    Assert.IsNotNull(canvasGroup.transform.parent);
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponent_InvalidSceneName_ThrowsInvalidOperationException()
        {
            LogAssert.Expect(LogType.Error, new Regex("Scene 'NonExistentScene' couldn't be loaded"));

            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromLoadSceneAsyncGetComponent("NonExistentScene");
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException");
                }
                catch (InvalidOperationException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponentInChildren_InvalidSceneName_ThrowsInvalidOperationException()
        {
            LogAssert.Expect(LogType.Error, new Regex("Scene 'NonExistentScene' couldn't be loaded"));

            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromLoadSceneAsyncGetComponentInChildren("NonExistentScene");
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException");
                }
                catch (InvalidOperationException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponent_MissingComponentOnRoot_ThrowsAndUnloadsScene()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<CanvasGroup>().FromLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneName);
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException because CanvasGroup is only on a child");
                }
                catch (InvalidOperationException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponentInChildren_MissingComponentInScene_ThrowsAndUnloadsScene()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Button>().FromLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneName);
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException because Button does not exist in scene");
                }
                catch (InvalidOperationException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponentInChildren_Resolves_WhenNotCancelled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperationGetComponentInChildren(() =>
                        Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentInChildrenPrefab));
                }).Build(ct);

                var image = container.Resolve<Image>();
                Assert.IsNotNull(image);
                Assert.IsNotNull(image.transform.parent);
            });
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponentInChildren_DisposesGameObject()
        {
            GameObject root = null;

            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperationGetComponentInChildren(() =>
                        Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentInChildrenPrefab));
                }).Build(ct))
                {
                    var image = container.Resolve<Image>();
                    Assert.IsNotNull(image);
                    root = image.transform.parent.gameObject;
                    Assert.IsNotNull(root);
                }
            });

            yield return null;

            Assert.That(root == null, Is.True);
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponentInChildren_WhenDestroyOnDisposeFalse_KeepsGameObjectOnDispose()
        {
            Image image = null!;
            GameObject root = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperationGetComponentInChildren(
                        () => Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentInChildrenPrefab),
                        destroyOnDispose: false);
                }).Build(ct))
                {
                    image = container.Resolve<Image>();
                    Assert.IsNotNull(image);
                    root = image.transform.parent.gameObject;
                }
            });

            yield return null;

            Assert.That(image != null, Is.True);
            Assert.That(root != null, Is.True);
            Object.Destroy(root);
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponentInChildren_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>()
                            .FromAsyncInstantiateOperationGetComponentInChildren(() =>
                                Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentInChildrenPrefab));

                        FromAsyncDelegate<Image> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
                        binding.FromMethodAsync((c, token) =>
                        {
                            var task = fromDelegate(c, token);
                            cts.Cancel();
                            return task;
                        });
                    }).Build(cts.Token);

                    Assert.Fail("Because it is cancelled during loading, this should never happen");
                }
                catch (OperationCanceledException)
                {
                }
            });

            yield return null;

            Assert.IsNull(Object.FindFirstObjectByType<Image>());
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponentInChildren_WhenMultipleObjectsInstantiated_ThrowsAndDestroysAllObjects()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAsyncInstantiateOperationGetComponentInChildren(() =>
                            Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentInChildrenPrefab, 2));
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when instantiating more than 1 object");
                }
                catch (InvalidOperationException)
                {
                }
            });

            yield return null;
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponentInChildren_WhenGameObjectAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAsyncInstantiateOperationGetComponentInChildren(() =>
                        Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentInChildrenPrefab));
                }).Build(ct);
            });

            var image = container.Resolve<Image>();
            Object.Destroy(image.transform.parent.gameObject);
            yield return null;

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperationGetComponentInChildren_WhenChildInactive_RespectsIncludeInactive()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<CanvasGroup>().FromAsyncInstantiateOperationGetComponentInChildren(() =>
                            Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentInChildrenPrefab));
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when child is inactive and includeInactive is omitted");
                }
                catch (InvalidOperationException)
                {
                }
            });

            yield return null;
            Assert.That(Object.FindObjectsByType<CanvasGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);

            GameObject root = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<CanvasGroup>().FromAsyncInstantiateOperationGetComponentInChildren(
                        () => Object.InstantiateAsync(TestAssetReferences.Instance.GetComponentInChildrenPrefab),
                        includeInactive: true);
                }).Build(ct);

                var canvasGroup = container.Resolve<CanvasGroup>();
                Assert.IsNotNull(canvasGroup);
                Assert.That(canvasGroup.gameObject.activeSelf, Is.False);
                Assert.IsNotNull(canvasGroup.transform.parent);
                root = canvasGroup.transform.parent.gameObject;
            });

            yield return null;
            Assert.That(root == null, Is.True);
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponentInChildren_WhenChildInactive_RespectsIncludeInactive()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<MeshFilter>().FromLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneName);
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when child is inactive and includeInactive is omitted");
                }
                catch (InvalidOperationException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));

                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<MeshFilter>().FromLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneName, includeInactive: true);
                }).Build(ct))
                {
                    var meshFilter = container.Resolve<MeshFilter>();
                    Assert.IsNotNull(meshFilter);
                    Assert.That(meshFilter.gameObject.activeSelf, Is.False);
                    Assert.IsNotNull(meshFilter.transform.parent);
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromLoadSceneAsyncGetComponentInChildren_WhenChildUnderInactiveRoot_RespectsIncludeInactive()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<BoxCollider>().FromLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneName);
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when child is under an inactive root and includeInactive is omitted");
                }
                catch (InvalidOperationException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));

                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<BoxCollider>().FromLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneName, includeInactive: true);
                }).Build(ct))
                {
                    var boxCollider = container.Resolve<BoxCollider>();
                    Assert.IsNotNull(boxCollider);
                    Assert.That(boxCollider.gameObject.activeSelf, Is.False);
                    Assert.That(boxCollider.gameObject.activeInHierarchy, Is.False);
                    Assert.IsNotNull(boxCollider.transform.parent);
                    Assert.That(boxCollider.transform.parent.gameObject.activeSelf, Is.False);
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }
    }
}