using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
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

            yield return null;

            Assert.IsNull(Object.FindFirstObjectByType<Image>());
        }

        [UnityTest]
        public IEnumerator FromAsyncInstantiateOperation_CancelledFromBackgroundThread_DisposesProperly()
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

                        FromAsyncDelegate fromDelegate = binding.GetFromAsyncDelegateNullable()!;
                        binding.FromMethodAsync((c, token) =>
                        {
                            var task = fromDelegate(c, token);
                            _ = Task.Run(() => cts.Cancel());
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
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        var binding = b.Bind<Image>()
                            .FromLoadSceneAsyncGetComponent(TestAssetReferences.Instance.SceneName);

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
    }
}