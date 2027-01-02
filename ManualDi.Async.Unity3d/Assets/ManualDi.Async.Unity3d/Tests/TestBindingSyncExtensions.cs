using System;
using System.Collections;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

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

        private sealed class TestAddedComponent : MonoBehaviour
        {
        }

        private sealed class TestInactiveChildComponent : MonoBehaviour
        {
        }

        #region BindingLinkExtensions (LinkDontDestroyOnLoad)

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_MovesObjectToDontDestroyOnLoadScene()
        {
            var go = new GameObject("DontDestroyChild");
            var image = go.AddComponent<Image>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad();
                }).Build(ct);
            });

            Assert.That(image.gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
            Object.Destroy(image.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenSetAsRootTransformFalseAndOriginallyRoot_MovesToDontDestroyOnLoad()
        {
            var go = new GameObject("DontDestroyRoot");
            var image = go.AddComponent<Image>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad(setAsRootTransform: false);
                }).Build(ct);
            });

            Assert.That(image.transform.parent, Is.Null);
            Assert.That(image.gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
            yield return null;

            Assert.That(image != null, Is.True);
            Object.Destroy(image.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenSetAsRootTransformFalseWithParent_KeepsParentAndDoesNotMoveScene()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            var image = child.AddComponent<Image>();
            IDiContainer container = null!;

            LogAssert.Expect(LogType.Warning, new Regex("DontDestroyOnLoad only works for root GameObjects"));

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad(setAsRootTransform: false);
                }).Build(ct);
            });

            Assert.That(image.transform.parent, Is.EqualTo(parent.transform));
            Assert.That(image.gameObject.scene.name, Is.Not.EqualTo("DontDestroyOnLoad"));

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
            Assert.That(image.transform.parent, Is.EqualTo(parent.transform));

            Object.Destroy(parent);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenKeepPreviousParentFalseAndParentAlive_DoesNotRestoreParentOnDispose()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            var image = child.AddComponent<Image>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad(keepPreviousParent: false);
                }).Build(ct);
            });

            Assert.That(image.transform.parent, Is.Null);
            Assert.That(image.gameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());

            Assert.That(image.transform.parent, Is.Null);

            Object.Destroy(parent);
            Object.Destroy(image.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenKeepPreviousParentFalseAndParentDestroyed_DoesNotDestroyOnDispose()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            var image = child.AddComponent<Image>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad(
                        keepPreviousParent: false,
                        destroyIfPreviousParentDestroyed: true);
                }).Build(ct);
            });

            Object.Destroy(parent);
            yield return null;

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
            yield return null;

            Assert.That(image != null, Is.True);
            Object.Destroy(image.gameObject);
        }

        [UnityTest]
        public IEnumerator LinkDontDestroyOnLoad_WhenDestroyIfPreviousParentDestroyedFalse_DoesNotDestroyOnDispose()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            var image = child.AddComponent<Image>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstance(image).LinkDontDestroyOnLoad(
                        keepPreviousParent: true,
                        destroyIfPreviousParentDestroyed: false);
                }).Build(ct);
            });

            Object.Destroy(parent);
            yield return null;

            yield return TestExtensions.Async(async _ => await container.DisposeAsync());
            yield return null;

            Assert.That(image != null, Is.True);
            Object.Destroy(image.gameObject);
        }

        #endregion

        #region BindingUnityEngineUiExtensions

        [Test]
        public async Task LinkButtonOnClick_WhenOnClickNullInitially_CreatesEventAndInvokesCallback()
        {
            var button = new GameObject().AddComponent<Button>();
            button.onClick = null;
            var callCount = 0;

            try
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(new object()).LinkButtonOnClick(button, (_, _) => callCount++);
                }).Build(CancellationToken.None);

                Assert.That(button.onClick, Is.Not.Null);
                button.onClick.Invoke();
                Assert.That(callCount, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(button.gameObject);
            }
        }

        [Test]
        public async Task LinkToggleOnValueChanged_WhenOnValueChangedNullInitially_CreatesEventAndPassesTargetAndContainer()
        {
            var toggle = new GameObject().AddComponent<Toggle>();
            toggle.onValueChanged = null;
            var target = new object();
            object receivedTarget = null;
            IDiContainer receivedContainer = null;
            var receivedValue = false;

            try
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(target).LinkToggleOnValueChanged(toggle, (o, c, v) =>
                    {
                        receivedTarget = o;
                        receivedContainer = c;
                        receivedValue = v;
                    });
                }).Build(CancellationToken.None);

                Assert.That(toggle.onValueChanged, Is.Not.Null);
                toggle.onValueChanged.Invoke(true);
                Assert.That(receivedTarget, Is.SameAs(target));
                Assert.That(receivedContainer, Is.SameAs(container));
                Assert.That(receivedValue, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(toggle.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator LinkToggleOnValueChanged_WhenComponentOnlyDestroyed_DoesNotThrowOnDispose()
        {
            var go = new GameObject();
            var toggle = go.AddComponent<Toggle>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(new object()).LinkToggleOnValueChanged(toggle, (_, _, _) => { });
                }).Build(ct);
            });

            Object.Destroy(toggle);
            yield return null;

            Assert.That(toggle == null, Is.True);
            Assert.That(go != null, Is.True);
            yield return TestExtensions.Async(async _ => await container.DisposeAsync());

            Object.Destroy(go);
        }

        [Test]
        public async Task LinkToggleOnValueChanged_WhenOnValueChangedNullBeforeDispose_DoesNotThrowOnDispose()
        {
            var toggle = new GameObject().AddComponent<Toggle>();
            try
            {
                var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(new object()).LinkToggleOnValueChanged(toggle, (_, _, _) => { });
                }).Build(CancellationToken.None);

                toggle.onValueChanged = null;
                await container.DisposeAsync();
            }
            finally
            {
                Object.DestroyImmediate(toggle.gameObject);
            }
        }

        [Test]
        public async Task LinkSliderOnValueChanged_WhenOnValueChangedNullInitially_CreatesEventAndPassesTargetAndContainer()
        {
            var slider = new GameObject().AddComponent<Slider>();
            slider.onValueChanged = null;
            var target = new object();
            object receivedTarget = null;
            IDiContainer receivedContainer = null;
            var receivedValue = 0f;

            try
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(target).LinkSliderOnValueChanged(slider, (o, c, v) =>
                    {
                        receivedTarget = o;
                        receivedContainer = c;
                        receivedValue = v;
                    });
                }).Build(CancellationToken.None);

                Assert.That(slider.onValueChanged, Is.Not.Null);
                slider.onValueChanged.Invoke(0.5f);
                Assert.That(receivedTarget, Is.SameAs(target));
                Assert.That(receivedContainer, Is.SameAs(container));
                Assert.That(receivedValue, Is.EqualTo(0.5f));
            }
            finally
            {
                Object.DestroyImmediate(slider.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator LinkSliderOnValueChanged_WhenComponentOnlyDestroyed_DoesNotThrowOnDispose()
        {
            var go = new GameObject();
            var slider = go.AddComponent<Slider>();
            IDiContainer container = null!;

            yield return TestExtensions.Async(async ct =>
            {
                container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(new object()).LinkSliderOnValueChanged(slider, (_, _, _) => { });
                }).Build(ct);
            });

            Object.Destroy(slider);
            yield return null;

            Assert.That(slider == null, Is.True);
            Assert.That(go != null, Is.True);
            yield return TestExtensions.Async(async _ => await container.DisposeAsync());

            Object.Destroy(go);
        }

        [Test]
        public async Task LinkSliderOnValueChanged_WhenOnValueChangedNullBeforeDispose_DoesNotThrowOnDispose()
        {
            var slider = new GameObject().AddComponent<Slider>();
            try
            {
                var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<object>().FromInstance(new object()).LinkSliderOnValueChanged(slider, (_, _, _) => { });
                }).Build(CancellationToken.None);

                slider.onValueChanged = null;
                await container.DisposeAsync();
            }
            finally
            {
                Object.DestroyImmediate(slider.gameObject);
            }
        }

        #endregion

        #region BindingUnity3dSyncExtensions

        [Test]
        public async Task FromGameObjectGetComponentInChildren_GetsComponentFromChild()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            var childImage = child.AddComponent<Image>();

            try
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromGameObjectGetComponentInChildren(parent);
                }).Build(CancellationToken.None);

                Assert.That(container.Resolve<Image>(), Is.SameAs(childImage));
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public async Task FromGameObjectGetComponentInParent_GetsComponentFromParent()
        {
            var parent = new GameObject("Parent");
            var parentImage = parent.AddComponent<Image>();
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);

            try
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromGameObjectGetComponentInParent(child);
                }).Build(CancellationToken.None);

                Assert.That(container.Resolve<Image>(), Is.SameAs(parentImage));
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [UnityTest]
        public IEnumerator FromGameObjectAddComponent_WhenDestroyOnDisposeFalse_KeepsComponentAfterDispose()
        {
            var go = new GameObject();
            Image resolved = null!;

            yield return TestExtensions.Async(async ct =>
            {
                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromGameObjectAddComponent(go, destroyOnDispose: false);
                }).Build(ct);

                resolved = container.Resolve<Image>();
                Assert.That(resolved, Is.Not.Null);
            });

            yield return null;

            Assert.That(go.GetComponent<Image>(), Is.SameAs(resolved));
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator FromInstantiateComponent_InstantiatesWithParentAndWorldPositionStaysAndRespectsDestroyOnDispose()
        {
            var prefab = new GameObject("Prefab").AddComponent<Image>();
            prefab.transform.position = new Vector3(10f, 0f, 0f);
            var parent = new GameObject("Parent");
            parent.transform.position = new Vector3(100f, 0f, 0f);

            Image instanceDestroy = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerDestroy = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateComponent(prefab, parent: parent.transform, worldPositionStays: true, destroyOnDispose: true);
                }).Build(ct);

                instanceDestroy = containerDestroy.Resolve<Image>();
                Assert.That(instanceDestroy, Is.Not.SameAs(prefab));
                Assert.That(instanceDestroy.transform.parent, Is.EqualTo(parent.transform));
                Assert.That(Vector3.Distance(instanceDestroy.transform.position, new Vector3(10f, 0f, 0f)), Is.LessThan(0.01f));
            });

            yield return null;
            Assert.That(instanceDestroy == null, Is.True);

            Image instanceKeep = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerKeep = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateComponent(prefab, parent: parent.transform, worldPositionStays: false, destroyOnDispose: false);
                }).Build(ct);

                instanceKeep = containerKeep.Resolve<Image>();
                Assert.That(Vector3.Distance(instanceKeep.transform.localPosition, new Vector3(10f, 0f, 0f)), Is.LessThan(0.01f));
            });

            yield return null;
            Assert.That(instanceKeep != null, Is.True);

            Object.Destroy(parent);
            Object.Destroy(prefab.gameObject);
        }

        [UnityTest]
        public IEnumerator FromInstantiateGameObjectGetComponent_RespectsDestroyOnDispose()
        {
            var prefab = new GameObject("Prefab");
            prefab.AddComponent<Image>();

            Image instanceDestroy = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerDestroy = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectGetComponent(prefab, destroyOnDispose: true);
                }).Build(ct);

                instanceDestroy = containerDestroy.Resolve<Image>();
                Assert.That(instanceDestroy, Is.Not.Null);
                Assert.That(instanceDestroy.gameObject, Is.Not.SameAs(prefab));
            });

            yield return null;
            Assert.That(instanceDestroy == null, Is.True);

            Image instanceKeep = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerKeep = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectGetComponent(prefab, destroyOnDispose: false);
                }).Build(ct);

                instanceKeep = containerKeep.Resolve<Image>();
            });

            yield return null;
            Assert.That(instanceKeep != null, Is.True);

            Object.Destroy(instanceKeep.gameObject);
            Object.Destroy(prefab);
        }

        [UnityTest]
        public IEnumerator FromInstantiateGameObjectGetComponentInChildren_InstantiatesAndRespectsDestroyOnDispose()
        {
            var prefab = new GameObject("PrefabRoot");
            var child = new GameObject("PrefabChild");
            child.transform.SetParent(prefab.transform);
            var prefabChildImage = child.AddComponent<Image>();
            var parent = new GameObject("Parent");

            GameObject instanceRoot = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerDestroy = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectGetComponentInChildren(prefab, parent: parent.transform, destroyOnDispose: true);
                }).Build(ct);

                var instanceImage = containerDestroy.Resolve<Image>();
                instanceRoot = instanceImage.transform.parent.gameObject;
                Assert.That(instanceImage, Is.Not.Null);
                Assert.That(instanceImage, Is.Not.SameAs(prefabChildImage));
                Assert.That(instanceRoot, Is.Not.SameAs(prefab));
                Assert.That(instanceRoot.transform.parent, Is.EqualTo(parent.transform));
            });

            yield return null;
            Assert.That(instanceRoot == null, Is.True);

            Image keptImage = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerKeep = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectGetComponentInChildren(prefab, destroyOnDispose: false);
                }).Build(ct);

                keptImage = containerKeep.Resolve<Image>();
            });

            yield return null;
            Assert.That(keptImage != null, Is.True);

            Object.Destroy(keptImage.transform.parent.gameObject);
            Object.Destroy(parent);
            Object.Destroy(prefab);
        }

        [UnityTest]
        public IEnumerator FromInstantiateGameObjectAddComponent_InstantiatesAddsComponentAndRespectsDestroyOnDispose()
        {
            var prefab = new GameObject("Prefab");
            var parent = new GameObject("Parent");

            TestAddedComponent added = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerDestroy = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<TestAddedComponent>().FromInstantiateGameObjectAddComponent(prefab, parent: parent.transform, destroyOnDispose: true);
                }).Build(ct);

                added = containerDestroy.Resolve<TestAddedComponent>();
                Assert.That(added, Is.Not.Null);
                Assert.That(added.gameObject, Is.Not.SameAs(prefab));
                Assert.That(added.transform.parent, Is.EqualTo(parent.transform));
                Assert.That(prefab.GetComponent<TestAddedComponent>(), Is.Null);
            });

            yield return null;
            Assert.That(added == null, Is.True);

            TestAddedComponent kept = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerKeep = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<TestAddedComponent>().FromInstantiateGameObjectAddComponent(prefab, destroyOnDispose: false);
                }).Build(ct);

                kept = containerKeep.Resolve<TestAddedComponent>();
            });

            yield return null;
            Assert.That(kept != null, Is.True);

            Object.Destroy(kept.gameObject);
            Object.Destroy(parent);
            Object.Destroy(prefab);
        }

        [Test]
        public async Task FromObjectResource_LoadsResourceAsset()
        {
            await using var container = await new DiContainerBindings().Install(b =>
            {
                b.Bind<TextAsset>().FromObjectResource("TestResourceText");
                b.Bind<GameObject>().FromObjectResource("ResourceGetComponentPrefab");
            }).Build(CancellationToken.None);

            var textAsset = container.Resolve<TextAsset>();
            var prefab = container.Resolve<GameObject>();

            Assert.That(textAsset, Is.Not.Null);
            Assert.That(textAsset.text, Is.EqualTo("Hello ManualDi Resource"));
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.GetComponent<Image>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator FromInstantiateGameObjectResourceGetComponent_InstantiatesAndRespectsDestroyOnDispose()
        {
            var parent = new GameObject("Parent");

            Image image = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerDestroy = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectResourceGetComponent("ResourceGetComponentPrefab", parent: parent.transform, destroyOnDispose: true);
                }).Build(ct);

                image = containerDestroy.Resolve<Image>();
                Assert.That(image, Is.Not.Null);
                Assert.That(image.transform.parent, Is.EqualTo(parent.transform));
            });

            yield return null;
            Assert.That(image == null, Is.True);

            Image kept = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerKeep = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectResourceGetComponent("ResourceGetComponentPrefab", destroyOnDispose: false);
                }).Build(ct);

                kept = containerKeep.Resolve<Image>();
            });

            yield return null;
            Assert.That(kept != null, Is.True);

            Object.Destroy(kept.gameObject);
            Object.Destroy(parent);
        }

        [UnityTest]
        public IEnumerator FromInstantiateGameObjectResourceGetComponentInChildren_InstantiatesAndRespectsDestroyOnDispose()
        {
            var parent = new GameObject("Parent");

            GameObject root = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerDestroy = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectResourceGetComponentInChildren("ResourceGetComponentInChildrenPrefab", parent: parent.transform, destroyOnDispose: true);
                }).Build(ct);

                var image = containerDestroy.Resolve<Image>();
                root = image.transform.parent.gameObject;
                Assert.That(image, Is.Not.Null);
                Assert.That(root.transform.parent, Is.EqualTo(parent.transform));
            });

            yield return null;
            Assert.That(root == null, Is.True);

            Image kept = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerKeep = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectResourceGetComponentInChildren("ResourceGetComponentInChildrenPrefab", destroyOnDispose: false);
                }).Build(ct);

                kept = containerKeep.Resolve<Image>();
            });

            yield return null;
            Assert.That(kept != null, Is.True);

            Object.Destroy(kept.transform.parent.gameObject);
            Object.Destroy(parent);
        }

        [UnityTest]
        public IEnumerator FromInstantiateGameObjectResourceAddComponent_InstantiatesAddsComponentAndRespectsDestroyOnDispose()
        {
            var parent = new GameObject("Parent");

            TestAddedComponent added = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerDestroy = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<TestAddedComponent>().FromInstantiateGameObjectResourceAddComponent("ResourceGetComponentPrefab", parent: parent.transform, destroyOnDispose: true);
                }).Build(ct);

                added = containerDestroy.Resolve<TestAddedComponent>();
                Assert.That(added, Is.Not.Null);
                Assert.That(added.transform.parent, Is.EqualTo(parent.transform));
            });

            yield return null;
            Assert.That(added == null, Is.True);

            TestAddedComponent kept = null!;
            yield return TestExtensions.Async(async ct =>
            {
                await using var containerKeep = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<TestAddedComponent>().FromInstantiateGameObjectResourceAddComponent("ResourceGetComponentPrefab", destroyOnDispose: false);
                }).Build(ct);

                kept = containerKeep.Resolve<TestAddedComponent>();
            });

            yield return null;
            Assert.That(kept != null, Is.True);

            Object.Destroy(kept.gameObject);
            Object.Destroy(parent);
        }

        [Test]
        public async Task FromGameObjectGetComponentInChildren_WhenChildInactive_RespectsIncludeInactive()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);
            child.SetActive(false);
            var childImage = child.AddComponent<Image>();

            try
            {
                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromGameObjectGetComponentInChildren(parent);
                    }).Build(CancellationToken.None);

                    Assert.Fail("Expected InvalidOperationException when child is inactive and includeInactive is omitted");
                }
                catch (InvalidOperationException)
                {
                }

                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromGameObjectGetComponentInChildren(parent, includeInactive: false);
                    }).Build(CancellationToken.None);

                    Assert.Fail("Expected InvalidOperationException when child is inactive and includeInactive is false");
                }
                catch (InvalidOperationException)
                {
                }

                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromGameObjectGetComponentInChildren(parent, includeInactive: true);
                }).Build(CancellationToken.None);

                Assert.That(container.Resolve<Image>(), Is.SameAs(childImage));
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public async Task FromGameObjectGetComponentInParent_WhenParentInactive_RespectsIncludeInactive()
        {
            var parent = new GameObject("Parent");
            parent.SetActive(false);
            var parentImage = parent.AddComponent<Image>();
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform);

            try
            {
                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromGameObjectGetComponentInParent(child);
                    }).Build(CancellationToken.None);

                    Assert.Fail("Expected InvalidOperationException when parent is inactive and includeInactive is omitted");
                }
                catch (InvalidOperationException)
                {
                }

                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<Image>().FromGameObjectGetComponentInParent(child, includeInactive: false);
                    }).Build(CancellationToken.None);

                    Assert.Fail("Expected InvalidOperationException when parent is inactive and includeInactive is false");
                }
                catch (InvalidOperationException)
                {
                }

                await using var container = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromGameObjectGetComponentInParent(child, includeInactive: true);
                }).Build(CancellationToken.None);

                Assert.That(container.Resolve<Image>(), Is.SameAs(parentImage));
            }
            finally
            {
                Object.DestroyImmediate(parent);
            }
        }

        [UnityTest]
        public IEnumerator FromInstantiateGameObjectGetComponentInChildren_WhenChildInactive_RespectsIncludeInactive()
        {
            var prefab = new GameObject("PrefabRoot");
            var child = new GameObject("InactiveChild");
            child.transform.SetParent(prefab.transform);
            child.SetActive(false);
            var prefabChildComponent = child.AddComponent<TestInactiveChildComponent>();

            try
            {
                yield return TestExtensions.Async(async ct =>
                {
                    try
                    {
                        await using var _ = await new DiContainerBindings().Install(b =>
                        {
                            b.Bind<TestInactiveChildComponent>().FromInstantiateGameObjectGetComponentInChildren(prefab);
                        }).Build(ct);

                        Assert.Fail("Expected InvalidOperationException when child is inactive and includeInactive is omitted");
                    }
                    catch (InvalidOperationException)
                    {
                    }
                });

                yield return null;

                var remaining = Object.FindObjectsByType<TestInactiveChildComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.That(remaining, Has.Length.EqualTo(1));
                Assert.That(remaining[0], Is.SameAs(prefabChildComponent));

                GameObject resolvedRoot = null!;
                yield return TestExtensions.Async(async ct =>
                {
                    await using var container = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<TestInactiveChildComponent>().FromInstantiateGameObjectGetComponentInChildren(prefab, includeInactive: true);
                    }).Build(ct);

                    var resolved = container.Resolve<TestInactiveChildComponent>();
                    resolvedRoot = resolved.transform.parent.gameObject;
                    Assert.That(resolved, Is.Not.Null);
                    Assert.That(resolved, Is.Not.SameAs(prefabChildComponent));
                    Assert.That(resolved.gameObject.activeSelf, Is.False);
                });

                yield return null;

                Assert.That(resolvedRoot == null, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(prefab);
            }
        }

        [UnityTest]
        public IEnumerator FromInstantiateGameObjectResourceGetComponentInChildren_WhenChildInactive_RespectsIncludeInactive()
        {
            yield return TestExtensions.Async(async ct =>
            {
                try
                {
                    await using var _ = await new DiContainerBindings().Install(b =>
                    {
                        b.Bind<CanvasGroup>().FromInstantiateGameObjectResourceGetComponentInChildren("ResourceGetComponentInChildrenPrefab");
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
                    b.Bind<CanvasGroup>().FromInstantiateGameObjectResourceGetComponentInChildren("ResourceGetComponentInChildrenPrefab", includeInactive: true);
                }).Build(ct);

                var canvasGroup = container.Resolve<CanvasGroup>();
                root = canvasGroup.transform.parent.gameObject;
                Assert.That(canvasGroup, Is.Not.Null);
                Assert.That(canvasGroup.gameObject.activeSelf, Is.False);
            });

            yield return null;

            Assert.That(root == null, Is.True);
        }

        [Test]
        public async Task FromObjectResource_WhenResourceMissing_ThrowsInvalidOperationExceptionWithPathAndType()
        {
            try
            {
                await using var _ = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<TextAsset>().FromObjectResource("NonExistentResourcePath");
                }).Build(CancellationToken.None);

                Assert.Fail("Expected InvalidOperationException when resource is missing");
            }
            catch (InvalidOperationException ex)
            {
                Assert.That(ex.Message, Does.Contain("NonExistentResourcePath"));
                Assert.That(ex.Message, Does.Contain(typeof(TextAsset).FullName));
            }
        }

        [Test]
        public async Task FromInstantiateGameObjectResourceGetComponent_WhenResourceMissing_ThrowsInvalidOperationExceptionWithPath()
        {
            try
            {
                await using var _ = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectResourceGetComponent("NonExistentPrefabPath");
                }).Build(CancellationToken.None);

                Assert.Fail("Expected InvalidOperationException when resource is missing");
            }
            catch (InvalidOperationException ex)
            {
                Assert.That(ex.Message, Does.Contain("NonExistentPrefabPath"));
            }
        }

        [Test]
        public async Task FromInstantiateGameObjectResourceGetComponentInChildren_WhenResourceMissing_ThrowsInvalidOperationExceptionWithPath()
        {
            try
            {
                await using var _ = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<Image>().FromInstantiateGameObjectResourceGetComponentInChildren("NonExistentPrefabPath");
                }).Build(CancellationToken.None);

                Assert.Fail("Expected InvalidOperationException when resource is missing");
            }
            catch (InvalidOperationException ex)
            {
                Assert.That(ex.Message, Does.Contain("NonExistentPrefabPath"));
            }
        }

        [Test]
        public async Task FromInstantiateGameObjectResourceAddComponent_WhenResourceMissing_ThrowsInvalidOperationExceptionWithPath()
        {
            try
            {
                await using var _ = await new DiContainerBindings().Install(b =>
                {
                    b.Bind<TestAddedComponent>().FromInstantiateGameObjectResourceAddComponent("NonExistentPrefabPath");
                }).Build(CancellationToken.None);

                Assert.Fail("Expected InvalidOperationException when resource is missing");
            }
            catch (InvalidOperationException ex)
            {
                Assert.That(ex.Message, Does.Contain("NonExistentPrefabPath"));
            }
        }

        #endregion
    }
}
