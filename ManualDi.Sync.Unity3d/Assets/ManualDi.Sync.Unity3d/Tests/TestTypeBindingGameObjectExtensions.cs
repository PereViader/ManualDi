using NUnit.Framework;
using System.Collections;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ManualDi.Sync.Unity3d.Tests.PlayMode
{
    public class TestContainerStarterGameObjectPrefabExtensions
    {
        private class TestMonoBehaviourSubordinateEntryPoint : MonoBehaviourSubordinateEntryPoint<TestInstallerData>
        {
            public override void Install(DiContainerBindings b)
            {
            }
        }

        private class TestInstallerData : IInstaller
        {
            public TestInstallerData(InstallDelegate installDelegate)
            {
                InstallDelegate = installDelegate;
            }

            public InstallDelegate InstallDelegate { get; }
            
            public void Install(DiContainerBindings bindings)
            {
                InstallDelegate.Invoke(bindings);
            }
        }
        
        [UnityTest]
        public IEnumerator Destroy_ContextInstance_DisposesContainer()
        {
            bool disposed = false;

            var entryPoint = new GameObject().AddComponent<TestMonoBehaviourSubordinateEntryPoint>();
            
            entryPoint.Initiate(new TestInstallerData(b =>
            {
                b.QueueDispose(() => disposed = true);
            }));
        
            GameObject.Destroy(entryPoint.gameObject);
        
            yield return null;
        
            Assert.That(disposed, Is.True);
        }

        [UnityTest]
        public IEnumerator FromGameObjectAddComponent_AddsComponentThenRemovesIt()
        {
            var gameObject = new GameObject();
            
            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromGameObjectAddComponent(gameObject);
            }).Build();
            
            Assert.That(gameObject.GetComponent<Image>(), Is.Not.Null);
            
            container.Dispose();

            yield return null;
            
            Assert.That(gameObject.GetComponent<Image>(), Is.Null);
        }
        
        [Test]
        public void FromGameObjectGetComponent_GetsComponent()
        {
            var gameObject = new GameObject();
            var image = gameObject.AddComponent<Image>();
            
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromGameObjectGetComponent(gameObject);
            }).Build();
            
            Assert.That(image, Is.EqualTo(container.Resolve<Image>()));
        }
        
        [Test]
        public void FromGameObjectAddComponent_InstantiatesAndGetsComponent()
        {
            var gameObject = new GameObject();
            gameObject.AddComponent<Image>();
            
            using var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromInstantiateGameObjectGetComponent(gameObject, parent: gameObject.transform);
            }).Build();

            var containerInstance = container.Resolve<Image>();
            var instance = gameObject.transform.GetChild(0).GetComponent<Image>();
            Assert.That(instance, Is.EqualTo(containerInstance));
        }

        [UnityTest]
        public IEnumerator FromInstantiateComponent_WhenGameObjectAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            var prefab = new GameObject().AddComponent<Image>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromInstantiateComponent(prefab);
            }).Build();

            var instance = container.Resolve<Image>();
            Object.Destroy(instance.gameObject);

            yield return null;

            Assert.DoesNotThrow(() => container.Dispose());

            Object.Destroy(prefab.gameObject);
        }

        [UnityTest]
        public IEnumerator FromInstantiateComponent_WhenComponentAlreadyDestroyed_DestroysGameObjectAndDoesNotThrowOnDispose()
        {
            var prefab = new GameObject().AddComponent<Image>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromInstantiateComponent(prefab);
            }).Build();

            var instance = container.Resolve<Image>();
            var instanceGo = instance.gameObject;
            Object.Destroy(instance);

            yield return null;

            Assert.That(instance == null, Is.True);
            Assert.That(instanceGo != null, Is.True);

            Assert.DoesNotThrow(() => container.Dispose());

            yield return null;

            Assert.That(instanceGo == null, Is.True);

            Object.Destroy(prefab.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenTargetAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            var parent = new GameObject();
            var child = new GameObject();
            child.transform.SetParent(parent.transform);
            var image = child.AddComponent<Image>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad();
            }).Build();

            Object.Destroy(image.gameObject);

            yield return null;

            Assert.DoesNotThrow(() => container.Dispose());

            Object.Destroy(parent);
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenOriginallyRoot_DoesNotDestroyOnDispose()
        {
            var image = new GameObject().AddComponent<Image>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad(destroyIfPreviousParentDestroyed: true);
            }).Build();

            container.Dispose();

            yield return null;

            Assert.That(image != null, Is.True);
            Assert.That(image.gameObject != null, Is.True);

            Object.Destroy(image.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenPreviousParentDestroyed_DestroysTargetOnDispose()
        {
            var parent = new GameObject();
            var child = new GameObject();
            child.transform.SetParent(parent.transform);
            var image = child.AddComponent<Image>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad(destroyIfPreviousParentDestroyed: true);
            }).Build();

            Object.Destroy(parent);

            yield return null;

            container.Dispose();

            yield return null;

            Assert.That(image == null, Is.True);
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenPreviousParentAlive_RestoresParentOnDispose()
        {
            var parent = new GameObject();
            var child = new GameObject();
            child.transform.SetParent(parent.transform);
            var image = child.AddComponent<Image>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad();
            }).Build();

            Assert.That(image.transform.parent, Is.Null);

            container.Dispose();

            Assert.That(image.transform.parent, Is.EqualTo(parent.transform));

            Object.Destroy(parent);
            yield return null;
        }

        [Test]
        public void LinkButtonOnClick_InvokesCallbackAndRemovesListenerOnDispose()
        {
            var button = new GameObject().AddComponent<Button>();
            var target = new object();
            int callCount = 0;
            object receivedTarget = null;
            IDiContainer receivedContainer = null;

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(target).LinkButtonOnClick(button, (o, c) =>
                {
                    callCount++;
                    receivedTarget = o;
                    receivedContainer = c;
                });
            }).Build();

            button.onClick.Invoke();
            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(receivedTarget, Is.SameAs(target));
            Assert.That(receivedContainer, Is.SameAs(container));

            container.Dispose();

            button.onClick.Invoke();
            Assert.That(callCount, Is.EqualTo(1));

            Object.DestroyImmediate(button.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkButtonOnClick_WhenButtonAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            var button = new GameObject().AddComponent<Button>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(new object()).LinkButtonOnClick(button, (_, _) => { });
            }).Build();

            Object.Destroy(button.gameObject);
            yield return null;

            Assert.That(button == null, Is.True);
            Assert.DoesNotThrow(() => container.Dispose());
        }

        [Test]
        public void LinkToggleOnValueChanged_InvokesCallbackAndRemovesListenerOnDispose()
        {
            var toggle = new GameObject().AddComponent<Toggle>();
            var target = new object();
            int callCount = 0;
            bool receivedValue = false;

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(target).LinkToggleOnValueChanged(toggle, (o, c, v) =>
                {
                    callCount++;
                    receivedValue = v;
                });
            }).Build();

            toggle.onValueChanged.Invoke(true);
            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(receivedValue, Is.True);

            container.Dispose();

            toggle.onValueChanged.Invoke(false);
            Assert.That(callCount, Is.EqualTo(1));

            Object.DestroyImmediate(toggle.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkToggleOnValueChanged_WhenToggleAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            var toggle = new GameObject().AddComponent<Toggle>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(new object()).LinkToggleOnValueChanged(toggle, (_, _, _) => { });
            }).Build();

            Object.Destroy(toggle.gameObject);
            yield return null;

            Assert.That(toggle == null, Is.True);
            Assert.DoesNotThrow(() => container.Dispose());
        }

        [Test]
        public void LinkSliderOnValueChanged_InvokesCallbackAndRemovesListenerOnDispose()
        {
            var slider = new GameObject().AddComponent<Slider>();
            var target = new object();
            int callCount = 0;
            float receivedValue = 0f;

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(target).LinkSliderOnValueChanged(slider, (o, c, v) =>
                {
                    callCount++;
                    receivedValue = v;
                });
            }).Build();

            slider.onValueChanged.Invoke(0.75f);
            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(receivedValue, Is.EqualTo(0.75f));

            container.Dispose();

            slider.onValueChanged.Invoke(0.25f);
            Assert.That(callCount, Is.EqualTo(1));

            Object.DestroyImmediate(slider.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkSliderOnValueChanged_WhenSliderAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            var slider = new GameObject().AddComponent<Slider>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(new object()).LinkSliderOnValueChanged(slider, (_, _, _) => { });
            }).Build();

            Object.Destroy(slider.gameObject);
            yield return null;

            Assert.That(slider == null, Is.True);
            Assert.DoesNotThrow(() => container.Dispose());
        }

        [UnityTest]
        public IEnumerator LinkButtonOnClick_WhenComponentOnlyDestroyed_DoesNotThrowOnDispose()
        {
            var go = new GameObject();
            var button = go.AddComponent<Button>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(new object()).LinkButtonOnClick(button, (_, _) => { });
            }).Build();

            Object.Destroy(button);
            yield return null;

            Assert.That(button == null, Is.True);
            Assert.That(go != null, Is.True);
            Assert.DoesNotThrow(() => container.Dispose());

            Object.Destroy(go);
        }

        [Test]
        public void LinkButtonOnClick_WhenOnClickNullBeforeDispose_DoesNotThrowOnDispose()
        {
            var button = new GameObject().AddComponent<Button>();

            var container = new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(new object()).LinkButtonOnClick(button, (_, _) => { });
            }).Build();

            button.onClick = null;
            Assert.DoesNotThrow(() => container.Dispose());

            Object.DestroyImmediate(button.gameObject);
        }
    }
}
