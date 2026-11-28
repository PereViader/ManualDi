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
            DiContainer container = null!;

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
            DiContainer container = null!;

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
            DiContainer container = null!;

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
            DiContainer container = null!;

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
    }
}
