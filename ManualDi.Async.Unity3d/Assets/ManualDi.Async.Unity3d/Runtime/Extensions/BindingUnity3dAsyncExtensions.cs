using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ManualDi.Async.Unity3d
{
    public static class BindingUnity3dAsyncExtensions
    {
        #region From Async Instantiate
        
        /// <summary>
        /// Use this method to Call Object.InstantiateAsync
        /// </summary>
        public static Binding<TConcrete> FromAsyncInstantiateOperation<TConcrete>(
            this Binding<TConcrete> binding,
            Func<AsyncInstantiateOperation<TConcrete>> asyncInstantiateOperationFunc,
            bool destroyOnDispose = true
        )
            where TConcrete : Component
        {
            binding.FromMethodAsync(async (c, ct) =>
            {
                var operation = asyncInstantiateOperationFunc.Invoke();
                var result = await WaitAsyncInstantiateOperation<TConcrete>(operation, c, destroyOnDispose, ct);
                if (result.Length == 0)
                {
                    return null;
                }

                if (result.Length > 1)
                {
                    throw new InvalidOperationException($"Async Instantiate operation for {typeof(TConcrete).FullName} succeeded but loaded more than 1 element");
                }

                return result[0];
            });
            return binding;
        }
        
        public static Binding<TConcrete> FromAsyncInstantiateOperationGetComponent<TConcrete>(
            this Binding<TConcrete> binding,
            Func<AsyncInstantiateOperation<GameObject>> asyncInstantiateOperationFunc,
            bool destroyOnDispose = true
        )
            where TConcrete : Component
        {
            binding.FromMethodAsync(async (c, ct) =>
            {
                var operation = asyncInstantiateOperationFunc.Invoke();
                var result = await WaitAsyncInstantiateOperation<GameObject>(operation, c, destroyOnDispose, ct);
                if (result.Length == 0)
                {
                    return null;
                }

                if (result.Length > 1)
                {
                    throw new InvalidOperationException($"Async Instantiate operation for {typeof(TConcrete).FullName} succeeded but loaded more than 1 element");
                }

                return result[0].GetComponent<TConcrete>();
            });
            return binding;
        }

        public static Binding<TConcrete> FromAsyncInstantiateOperationGetComponentInChildren<TConcrete>(
            this Binding<TConcrete> binding,
            Func<AsyncInstantiateOperation<GameObject>> asyncInstantiateOperationFunc,
            bool destroyOnDispose = true,
            bool includeInactive = false
        )
            where TConcrete : Component
        {
            binding.FromMethodAsync(async (c, ct) =>
            {
                var operation = asyncInstantiateOperationFunc.Invoke();
                var result = await WaitAsyncInstantiateOperation<GameObject>(operation, c, destroyOnDispose, ct);
                if (result.Length == 0)
                {
                    return null;
                }

                if (result.Length > 1)
                {
                    throw new InvalidOperationException($"Async Instantiate operation for {typeof(TConcrete).FullName} succeeded but loaded more than 1 element");
                }

                return result[0].GetComponentInChildren<TConcrete>(includeInactive);
            });
            return binding;
        }
        
        private static async Task<T[]> WaitAsyncInstantiateOperation<T>(
            AsyncInstantiateOperation asyncInstantiateOperation,
            IDiContainer container,
            bool destroyResultOnDispose,
            CancellationToken ct)
            where T : Object
        {
            var tcs = new TaskCompletionSource<T[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            var disposed = false;
            var destroyed = false;

            void DestroyOnce(Object[]? result)
            {
                if (destroyed || result is null)
                {
                    return;
                }

                destroyed = true;
                DestroyInstantiatedObjects(result);
            }

            if (destroyResultOnDispose)
            {
                container.QueueDispose(() =>
                {
                    disposed = true;
                    if (!asyncInstantiateOperation.isDone)
                    {
                        asyncInstantiateOperation.Cancel();
                        return;
                    }

                    DestroyOnce(asyncInstantiateOperation.Result);
                });
            }

            asyncInstantiateOperation.completed += operation =>
            {
                //Snippet below taken from AsyncInstantiateOperation<T>.Result
                Object[]? result = ((AsyncInstantiateOperation)operation).Result;
                if (disposed)
                {
                    if (destroyResultOnDispose)
                    {
                        DestroyOnce(result);
                    }

                    tcs.TrySetCanceled();
                    return;
                }

                if (result is null)
                {
                    tcs.TrySetResult(Array.Empty<T>());
                    return;
                }

                tcs.TrySetResult(UnsafeUtility.As<Object[], T[]>(ref result));
            };

            using var ctr = ct.Register(() =>
            {
                if (!asyncInstantiateOperation.isDone)
                {
                    asyncInstantiateOperation.Cancel();
                }

                tcs.TrySetCanceled(ct);
            });

            return await tcs.Task;
        }

        private static void DestroyInstantiatedObjects(Object[]? result)
        {
            if (result is null)
            {
                return;
            }

            foreach (var o in result)
            {
                if (o == null)
                {
                    continue;
                }

                if (o is Component component)
                {
                    Object.Destroy(component.gameObject);
                }
                else
                {
                    Object.Destroy(o);
                }
            }
        }
        
        #endregion
        
        #region From Load Scene Async
        public static Binding<TConcrete> FromLoadSceneAsyncGetComponent<TConcrete>(
            this Binding<TConcrete> binding,
            string sceneName
        )
            where TConcrete : Component
        {
            binding.FromMethodAsync(async (c, ct) =>
            {
                var scene = await InternalLoadSceneAsync(sceneName, c, ct);

                foreach (var gameObject in scene.GetRootGameObjects())
                {
                    var component = gameObject.GetComponent<TConcrete>();
                    if (component != null)
                    {
                        return component;
                    }
                }

                return null;
            });
            return binding;
        }
        
        public static Binding<TConcrete> FromLoadSceneAsyncGetComponentInChildren<TConcrete>(
            this Binding<TConcrete> binding,
            string sceneName,
            bool includeInactive = false
        )
            where TConcrete : Component
        {
            binding.FromMethodAsync(async (c, ct) =>
            {
                var scene = await InternalLoadSceneAsync(sceneName, c, ct);

                foreach (var gameObject in scene.GetRootGameObjects())
                {
                    if (!includeInactive && !gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    var component = gameObject.GetComponentInChildren<TConcrete>(includeInactive);
                    if (component != null)
                    {
                        return component;
                    }
                }

                return null;
            });
            return binding;
        }

        private static async Task<Scene> InternalLoadSceneAsync(
            string sceneName,
            IDiContainer c,
            CancellationToken ct
        )
        {
            var asyncOperation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (asyncOperation is null)
            {
                throw new InvalidOperationException($"Could not load scene '{sceneName}' because there was no scene to load with that name");
            }
            
            // scene not loaded, but already created at the last index
            var scene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            
            c.QueueAsyncDispose(async () =>
            {
                if (!asyncOperation.isDone)
                {
                    await WaitAsyncOperation(asyncOperation, CancellationToken.None);
                }

                if (!scene.isLoaded)
                {
                    return;
                }
                
                var operation = SceneManager.UnloadSceneAsync(scene);
                if (operation is null)
                {
                    return;
                }
                await WaitAsyncOperation(operation, CancellationToken.None);
            });

            await WaitAsyncOperation(asyncOperation, ct);
            return scene;
        }
        
        private static async Task WaitAsyncOperation(AsyncOperation asyncOperation, CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
            {
                throw new OperationCanceledException(ct);
            }

            if (asyncOperation.isDone)
            {
                return;
            }

            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Action<AsyncOperation> onCompleted = _ =>
            {
                if (ct.IsCancellationRequested)
                {
                    return;
                }

                tcs.TrySetResult(true);
            };

            asyncOperation.completed += onCompleted;
            using var ctr = ct.Register(() =>
            {
                tcs.TrySetCanceled(ct);
            });

            try
            {
                await tcs.Task;
            }
            finally
            {
                asyncOperation.completed -= onCompleted;
            }
        }
        
        #endregion
    }
}