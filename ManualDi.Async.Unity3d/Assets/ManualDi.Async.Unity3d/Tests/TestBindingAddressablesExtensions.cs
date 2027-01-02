using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ManualDi.Async.Unity3d.Tests.PlayMode
{
    public class TestBindingAddressablesExtensions
    {
        [UnityTest]
        public IEnumerator FromAddressablesLoadAssetAsync_Resolves_WhenNotCancelled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<GameObject>().FromAddressablesLoadAssetAsync(TestAssetReferences.Instance.GetComponentAssetReference);
                }).Build(ct);

                var gameObject = container.Resolve<GameObject>();
                Assert.IsNotNull(gameObject);
            });
        }
        
        [UnityTest]
        public IEnumerator FromAddressablesLoadAssetAsyncGetComponent_Resolves_WhenNotCancelled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAddressablesLoadAssetAsyncGetComponent(TestAssetReferences.Instance.GetComponentAssetReference);
                }).Build(ct);

                var image = container.Resolve<Image>();
                Assert.IsNotNull(image);
            });
        }
        
        [UnityTest]
        public IEnumerator FromAddressablesLoadAssetAsyncGetComponentInChildren_Resolves_WhenNotCancelled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAddressablesLoadAssetAsyncGetComponentInChildren(TestAssetReferences.Instance.GetComponentInChildrenAssetReference);
                }).Build(ct);

                var image = container.Resolve<Image>();
                Assert.IsNotNull(image);
            });
        }
        
        [UnityTest]
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponent_Resolves_WhenNotCancelled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAddressablesLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneAssetReference);
                }).Build(ct);

                var image = container.Resolve<Image>();
                Assert.IsNotNull(image);
            });
        }
        
        [UnityTest]
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponent_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>()
                            .FromAddressablesLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneAssetReference);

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
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponentInChildren_Resolves_WhenNotCancelled()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<CanvasGroup>().FromAddressablesLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneAssetReference);
                }).Build(ct);
                
                var canvasGroup = container.Resolve<CanvasGroup>();
                Assert.IsNotNull(canvasGroup);
                Assert.IsNotNull(canvasGroup.transform.parent);
            });
        }

        [Test]
        public void FromAddressablesLoadSceneAsyncGetComponent_ConstrainsToComponent()
        {
            var method = typeof(BindingAddressablesExtensions).GetMethod(
                nameof(BindingAddressablesExtensions.FromAddressablesLoadSceneAsyncGetComponent));
            Assert.IsNotNull(method);

            var constraints = method!.GetGenericArguments()[0].GetGenericParameterConstraints();
            Assert.Contains(typeof(Component), constraints);
        }
        
        [UnityTest]
        public IEnumerator FromAddressablesLoadAssetAsync_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<GameObject>()
                            .FromAddressablesLoadAssetAsync(TestAssetReferences.Instance.GetComponentAssetReference);

                        //Intercept delegate and use it to cancel the token on the same frame after starting the load
                        FromAsyncDelegate<GameObject> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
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
            });
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadAssetAsync_InvalidKey_ThrowsAndDisposesProperly()
        {
            LogAssert.Expect(LogType.Error, new Regex(".*InvalidKeyException.*"));

            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<GameObject>().FromAddressablesLoadAssetAsync("NonExistentAddressablesKey");
                    }).Build(ct);

                    Assert.Fail("Expected InvalidKeyException to be thrown");
                }
                catch (InvalidKeyException)
                {
                }
            });
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponent_InvalidKey_ThrowsAndDisposesProperly()
        {
            LogAssert.Expect(LogType.Error, new Regex(".*InvalidKeyException.*"));

            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAddressablesLoadSceneAsyncGetComponent("NonExistentAddressablesSceneKey");
                    }).Build(ct);

                    Assert.Fail("Expected InvalidKeyException to be thrown");
                }
                catch (InvalidKeyException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponent_AlreadyUnloadedScene_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAddressablesLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneAssetReference);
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
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponentInChildren_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<CanvasGroup>()
                            .FromAddressablesLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneAssetReference);

                        FromAsyncDelegate<CanvasGroup> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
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
        public IEnumerator FromAddressablesLoadAssetAsyncGetComponent_InvalidKey_ThrowsAndDisposesProperly()
        {
            LogAssert.Expect(LogType.Error, new Regex(".*InvalidKeyException.*"));

            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAddressablesLoadAssetAsyncGetComponent("NonExistentAddressablesKey");
                    }).Build(ct);

                    Assert.Fail("Expected InvalidKeyException to be thrown");
                }
                catch (InvalidKeyException)
                {
                }
            });
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadAssetAsyncGetComponent_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>()
                            .FromAddressablesLoadAssetAsyncGetComponent(TestAssetReferences.Instance.GetComponentAssetReference);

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
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadAssetAsyncGetComponentInChildren_InvalidKey_ThrowsAndDisposesProperly()
        {
            LogAssert.Expect(LogType.Error, new Regex(".*InvalidKeyException.*"));

            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAddressablesLoadAssetAsyncGetComponentInChildren("NonExistentAddressablesKey");
                    }).Build(ct);

                    Assert.Fail("Expected InvalidKeyException to be thrown");
                }
                catch (InvalidKeyException)
                {
                }
            });
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadAssetAsyncGetComponentInChildren_Cancelled_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>()
                            .FromAddressablesLoadAssetAsyncGetComponentInChildren(TestAssetReferences.Instance.GetComponentInChildrenAssetReference);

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
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadAssetAsyncGetComponentInChildren_ResolvesChildComponent()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAddressablesLoadAssetAsyncGetComponentInChildren(TestAssetReferences.Instance.GetComponentInChildrenAssetReference);
                }).Build(ct);

                var image = container.Resolve<Image>();
                Assert.IsNotNull(image);
                Assert.IsNotNull(image.transform.parent);
            });
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponentInChildren_InvalidKey_ThrowsAndDisposesProperly()
        {
            LogAssert.Expect(LogType.Error, new Regex(".*InvalidKeyException.*"));

            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<CanvasGroup>().FromAddressablesLoadSceneAsyncGetComponentInChildren("NonExistentAddressablesSceneKey");
                    }).Build(ct);

                    Assert.Fail("Expected InvalidKeyException to be thrown");
                }
                catch (InvalidKeyException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponentInChildren_AlreadyUnloadedScene_DisposesProperly()
        {
            yield return TestExtensions.Async(async ct =>
            {
                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<CanvasGroup>().FromAddressablesLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneAssetReference);
                }).Build(ct))
                {
                    var canvasGroup = container.Resolve<CanvasGroup>();
                    Assert.IsNotNull(canvasGroup);

                    await UnloadSceneAsync(canvasGroup.gameObject.scene);
                    Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
            });
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponent_MissingComponentOnRoot_ThrowsAndUnloadsScene()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<CanvasGroup>().FromAddressablesLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneAssetReference);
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
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponentInChildren_MissingComponentInScene_ThrowsAndUnloadsScene()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Button>().FromAddressablesLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneAssetReference);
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
        public IEnumerator FromAddressablesLoadAssetAsyncGetComponentInChildren_WhenChildInactive_RespectsIncludeInactive()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<CanvasGroup>().FromAddressablesLoadAssetAsyncGetComponentInChildren(TestAssetReferences.Instance.GetComponentInChildrenAssetReference);
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when child is inactive and includeInactive is omitted");
                }
                catch (InvalidOperationException)
                {
                }

                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<CanvasGroup>().FromAddressablesLoadAssetAsyncGetComponentInChildren(
                        TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                        includeInactive: true);
                }).Build(ct);

                var canvasGroup = container.Resolve<CanvasGroup>();
                Assert.IsNotNull(canvasGroup);
                Assert.That(canvasGroup.gameObject.activeSelf, Is.False);
                Assert.IsNotNull(canvasGroup.transform.parent);
            });
        }

        [UnityTest]
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponentInChildren_WhenChildInactive_RespectsIncludeInactive()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<MeshFilter>().FromAddressablesLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneAssetReference);
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when child is inactive and includeInactive is omitted");
                }
                catch (InvalidOperationException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));

                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<MeshFilter>().FromAddressablesLoadSceneAsyncGetComponentInChildren(
                        TestAssetReferences.Instance.SceneAssetReference,
                        includeInactive: true);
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
        public IEnumerator FromAddressablesLoadSceneAsyncGetComponentInChildren_WhenChildUnderInactiveRoot_RespectsIncludeInactive()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<BoxCollider>().FromAddressablesLoadSceneAsyncGetComponentInChildren(TestAssetReferences.Instance.SceneAssetReference);
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when child is under an inactive root and includeInactive is omitted");
                }
                catch (InvalidOperationException)
                {
                }

                Assert.That(SceneManager.sceneCount, Is.EqualTo(1));

                await using (var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<BoxCollider>().FromAddressablesLoadSceneAsyncGetComponentInChildren(
                        TestAssetReferences.Instance.SceneAssetReference,
                        includeInactive: true);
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

        #region From Addressables Instantiate Async

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_ResolvesAndDestroysGameObjectOnDispose()
        {
            GameObject gameObject = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<GameObject>().FromAddressablesInstantiateAsync(TestAssetReferences.Instance.GetComponentAssetReference);
                }).Build(ct);

                gameObject = container.Resolve<GameObject>();
                Assert.That(gameObject != null, Is.True);
                Assert.That(gameObject.scene.IsValid(), Is.True);
                Assert.That(gameObject.GetComponent<Image>() != null, Is.True);
            });

            yield return null;

            Assert.That(gameObject == null, Is.True);
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_BindObjectToGameObject_ResolvesAndDestroysOnDispose()
        {
            GameObject gameObject = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Object, GameObject>().FromAddressablesInstantiateAsync(TestAssetReferences.Instance.GetComponentAssetReference);
                }).Build(ct);

                var resolved = container.Resolve<Object>();
                Assert.That(resolved, Is.InstanceOf<GameObject>());
                gameObject = (GameObject)resolved;
                Assert.That(gameObject.scene.IsValid(), Is.True);
            });

            yield return null;

            Assert.That(gameObject == null, Is.True);
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_ResolvesAndDestroysGameObjectOnDispose()
        {
            Image image = null!;
            GameObject gameObject = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(TestAssetReferences.Instance.GetComponentAssetReference);
                }).Build(ct);

                image = container.Resolve<Image>();
                Assert.That(image != null, Is.True);
                gameObject = image.gameObject;
                Assert.That(gameObject.scene.IsValid(), Is.True);
            });

            yield return null;

            Assert.That(image == null, Is.True);
            Assert.That(gameObject == null, Is.True);
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_ResolvesChildComponentAndDestroysOnDispose()
        {
            Image image = null!;
            GameObject root = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren(TestAssetReferences.Instance.GetComponentInChildrenAssetReference);
                }).Build(ct);

                image = container.Resolve<Image>();
                Assert.That(image != null, Is.True);
                Assert.That(image.transform.parent != null, Is.True);
                root = image.transform.parent.gameObject;
                Assert.That(root.scene.IsValid(), Is.True);
            });

            yield return null;

            Assert.That(image == null, Is.True);
            Assert.That(root == null, Is.True);
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        [Test]
        public void FromAddressablesInstantiateAsyncGetComponent_ConstrainsToComponent()
        {
            var method = typeof(BindingAddressablesExtensions).GetMethod(
                nameof(BindingAddressablesExtensions.FromAddressablesInstantiateAsyncGetComponent));
            Assert.IsNotNull(method);

            var constraints = method!.GetGenericArguments()[0].GetGenericParameterConstraints();
            Assert.Contains(typeof(Component), constraints);
        }

        [Test]
        public void FromAddressablesInstantiateAsyncGetComponentInChildren_ConstrainsToComponent()
        {
            var method = typeof(BindingAddressablesExtensions).GetMethod(
                nameof(BindingAddressablesExtensions.FromAddressablesInstantiateAsyncGetComponentInChildren));
            Assert.IsNotNull(method);

            var constraints = method!.GetGenericArguments()[0].GetGenericParameterConstraints();
            Assert.Contains(typeof(Component), constraints);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_WhenInactiveAndIncludeInactiveFalse_ThrowsAndDestroysInstance()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<CanvasGroup>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                            TestAssetReferences.Instance.GetComponentInChildrenAssetReference);
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when child component is inactive and includeInactive is omitted");
                }
                catch (InvalidOperationException)
                {
                }

                try
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<CanvasGroup>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                            TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                            includeInactive: false);
                    }).Build(ct);

                    Assert.Fail("Expected InvalidOperationException when child component is inactive and includeInactive is false");
                }
                catch (InvalidOperationException)
                {
                }
            });

            yield return null;

            Assert.That(Object.FindObjectsByType<CanvasGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_WhenInactiveAndIncludeInactiveTrue_ResolvesAndDestroysOnDispose()
        {
            CanvasGroup canvasGroup = null!;
            GameObject root = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<CanvasGroup>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                        TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                        includeInactive: true);
                }).Build(ct);

                canvasGroup = container.Resolve<CanvasGroup>();
                Assert.That(canvasGroup != null, Is.True);
                Assert.That(canvasGroup.gameObject.activeSelf, Is.False);
                Assert.That(canvasGroup.gameObject.activeInHierarchy, Is.False);
                Assert.That(canvasGroup.transform.parent != null, Is.True);
                root = canvasGroup.transform.parent.gameObject;
            });

            yield return null;

            Assert.That(canvasGroup == null, Is.True);
            Assert.That(root == null, Is.True);
            Assert.That(Object.FindObjectsByType<CanvasGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_RespectsParentAndWorldPositionStays()
        {
            var parent = new GameObject("Parent");
            parent.transform.position = new Vector3(10f, 20f, 30f);

            try
            {
                yield return TestExtensions.Async(async ct =>
                {
                    await using (var containerLocal = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<GameObject>().FromAddressablesInstantiateAsync(
                            TestAssetReferences.Instance.GetComponentAssetReference,
                            parent: parent.transform,
                            worldPositionStays: false);
                    }).Build(ct))
                    {
                        var instance = containerLocal.Resolve<GameObject>();
                        Assert.That(instance.transform.parent, Is.EqualTo(parent.transform));
                        Assert.That(Vector3.Distance(instance.transform.localPosition, Vector3.zero), Is.LessThan(0.01f));
                        Assert.That(Vector3.Distance(instance.transform.position, new Vector3(10f, 20f, 30f)), Is.LessThan(0.01f));
                    }

                    await using (var containerWorld = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<GameObject>().FromAddressablesInstantiateAsync(
                            TestAssetReferences.Instance.GetComponentAssetReference,
                            parent: parent.transform,
                            worldPositionStays: true);
                    }).Build(ct))
                    {
                        var instance = containerWorld.Resolve<GameObject>();
                        Assert.That(instance.transform.parent, Is.EqualTo(parent.transform));
                        Assert.That(Vector3.Distance(instance.transform.position, Vector3.zero), Is.LessThan(0.01f));
                        Assert.That(Vector3.Distance(instance.transform.localPosition, new Vector3(-10f, -20f, -30f)), Is.LessThan(0.01f));
                    }
                });

                yield return null;
                Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            }
            finally
            {
                Object.Destroy(parent);
            }
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_RespectsParentAndWorldPositionStays()
        {
            var parent = new GameObject("Parent");
            parent.transform.position = new Vector3(10f, 20f, 30f);

            try
            {
                yield return TestExtensions.Async(async ct =>
                {
                    await using (var containerLocal = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(
                            TestAssetReferences.Instance.GetComponentAssetReference,
                            parent: parent.transform,
                            worldPositionStays: false);
                    }).Build(ct))
                    {
                        var instance = containerLocal.Resolve<Image>();
                        Assert.That(instance.transform.parent, Is.EqualTo(parent.transform));
                        Assert.That(Vector3.Distance(instance.transform.localPosition, Vector3.zero), Is.LessThan(0.01f));
                        Assert.That(Vector3.Distance(instance.transform.position, new Vector3(10f, 20f, 30f)), Is.LessThan(0.01f));
                    }

                    await using (var containerWorld = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(
                            TestAssetReferences.Instance.GetComponentAssetReference,
                            parent: parent.transform,
                            worldPositionStays: true);
                    }).Build(ct))
                    {
                        var instance = containerWorld.Resolve<Image>();
                        Assert.That(instance.transform.parent, Is.EqualTo(parent.transform));
                        Assert.That(Vector3.Distance(instance.transform.position, Vector3.zero), Is.LessThan(0.01f));
                        Assert.That(Vector3.Distance(instance.transform.localPosition, new Vector3(-10f, -20f, -30f)), Is.LessThan(0.01f));
                    }
                });

                yield return null;
                Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            }
            finally
            {
                Object.Destroy(parent);
            }
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_RespectsParentAndWorldPositionStays()
        {
            var parent = new GameObject("Parent");
            parent.transform.position = new Vector3(10f, 20f, 30f);

            try
            {
                yield return TestExtensions.Async(async ct =>
                {
                    await using (var containerLocal = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                            TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                            parent: parent.transform,
                            worldPositionStays: false);
                    }).Build(ct))
                    {
                        var root = containerLocal.Resolve<Image>().transform.parent;
                        Assert.That(root.parent, Is.EqualTo(parent.transform));
                        Assert.That(Vector3.Distance(root.localPosition, Vector3.zero), Is.LessThan(0.01f));
                        Assert.That(Vector3.Distance(root.position, new Vector3(10f, 20f, 30f)), Is.LessThan(0.01f));
                    }

                    await using (var containerWorld = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                            TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                            parent: parent.transform,
                            worldPositionStays: true);
                    }).Build(ct))
                    {
                        var root = containerWorld.Resolve<Image>().transform.parent;
                        Assert.That(root.parent, Is.EqualTo(parent.transform));
                        Assert.That(Vector3.Distance(root.position, Vector3.zero), Is.LessThan(0.01f));
                        Assert.That(Vector3.Distance(root.localPosition, new Vector3(-10f, -20f, -30f)), Is.LessThan(0.01f));
                    }
                });

                yield return null;
                Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            }
            finally
            {
                Object.Destroy(parent);
            }
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_WhenDestroyOnDisposeFalse_KeepsInstanceAndRemainsReleasable()
        {
            GameObject gameObject = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<GameObject>().FromAddressablesInstantiateAsync(
                        TestAssetReferences.Instance.GetComponentAssetReference,
                        destroyOnDispose: false);
                }).Build(ct);

                gameObject = container.Resolve<GameObject>();
                Assert.That(gameObject != null, Is.True);
            });

            yield return null;

            Assert.That(gameObject != null, Is.True);
            var released = Addressables.ReleaseInstance(gameObject);
            Assert.That(released, Is.True);

            yield return null;

            Assert.That(gameObject == null, Is.True);
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_WhenDestroyOnDisposeFalse_KeepsInstanceAndRemainsReleasable()
        {
            Image image = null!;
            GameObject gameObject = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(
                        TestAssetReferences.Instance.GetComponentAssetReference,
                        destroyOnDispose: false);
                }).Build(ct);

                image = container.Resolve<Image>();
                Assert.That(image != null, Is.True);
                gameObject = image.gameObject;
            });

            yield return null;

            Assert.That(image != null, Is.True);
            Assert.That(gameObject != null, Is.True);
            var released = Addressables.ReleaseInstance(gameObject);
            Assert.That(released, Is.True);

            yield return null;

            Assert.That(image == null, Is.True);
            Assert.That(gameObject == null, Is.True);
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_WhenDestroyOnDisposeFalse_KeepsInstanceAndRemainsReleasable()
        {
            Image image = null!;
            GameObject root = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                        TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                        destroyOnDispose: false);
                }).Build(ct);

                image = container.Resolve<Image>();
                Assert.That(image != null, Is.True);
                root = image.transform.parent.gameObject;
            });

            yield return null;

            Assert.That(image != null, Is.True);
            Assert.That(root != null, Is.True);
            var released = Addressables.ReleaseInstance(root);
            Assert.That(released, Is.True);

            yield return null;

            Assert.That(image == null, Is.True);
            Assert.That(root == null, Is.True);
            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_PreCancelledToken_DestroyOnDisposeTrue_ThrowsAndDoesNotLeak()
        {
            yield return AssertPreCancelledInstantiate(
                b => b.Bind<GameObject>().FromAddressablesInstantiateAsync(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_PreCancelledToken_DestroyOnDisposeFalse_ThrowsAndDoesNotLeak()
        {
            yield return AssertPreCancelledInstantiate(
                b => b.Bind<GameObject>().FromAddressablesInstantiateAsync(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_PreCancelledToken_DestroyOnDisposeTrue_ThrowsAndDoesNotLeak()
        {
            yield return AssertPreCancelledInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_PreCancelledToken_DestroyOnDisposeFalse_ThrowsAndDoesNotLeak()
        {
            yield return AssertPreCancelledInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_PreCancelledToken_DestroyOnDisposeTrue_ThrowsAndDoesNotLeak()
        {
            yield return AssertPreCancelledInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                    TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                    destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_PreCancelledToken_DestroyOnDisposeFalse_ThrowsAndDoesNotLeak()
        {
            yield return AssertPreCancelledInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                    TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                    destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_Cancelled_DestroyOnDisposeTrue_DisposesProperly()
        {
            yield return AssertInFlightCancelledInstantiate(
                b => b.Bind<GameObject>().FromAddressablesInstantiateAsync(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_Cancelled_DestroyOnDisposeFalse_DisposesProperly()
        {
            yield return AssertInFlightCancelledInstantiate(
                b => b.Bind<GameObject>().FromAddressablesInstantiateAsync(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_Cancelled_DestroyOnDisposeTrue_DisposesProperly()
        {
            yield return AssertInFlightCancelledInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_Cancelled_DestroyOnDisposeFalse_DisposesProperly()
        {
            yield return AssertInFlightCancelledInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_Cancelled_DestroyOnDisposeTrue_DisposesProperly()
        {
            yield return AssertInFlightCancelledInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                    TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                    destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_Cancelled_DestroyOnDisposeFalse_DisposesProperly()
        {
            yield return AssertInFlightCancelledInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                    TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                    destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_InvalidKey_DestroyOnDisposeTrue_ThrowsAndDisposesProperly()
        {
            yield return AssertInvalidKeyInstantiate(
                b => b.Bind<GameObject>().FromAddressablesInstantiateAsync("NonExistentAddressablesKey", destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_InvalidKey_DestroyOnDisposeFalse_ThrowsAndDisposesProperly()
        {
            yield return AssertInvalidKeyInstantiate(
                b => b.Bind<GameObject>().FromAddressablesInstantiateAsync("NonExistentAddressablesKey", destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_InvalidKey_DestroyOnDisposeTrue_ThrowsAndDisposesProperly()
        {
            yield return AssertInvalidKeyInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent("NonExistentAddressablesKey", destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_InvalidKey_DestroyOnDisposeFalse_ThrowsAndDisposesProperly()
        {
            yield return AssertInvalidKeyInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent("NonExistentAddressablesKey", destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_InvalidKey_DestroyOnDisposeTrue_ThrowsAndDisposesProperly()
        {
            yield return AssertInvalidKeyInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren("NonExistentAddressablesKey", destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_InvalidKey_DestroyOnDisposeFalse_ThrowsAndDisposesProperly()
        {
            yield return AssertInvalidKeyInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponentInChildren("NonExistentAddressablesKey", destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_MissingComponent_DestroyOnDisposeTrue_ThrowsAndDestroysInstance()
        {
            yield return AssertMissingComponentInstantiate(
                b => b.Bind<Button>().FromAddressablesInstantiateAsyncGetComponent(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_MissingComponent_DestroyOnDisposeFalse_ThrowsAndDestroysInstance()
        {
            yield return AssertMissingComponentInstantiate(
                b => b.Bind<Button>().FromAddressablesInstantiateAsyncGetComponent(
                    TestAssetReferences.Instance.GetComponentAssetReference,
                    destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_MissingComponentOnRoot_DestroyOnDisposeTrue_ThrowsAndDestroysInstance()
        {
            yield return AssertMissingComponentInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(
                    TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                    destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponent_MissingComponentOnRoot_DestroyOnDisposeFalse_ThrowsAndDestroysInstance()
        {
            yield return AssertMissingComponentInstantiate(
                b => b.Bind<Image>().FromAddressablesInstantiateAsyncGetComponent(
                    TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                    destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_MissingComponent_DestroyOnDisposeTrue_ThrowsAndDestroysInstance()
        {
            yield return AssertMissingComponentInstantiate(
                b => b.Bind<Button>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                    TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                    destroyOnDispose: true));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsyncGetComponentInChildren_MissingComponent_DestroyOnDisposeFalse_ThrowsAndDestroysInstance()
        {
            yield return AssertMissingComponentInstantiate(
                b => b.Bind<Button>().FromAddressablesInstantiateAsyncGetComponentInChildren(
                    TestAssetReferences.Instance.GetComponentInChildrenAssetReference,
                    destroyOnDispose: false));
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_WhenGameObjectAlreadyDestroyed_DisposesWithoutErrorOrWarning()
        {
            IDiContainer container = null!;
            GameObject gameObject = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<GameObject>().FromAddressablesInstantiateAsync(
                        TestAssetReferences.Instance.GetComponentAssetReference,
                        destroyOnDispose: true);
                }).Build(ct);

                gameObject = container.Resolve<GameObject>();
                Assert.That(gameObject != null, Is.True);
            });

            Object.Destroy(gameObject);
            yield return null;
            Assert.That(gameObject == null, Is.True);

            yield return AssertDisposeWithoutWarningsOrErrors(container);
        }

        [UnityTest]
        public IEnumerator FromAddressablesInstantiateAsync_WhenGameObjectAlreadyReleased_DisposesWithoutErrorOrWarning()
        {
            IDiContainer container = null!;
            GameObject gameObject = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<GameObject>().FromAddressablesInstantiateAsync(
                        TestAssetReferences.Instance.GetComponentAssetReference,
                        destroyOnDispose: true);
                }).Build(ct);

                gameObject = container.Resolve<GameObject>();
                Assert.That(gameObject != null, Is.True);
            });

            var released = Addressables.ReleaseInstance(gameObject);
            Assert.That(released, Is.True);
            yield return null;
            Assert.That(gameObject == null, Is.True);

            yield return AssertDisposeWithoutWarningsOrErrors(container);
        }

        private static IEnumerator AssertDisposeWithoutWarningsOrErrors(IDiContainer container)
        {
            var unexpectedLogs = new List<string>();
            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Warning || type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    unexpectedLogs.Add($"[{type}] {condition}");
                }
            }

            yield return TestExtensions.Async(async _ =>
            {
                Application.logMessageReceived += OnLog;
                try
                {
                    await container.DisposeAsync();
                }
                finally
                {
                    Application.logMessageReceived -= OnLog;
                }
            });

            Assert.That(unexpectedLogs, Is.Empty, string.Join("\n", unexpectedLogs));
        }

        private static IEnumerator AssertPreCancelledInstantiate<T>(Func<DiContainerBindings, Binding<T>> bind)
            where T : class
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
                        var binding = bind(b);
                        FromAsyncDelegate<T> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
                        binding.FromMethodAsync((c, token) =>
                        {
                            containerToken = token;
                            return fromDelegate(c, token);
                        });
                    }).Build(cts.Token);

                    Assert.Fail("Because it is pre-cancelled before instantiating, this should never happen");
                }
                catch (OperationCanceledException ex)
                {
                    Assert.That(ex.CancellationToken, Is.EqualTo(containerToken));
                }
            });

            yield return null;
            yield return null;

            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        private static IEnumerator AssertInFlightCancelledInstantiate<T>(Func<DiContainerBindings, Binding<T>> bind)
            where T : class
        {
            yield return TestExtensions.Async(async ct =>
            {
                CancellationToken containerToken = default;
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = bind(b);
                        FromAsyncDelegate<T> fromDelegate = binding.GetFromAsyncDelegateNullable()!;
                        binding.FromMethodAsync((c, token) =>
                        {
                            containerToken = token;
                            var task = fromDelegate(c, token);
                            cts.Cancel();
                            return task;
                        });
                    }).Build(cts.Token);

                    Assert.Fail("Because it is cancelled during instantiating, this should never happen");
                }
                catch (OperationCanceledException ex)
                {
                    Assert.That(ex.CancellationToken, Is.EqualTo(containerToken));
                }
            });

            yield return null;
            yield return null;

            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        private static IEnumerator AssertInvalidKeyInstantiate(InstallDelegate install)
        {
            LogAssert.Expect(LogType.Error, new Regex(".*InvalidKeyException.*"));

            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(install).Build(ct);
                    Assert.Fail("Expected InvalidKeyException to be thrown");
                }
                catch (InvalidKeyException)
                {
                }
            });

            yield return null;

            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        private static IEnumerator AssertMissingComponentInstantiate(InstallDelegate install)
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var container = await new DiContainerBindings().Install(install).Build(ct);
                    Assert.Fail("Expected InvalidOperationException when component is missing");
                }
                catch (InvalidOperationException)
                {
                }
            });

            yield return null;

            Assert.That(Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
        }

        #endregion
    }
}