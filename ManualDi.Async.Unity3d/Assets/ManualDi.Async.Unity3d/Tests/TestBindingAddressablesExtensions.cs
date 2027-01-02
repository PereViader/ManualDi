using System;
using System.Collections;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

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
                        FromAsyncDelegate fromDelegate = binding.GetFromAsyncDelegateNullable()!;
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
                        FromAsyncDelegate fromDelegate = binding.GetFromAsyncDelegateNullable()!;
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

                        FromAsyncDelegate fromDelegate = binding.GetFromAsyncDelegateNullable()!;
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

                        FromAsyncDelegate fromDelegate = binding.GetFromAsyncDelegateNullable()!;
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

                        FromAsyncDelegate fromDelegate = binding.GetFromAsyncDelegateNullable()!;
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
    }
}