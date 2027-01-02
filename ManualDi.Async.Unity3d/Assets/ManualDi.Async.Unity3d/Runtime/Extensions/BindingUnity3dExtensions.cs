using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ManualDi.Async.Unity3d
{
    //This class is shared between the Sync and Async packages
    public static class BindingUnity3dExtensions
    {
        #region From GameObject
        
        public static Binding<TConcrete> FromGameObjectGetComponent<TConcrete>(
            this Binding<TConcrete> binding,
            GameObject gameObject
        )
            where TConcrete : Component
        {
            binding.FromMethod(_ => gameObject.GetComponent<TConcrete>());
            return binding;
        }
        
        public static Binding<TConcrete> FromGameObjectGetComponentInChildren<TConcrete>(
            this Binding<TConcrete> binding,
            GameObject gameObject,
            bool includeInactive = false
        )
            where TConcrete : Component
        {
            binding.FromMethod(_ => gameObject.GetComponentInChildren<TConcrete>(includeInactive));
            return binding;
        }
        
        public static Binding<TConcrete> FromGameObjectGetComponentInParent<TConcrete>(
            this Binding<TConcrete> binding,
            GameObject gameObject,
            bool includeInactive = false
        )
            where TConcrete : Component
        {
            binding.FromMethod(_ => gameObject.GetComponentInParent<TConcrete>(includeInactive));
            return binding;
        }
        
        public static Binding<TConcrete> FromGameObjectAddComponent<TConcrete>(
            this Binding<TConcrete> binding,
            GameObject gameObject,
            bool destroyOnDispose = true
            )
            where TConcrete : Component
        {
            binding.FromMethod(c =>
            {
                var o = gameObject.AddComponent<TConcrete>();
                if (destroyOnDispose)
                {
                    c.QueueDispose(() => Object.Destroy(o));
                }
                return o;
            });
            
            return binding;
        }
        
        #endregion

        #region From Instantiate Component

        public static Binding<TConcrete> FromInstantiateComponent<TConcrete>(
            this Binding<TConcrete> binding,
            TConcrete component,
            Transform? parent = null,
            bool worldPositionStays = false,
            bool destroyOnDispose = true
        )
            where TConcrete : Component
        {
            binding.FromMethod(c =>
            {
                var o = Object.Instantiate(component, parent, worldPositionStays);
                if (destroyOnDispose)
                {
                    var gameObject = o.gameObject;
                    c.QueueDispose(() =>
                    {
                        if (gameObject != null)
                        {
                            Object.Destroy(gameObject);
                        }
                    });
                }

                return o;
            });
            return binding;
        }

        #endregion
        
        #region From Instantiate GameObject
        
        public static Binding<TConcrete> FromInstantiateGameObjectGetComponent<TConcrete>(
            this Binding<TConcrete> binding,
            GameObject gameObject,
            Transform? parent = null,
            bool worldPositionStays = false,
            bool destroyOnDispose = true
        )
            where TConcrete : Component
        {
            binding.FromMethod(c =>
            {
                var instance = Object.Instantiate(gameObject, parent, worldPositionStays);
                var o = instance.GetComponent<TConcrete>();
                if (destroyOnDispose)
                {
                    c.QueueDispose(() => Object.Destroy(instance));
                }
                return o;
            });
            return binding;
        }
        
        public static Binding<TConcrete> FromInstantiateGameObjectGetComponentInChildren<TConcrete>(
            this Binding<TConcrete> binding,
            GameObject gameObject,
            Transform? parent = null,
            bool worldPositionStays = false,
            bool destroyOnDispose = true,
            bool includeInactive = false
        )
            where TConcrete : Component
        {
            binding.FromMethod(c =>
            {
                var instance = Object.Instantiate(gameObject, parent, worldPositionStays);
                var o = instance.GetComponentInChildren<TConcrete>(includeInactive);
                if (destroyOnDispose)
                {
                    c.QueueDispose(() =>
                    {
                        Object.Destroy(instance);
                    });
                }
                return o;
            });
            return binding;
        }
        
        public static Binding<TConcrete> FromInstantiateGameObjectAddComponent<TConcrete>(
            this Binding<TConcrete> binding,
            GameObject gameObject,
            Transform? parent = null,
            bool worldPositionStays = false,
            bool destroyOnDispose = true
        )
            where TConcrete : Component
        {
            binding.FromMethod(c =>
            {
                var instance = Object.Instantiate(gameObject, parent, worldPositionStays);
                var o = instance.AddComponent<TConcrete>();
                if (destroyOnDispose)
                {
                    c.QueueDispose(() =>
                    {
                        Object.Destroy(instance);
                    });
                }
                return o;
            });
            return binding;
        }
        
        #endregion
        
        #region From Object Resource

        public static Binding<TConcrete> FromObjectResource<TConcrete>(
            this Binding<TConcrete> binding,
            string path
        )
            where TConcrete : UnityEngine.Object
        {
            binding.FromMethod(_ =>
            {
                var resource = Resources.Load<TConcrete>(path);
                if (resource == null)
                {
                    throw new InvalidOperationException($"Could not load resource of type '{typeof(TConcrete).FullName}' at path '{path}'");
                }

                return resource;
            });
            return binding;
        }

        #endregion
        
        #region From Instantiate GameObject Resource
        
        public static Binding<TConcrete> FromInstantiateGameObjectResourceGetComponent<TConcrete>(
            this Binding<TConcrete> binding,
            string path,
            Transform? parent = null,
            bool worldPositionStays = false,
            bool destroyOnDispose = true
        )
            where TConcrete : Component
        {
            binding.FromMethod(c =>
            {
                var gameObject = LoadGameObjectResource(path);
                var instance = Object.Instantiate(gameObject, parent, worldPositionStays);
                
                if (destroyOnDispose)
                {
                    c.QueueDispose(() =>
                    {
                        Object.Destroy(instance);
                    });
                }
                
                return instance.GetComponent<TConcrete>();
            });
            
            return binding;
        }
        
        public static Binding<TConcrete> FromInstantiateGameObjectResourceGetComponentInChildren<TConcrete>(
            this Binding<TConcrete> binding,
            string path,
            Transform? parent = null,
            bool worldPositionStays = false,
            bool destroyOnDispose = true,
            bool includeInactive = false
        )
            where TConcrete : Component
        {
            binding.FromMethod(c =>
            {
                var gameObject = LoadGameObjectResource(path);
                var instance = Object.Instantiate(gameObject, parent, worldPositionStays);
                
                if (destroyOnDispose)
                {
                    c.QueueDispose(() => Object.Destroy(instance));
                }
                
                return instance.GetComponentInChildren<TConcrete>(includeInactive);
            });
            return binding;
        }
        
        public static Binding<TConcrete> FromInstantiateGameObjectResourceAddComponent<TConcrete>(
            this Binding<TConcrete> binding,
            string path,
            Transform? parent = null,
            bool worldPositionStays = false,
            bool destroyOnDispose = true
        )
            where TConcrete : Component
        {
            binding.FromMethod(c =>
            {
                var gameObject = LoadGameObjectResource(path);
                var instance = Object.Instantiate(gameObject, parent, worldPositionStays);

                if (destroyOnDispose)
                {
                    c.QueueDispose(() => Object.Destroy(instance));
                }
                
                return instance.AddComponent<TConcrete>();
            });
            return binding;
        }

        private static GameObject LoadGameObjectResource(string path)
        {
            var gameObject = Resources.Load<GameObject>(path);
            if (gameObject == null)
            {
                throw new InvalidOperationException($"Could not load GameObject resource at path '{path}'");
            }

            return gameObject;
        }
        
        #endregion
    }
}
