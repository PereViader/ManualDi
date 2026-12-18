using NUnit.Framework;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ManualDi.Async.Unity3d.Tests.PlayMode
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
            
            yield return TestExtensions.Async(async ct =>
            {
                await entryPoint.Initiate(new TestInstallerData(b =>
                {
                    b.QueueDispose(() => disposed = true);
                }), ct);
            });
        
            GameObject.Destroy(entryPoint.gameObject);
        
            yield return null;
        
            Assert.That(disposed, Is.True);
        }

        [UnityTest]
        public IEnumerator FromGameObjectAddComponent_AddsComponentThenRemovesIt()
        {
            var gameObject = new GameObject();
            
            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromGameObjectAddComponent(gameObject);
                }).Build(ct);
                
                Assert.That(gameObject.GetComponent<Image>(), Is.Not.Null);
            });

            yield return null;
            
            Assert.That(gameObject.GetComponent<Image>(), Is.Null);
        }
        
        [Test]
        public async Task FromGameObjectGetComponent_GetsComponent()
        {
            var gameObject = new GameObject();
            var image = gameObject.AddComponent<Image>();
            
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromGameObjectGetComponent(gameObject);
            }).Build(CancellationToken.None);
            
            Assert.That(image, Is.EqualTo(container.Resolve<Image>()));
        }
        
        [Test]
        public async Task FromGameObjectAddComponent_InstantiatesAndGetsComponent()
        {
            var gameObject = new GameObject();
            gameObject.AddComponent<Image>();
            
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<Image>().FromInstantiateGameObjectGetComponent(gameObject, parent: gameObject.transform);
            }).Build(CancellationToken.None);

            var containerInstance = container.Resolve<Image>();
            var instance = gameObject.transform.GetChild(0).GetComponent<Image>();
            Assert.That(instance, Is.EqualTo(containerInstance));
        }

        [UnityTest]
        public IEnumerator FromInstantiateComponent_WhenGameObjectAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            var prefab = new GameObject().AddComponent<Image>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateComponent(prefab);
                }).Build(ct);
            });

            var instance = container.Resolve<Image>();
            Object.Destroy(instance.gameObject);

            yield return null;

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());

            Object.Destroy(prefab.gameObject);
        }

        [UnityTest]
        public IEnumerator FromInstantiateComponent_WhenComponentAlreadyDestroyed_DestroysGameObjectAndDoesNotThrowOnDispose()
        {
            var prefab = new GameObject().AddComponent<Image>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateComponent(prefab);
                }).Build(ct);
            });

            var instance = container.Resolve<Image>();
            var instanceGo = instance.gameObject;
            Object.Destroy(instance);

            yield return null;

            Assert.That(instance == null, Is.True);
            Assert.That(instanceGo != null, Is.True);

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());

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
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad();
                }).Build(ct);
            });

            Object.Destroy(image.gameObject);

            yield return null;

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());

            Object.Destroy(parent);
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenOriginallyRoot_DoesNotDestroyOnDispose()
        {
            var image = new GameObject().AddComponent<Image>();

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad(destroyIfPreviousParentDestroyed: true);
                }).Build(ct);
            });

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
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad(destroyIfPreviousParentDestroyed: true);
                }).Build(ct);
            });

            Object.Destroy(parent);

            yield return null;

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());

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

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad();
                }).Build(ct);

                Assert.That(image.transform.parent, Is.Null);
            });

            Assert.That(image.transform.parent, Is.EqualTo(parent.transform));

            Object.Destroy(parent);
            yield return null;
        }

        [Test]
        public async Task LinkButtonOnClick_InvokesCallbackAndRemovesListenerOnDispose()
        {
            var button = new GameObject().AddComponent<Button>();
            var target = new object();
            int callCount = 0;
            object receivedTarget = null;
            IDiContainer receivedContainer = null;

            var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(target).LinkButtonOnClick(button, (o, c) =>
                {
                    callCount++;
                    receivedTarget = o;
                    receivedContainer = c;
                });
            }).Build(CancellationToken.None);

            button.onClick.Invoke();
            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(receivedTarget, Is.SameAs(target));
            Assert.That(receivedContainer, Is.SameAs(container));

            await container.DisposeAsync();

            button.onClick.Invoke();
            Assert.That(callCount, Is.EqualTo(1));

            Object.DestroyImmediate(button.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkButtonOnClick_WhenButtonAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            var button = new GameObject().AddComponent<Button>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(new object()).LinkButtonOnClick(button, (_, _) => { });
                }).Build(ct);
            });

            Object.Destroy(button.gameObject);
            yield return null;

            Assert.That(button == null, Is.True);
            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
        }

        [Test]
        public async Task LinkToggleOnValueChanged_InvokesCallbackAndRemovesListenerOnDispose()
        {
            var toggle = new GameObject().AddComponent<Toggle>();
            var target = new object();
            int callCount = 0;
            bool receivedValue = false;

            var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(target).LinkToggleOnValueChanged(toggle, (o, c, v) =>
                {
                    callCount++;
                    receivedValue = v;
                });
            }).Build(CancellationToken.None);

            toggle.onValueChanged.Invoke(true);
            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(receivedValue, Is.True);

            await container.DisposeAsync();

            toggle.onValueChanged.Invoke(false);
            Assert.That(callCount, Is.EqualTo(1));

            Object.DestroyImmediate(toggle.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkToggleOnValueChanged_WhenToggleAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            var toggle = new GameObject().AddComponent<Toggle>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(new object()).LinkToggleOnValueChanged(toggle, (_, _, _) => { });
                }).Build(ct);
            });

            Object.Destroy(toggle.gameObject);
            yield return null;

            Assert.That(toggle == null, Is.True);
            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
        }

        [Test]
        public async Task LinkSliderOnValueChanged_InvokesCallbackAndRemovesListenerOnDispose()
        {
            var slider = new GameObject().AddComponent<Slider>();
            var target = new object();
            int callCount = 0;
            float receivedValue = 0f;

            var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(target).LinkSliderOnValueChanged(slider, (o, c, v) =>
                {
                    callCount++;
                    receivedValue = v;
                });
            }).Build(CancellationToken.None);

            slider.onValueChanged.Invoke(0.75f);
            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(receivedValue, Is.EqualTo(0.75f));

            await container.DisposeAsync();

            slider.onValueChanged.Invoke(0.25f);
            Assert.That(callCount, Is.EqualTo(1));

            Object.DestroyImmediate(slider.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkSliderOnValueChanged_WhenSliderAlreadyDestroyed_DoesNotThrowOnDispose()
        {
            var slider = new GameObject().AddComponent<Slider>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(new object()).LinkSliderOnValueChanged(slider, (_, _, _) => { });
                }).Build(ct);
            });

            Object.Destroy(slider.gameObject);
            yield return null;

            Assert.That(slider == null, Is.True);
            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
        }

        [UnityTest]
        public IEnumerator LinkButtonOnClick_WhenComponentOnlyDestroyed_DoesNotThrowOnDispose()
        {
            var go = new GameObject();
            var button = go.AddComponent<Button>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(new object()).LinkButtonOnClick(button, (_, _) => { });
                }).Build(ct);
            });

            Object.Destroy(button);
            yield return null;

            Assert.That(button == null, Is.True);
            Assert.That(go != null, Is.True);
            yield return TestExtensions.Async(async _ => await container.DisposeAsync());

            Object.Destroy(go);
        }

        [Test]
        public async Task LinkButtonOnClick_WhenOnClickNullBeforeDispose_DoesNotThrowOnDispose()
        {
            var button = new GameObject().AddComponent<Button>();

            var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<object>().FromInstance(new object()).LinkButtonOnClick(button, (_, _) => { });
            }).Build(CancellationToken.None);

            button.onClick = null;
            await container.DisposeAsync();

            Object.DestroyImmediate(button.gameObject);
        }
    }
}
