#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using ManualDi.Async.Unity3d.Samples.Ticking;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ManualDi.Async.Unity3d.Tests.PlayMode
{
    public class TestTicking
    {
        private sealed class DelegateTickable : ITickable
        {
            private readonly Action _onTick;

            public DelegateTickable(Action onTick)
            {
                _onTick = onTick;
            }

            public void Tick()
            {
                _onTick.Invoke();
            }
        }

        private sealed class CountingTickable : ITickable
        {
            public int Count;

            public void Tick()
            {
                Count++;
            }
        }

        private sealed class ChildTickable : ITickable, IDisposable
        {
            public int TickCount;
            public bool Disposed;

            public void Tick()
            {
                TickCount++;
            }

            public void Dispose()
            {
                Disposed = true;
            }
        }

        [Test]
        public void Add_BeforeTick_ExecutesOnFirstTick()
        {
            var container = new TickableContainerTickable();
            var count = 0;
            var a = new DelegateTickable(() => count++);

            container.Add(a);

            container.Tick();
            Assert.That(count, Is.EqualTo(1));

            container.Tick();
            Assert.That(count, Is.EqualTo(2));
        }

        [Test]
        public void Remove_OutsideTick_TakesEffectImmediately()
        {
            var container = new TickableContainerTickable();
            var count = 0;
            var a = new DelegateTickable(() => count++);

            container.Add(a);
            container.Remove(a);
            container.Tick();
            Assert.That(count, Is.EqualTo(0));

            container.Add(a);
            container.Tick();
            Assert.That(count, Is.EqualTo(1));

            container.Remove(a);
            container.Tick();
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void RemoveThenAdd_OutsideTick_DoesNotDropFrameOrDuplicate()
        {
            var container = new TickableContainerTickable();
            var count = 0;
            var a = new DelegateTickable(() => count++);

            container.Add(a);
            container.Tick();
            Assert.That(count, Is.EqualTo(1));

            container.Remove(a);
            container.Add(a);
            container.Tick();
            Assert.That(count, Is.EqualTo(2));

            container.Tick();
            Assert.That(count, Is.EqualTo(3));
        }

        [Test]
        public void Add_DuringTick_DoesNotExecuteUntilNextTick()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var added = false;
            var b = new DelegateTickable(() => log.Add("B"));
            var a = new DelegateTickable(() =>
            {
                log.Add("A");
                if (!added)
                {
                    added = true;
                    container.Add(b);
                }
            });

            container.Add(a);

            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A" }));

            log.Clear();
            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "B" }));
        }

        [Test]
        public void Remove_LaterTickableDuringTick_DoesNotTickSameFrameAndRemainsRemoved()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var removed = false;
            var b = new DelegateTickable(() => log.Add("B"));
            var c = new DelegateTickable(() => log.Add("C"));
            var a = new DelegateTickable(() =>
            {
                log.Add("A");
                if (!removed)
                {
                    removed = true;
                    container.Remove(b);
                }
            });

            container.Add(a);
            container.Add(b);
            container.Add(c);

            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "C" }));

            log.Clear();
            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "C" }));
        }

        [Test]
        public void Remove_SelfDuringTick_TicksOnceAndRemovedAfterward()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            ITickable? a = null;
            a = new DelegateTickable(() =>
            {
                log.Add("A");
                container.Remove(a!);
            });
            var b = new DelegateTickable(() => log.Add("B"));

            container.Add(a);
            container.Add(b);

            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "B" }));

            log.Clear();
            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "B" }));
        }

        [Test]
        public void AddThenRemove_DuringSameTick_NeverTicks()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var b = new DelegateTickable(() => log.Add("B"));
            var a = new DelegateTickable(() =>
            {
                log.Add("A");
                container.Add(b);
                container.Remove(b);
            });

            container.Add(a);

            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A" }));

            log.Clear();
            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A" }));
        }

        [Test]
        public void RemoveThenAdd_DuringSameTick_LaterTickable_KeepsWithoutDuplicatingOrDroppingFrame()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var toggled = false;
            var b = new DelegateTickable(() => log.Add("B"));
            var a = new DelegateTickable(() =>
            {
                log.Add("A");
                if (!toggled)
                {
                    toggled = true;
                    container.Remove(b);
                    container.Add(b);
                }
            });

            container.Add(a);
            container.Add(b);

            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "B" }));

            log.Clear();
            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "B" }));
        }

        [Test]
        public void RemoveThenAdd_DuringSameTick_EarlierTickable_KeepsWithoutDuplicatingOrDroppingFrame()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var toggled = false;
            var a = new DelegateTickable(() => log.Add("A"));
            var b = new DelegateTickable(() =>
            {
                log.Add("B");
                if (!toggled)
                {
                    toggled = true;
                    container.Remove(a);
                    container.Add(a);
                }
            });

            container.Add(a);
            container.Add(b);

            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "B" }));

            log.Clear();
            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "B" }));
        }

        [Test]
        public void DuplicateRemoveThenAdd_DuringSameTick_KeepsWithoutDuplicatingOrDroppingFrame()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var toggled = false;
            var b = new DelegateTickable(() => log.Add("B"));
            var a = new DelegateTickable(() =>
            {
                log.Add("A");
                if (!toggled)
                {
                    toggled = true;
                    container.Remove(b);
                    container.Remove(b);
                    container.Add(b);
                }
            });

            container.Add(a);
            container.Add(b);

            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "B" }));

            log.Clear();
            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "A", "B" }));
        }

        [Test]
        public void Clear_DuringTick_StopsRemainingTicksAndPreservesPostClearAdds()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var c = new DelegateTickable(() => log.Add("C"));
            var d = new DelegateTickable(() => log.Add("D"));
            var b = new DelegateTickable(() => log.Add("B"));
            var a = new DelegateTickable(() =>
            {
                log.Add("A");
                container.Add(c);
                container.Clear();
                container.Add(d);
            });

            container.Add(a);
            container.Add(b);

            Assert.DoesNotThrow(() => container.Tick());
            Assert.That(log, Is.EqualTo(new[] { "A" }));

            log.Clear();
            container.Tick();
            Assert.That(log, Is.EqualTo(new[] { "D" }));
        }

        [Test]
        public void Clear_ThenAddThenRemove_DuringTick_LeavesContainerEmpty()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var d = new DelegateTickable(() => log.Add("D"));
            var b = new DelegateTickable(() => log.Add("B"));
            var a = new DelegateTickable(() =>
            {
                log.Add("A");
                container.Clear();
                container.Add(d);
                container.Remove(d);
            });

            container.Add(a);
            container.Add(b);

            Assert.DoesNotThrow(() => container.Tick());
            Assert.That(log, Is.EqualTo(new[] { "A" }));

            log.Clear();
            container.Tick();
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void Tick_WhenTickableThrows_ResetsTickingStateAndFlushesPendingAddsAndRemoves()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var b = new DelegateTickable(() => log.Add("B"));
            var c = new DelegateTickable(() => log.Add("C"));
            var d = new DelegateTickable(() => log.Add("D"));
            var a = new DelegateTickable(() =>
            {
                log.Add("A");
                container.Remove(b);
                container.Add(c);
                throw new InvalidOperationException("boom");
            });

            container.Add(a);
            container.Add(b);

            Assert.Throws<InvalidOperationException>(() => container.Tick());
            Assert.That(log, Is.EqualTo(new[] { "A" }));

            // Outside Tick(), mutations must apply immediately because _isTicking was reset.
            container.Remove(a);
            container.Add(d);

            log.Clear();
            Assert.DoesNotThrow(() => container.Tick());
            Assert.That(log, Is.EqualTo(new[] { "C", "D" }));
        }

        [Test]
        public void Tick_WhenTickableThrowsAfterClear_ResetsTickingAndClearStateAndPreservesPostClearAdds()
        {
            var container = new TickableContainerTickable();
            var log = new List<string>();
            var b = new DelegateTickable(() => log.Add("B"));
            var c = new DelegateTickable(() => log.Add("C"));
            var a = new DelegateTickable(() =>
            {
                log.Add("A");
                container.Clear();
                container.Add(c);
                throw new InvalidOperationException("boom");
            });

            container.Add(a);
            container.Add(b);

            Assert.Throws<InvalidOperationException>(() => container.Tick());
            Assert.That(log, Is.EqualTo(new[] { "A" }));

            log.Clear();
            Assert.DoesNotThrow(() => container.Tick());
            Assert.That(log, Is.EqualTo(new[] { "C" }));
        }

        [Test]
        public void Tick_SteadyState_AllocatesZeroGcMemory()
        {
            var container = new TickableContainerTickable();
            var a = new CountingTickable();
            var b = new CountingTickable();
            var c = new CountingTickable();

            container.Add(a);
            container.Add(b);
            container.Add(c);

            container.Tick();
            container.Tick();

            Assert.That(() => container.Tick(), new NUnit.Framework.Constraints.NotConstraint(new UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint()));
            Assert.That(a.Count, Is.EqualTo(3));
            Assert.That(b.Count, Is.EqualTo(3));
            Assert.That(c.Count, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator TickableService_AddedBeforeFirstUpdate_TicksOnFirstFrame()
        {
            var go = new GameObject("TickableServiceTest");
            try
            {
                var service = go.AddComponent<TickableService>();
                var log = new List<string>();

                service.Add(new DelegateTickable(() => log.Add("PreUpdate")), TickType.PreUpdate);
                service.Add(new DelegateTickable(() => log.Add("Update")), TickType.Update);

                yield return null;

                Assert.That(log, Is.EqualTo(new[] { "PreUpdate", "Update" }));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [UnityTest]
        public IEnumerator TickableService_LinkTickable_DisposingChildContainerDuringTick_DoesNotTickRemovedChildInSameFrame()
        {
            var go = new GameObject("TickableServiceLinkTest");
            IDiContainer? parentContainer = null;
            IDiContainer? childContainer = null;
            try
            {
                var service = go.AddComponent<TickableService>();
                var parentTickCount = 0;
                var disposedChild = false;
                var parentTickable = new DelegateTickable(() =>
                {
                    parentTickCount++;
                    if (!disposedChild && childContainer != null)
                    {
                        disposedChild = true;
                        var disposeTask = childContainer.DisposeAsync();
                        Assert.That(disposeTask.IsCompletedSuccessfully, Is.True);
                    }
                });
                var childTickable = new ChildTickable();

                var parentBindings = new DiContainerBindings();
                parentBindings.Bind<ITickableService>().FromInstance(service);
                parentBindings.Bind<DelegateTickable>().FromInstance(parentTickable).LinkTickable();
                var parentBuildTask = parentBindings.Build(CancellationToken.None);
                Assert.That(parentBuildTask.IsCompletedSuccessfully, Is.True);
                parentContainer = parentBuildTask.Result;

                var childBindings = new DiContainerBindings().WithParentContainer(parentContainer);
                childBindings.Bind<ChildTickable>().FromInstance(childTickable).LinkTickable();
                var childBuildTask = childBindings.Build(CancellationToken.None);
                Assert.That(childBuildTask.IsCompletedSuccessfully, Is.True);
                childContainer = childBuildTask.Result;

                yield return null;

                Assert.That(parentTickCount, Is.EqualTo(1));
                Assert.That(childTickable.Disposed, Is.True);
                Assert.That(childTickable.TickCount, Is.EqualTo(0));

                yield return null;

                Assert.That(parentTickCount, Is.EqualTo(2));
                Assert.That(childTickable.TickCount, Is.EqualTo(0));
            }
            finally
            {
                if (childContainer != null)
                {
                    var vt = childContainer.DisposeAsync();
                    if (!vt.IsCompletedSuccessfully)
                    {
                        vt.AsTask().GetAwaiter().GetResult();
                    }
                }

                if (parentContainer != null)
                {
                    var vt = parentContainer.DisposeAsync();
                    if (!vt.IsCompletedSuccessfully)
                    {
                        vt.AsTask().GetAwaiter().GetResult();
                    }
                }

                Object.DestroyImmediate(go);
            }
        }

        [UnityTest]
        public IEnumerator TickableService_OnDestroyDuringTick_StopsRemainingTickablesWithoutThrowing()
        {
            var go = new GameObject("TickableServiceDestroyTest");
            try
            {
                var service = go.AddComponent<TickableService>();
                var aCount = 0;
                var bCount = 0;
                var cCount = 0;

                service.Add(new DelegateTickable(() =>
                {
                    aCount++;
                    Object.DestroyImmediate(go);
                }), TickType.PreUpdate);
                service.Add(new DelegateTickable(() => bCount++), TickType.PreUpdate);
                service.Add(new DelegateTickable(() => cCount++), TickType.Update);

                yield return null;

                Assert.That(aCount, Is.EqualTo(1));
                Assert.That(bCount, Is.EqualTo(0));
                Assert.That(cCount, Is.EqualTo(0));
            }
            finally
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }
        }
    }
}
