#if USE_ADDRESSABLE

using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace ManualDi.Async.Unity3d
{
    public static class BindingAddressablesExtensions
    {
        #region From Addressables Load Asset Async
        public static Binding<TConcrete> FromAddressablesLoadAssetAsync<TConcrete>(
            this Binding<TConcrete> binding,
            object key
        )
            where TConcrete : UnityEngine.Object
        {
            binding.FromMethodAsync(async (c, ct) => await InternalAddressablesLoadAssetAsync<TConcrete>(key, c, ct));
            return binding;
        }

        public static Binding<TConcrete> FromAddressablesLoadAssetAsyncGetComponent<TConcrete>(
            this Binding<TConcrete> binding,
            object key
        )
            where TConcrete : UnityEngine.Component
        {
            binding.FromMethodAsync(async (c, ct) =>
            {
                var gameObject = await InternalAddressablesLoadAssetAsync<GameObject>(key, c, ct);
                return gameObject.GetComponent<TConcrete>();
            });
            return binding;
        }
        
        public static Binding<TConcrete> FromAddressablesLoadAssetAsyncGetComponentInChildren<TConcrete>(
            this Binding<TConcrete> binding,
            object key,
            bool includeInactive = false
        )
            where TConcrete : UnityEngine.Component
        {
            binding.FromMethodAsync(async (c, ct) =>
            {
                var gameObject = await InternalAddressablesLoadAssetAsync<GameObject>(key, c, ct);
                return gameObject.GetComponentInChildren<TConcrete>(includeInactive);
            });
            return binding;
        }
        
        private static async Task<TConcrete> InternalAddressablesLoadAssetAsync<TConcrete>(
            object key, 
            IDiContainer c, 
            CancellationToken ct
        )
            where TConcrete : UnityEngine.Object
        {
            AsyncOperationHandle<TConcrete> load = Addressables.LoadAssetAsync<TConcrete>(key);
            c.QueueDispose(() =>
            {
                if (load.IsValid())
                {
                    Addressables.Release(load);
                }
            });
            
            var asset = await load.Task.WithCancellation(ct);
            if (load.Status != AsyncOperationStatus.Succeeded)
            {
                throw load.OperationException ?? new InvalidOperationException($"Failed to load addressable asset with key '{key}'");
            }

            return asset;
        }
        #endregion
        
        #region From Addressables Load Scene Async
        public static Binding<TConcrete> FromAddressablesLoadSceneAsyncGetComponent<TConcrete>(
            this Binding<TConcrete> binding,
            object key
        )
            where TConcrete : UnityEngine.Component
        {
            binding.FromMethodAsync(async (c, ct) =>
            {
                var sceneInstance = await InternalAddressablesLoadSceneAsync(key, c, ct);

                foreach (var gameObject in sceneInstance.Scene.GetRootGameObjects())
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
        
        public static Binding<TConcrete> FromAddressablesLoadSceneAsyncGetComponentInChildren<TConcrete>(
            this Binding<TConcrete> binding,
            object key,
            bool includeInactive = false
        )
            where TConcrete : UnityEngine.Component
        {
            binding.FromMethodAsync(async (c, ct) =>
            {
                var sceneInstance = await InternalAddressablesLoadSceneAsync(key, c, ct);
                
                foreach (var gameObject in sceneInstance.Scene.GetRootGameObjects())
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
        
        private static async Task<SceneInstance> InternalAddressablesLoadSceneAsync(
            object key,
            IDiContainer c,
            CancellationToken ct
        )
        {
            AsyncOperationHandle<SceneInstance> load = Addressables.LoadSceneAsync(key, LoadSceneMode.Additive);
            c.QueueAsyncDispose(async () =>
            {
                if (!load.IsValid())
                {
                    return;
                }

                if (!load.IsDone)
                {
                    await load.Task;
                }

                if (!load.IsValid())
                {
                    return;
                }

                if (load.Status == AsyncOperationStatus.Succeeded && load.Result.Scene.isLoaded)
                {
                    await Addressables.UnloadSceneAsync(load).Task;
                }
                else
                {
                    Addressables.Release(load);
                }
            });
            
            var sceneInstance = await load.Task.WithCancellation(ct);
            if (load.Status != AsyncOperationStatus.Succeeded)
            {
                throw load.OperationException ?? new InvalidOperationException($"Failed to load addressable scene with key '{key}'");
            }

            return sceneInstance;
        }
        #endregion
    }
}
#endif