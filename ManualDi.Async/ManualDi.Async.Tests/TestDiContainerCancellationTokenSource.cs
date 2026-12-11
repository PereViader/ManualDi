using NUnit.Framework;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ManualDi.Async.Tests
{
    public class TestDiContainerCancellationTokenSource
    {
        [Test]
        public async Task TestWithCancellationTokenSource_UsesProvidedInstance()
        {
            var cts = new CancellationTokenSource();
            
            var container = await new DiContainerBindings()
                .WithCancellationTokenSource(cts)
                .Build(CancellationToken.None);

            Assert.That(container.CancellationToken, Is.EqualTo(cts.Token));
            Assert.That(cts.IsCancellationRequested, Is.False);

            cts.Cancel();
            Assert.That(container.CancellationToken.IsCancellationRequested, Is.True);
        }

        [Test]
        public async Task TestWithCancellationTokenSource_IsCancelledAndDisposedOnContainerDispose()
        {
            var cts = new CancellationTokenSource();
            
            var container = await new DiContainerBindings()
                .WithCancellationTokenSource(cts)
                .Build(CancellationToken.None);

            await container.DisposeAsync();

            Assert.That(cts.IsCancellationRequested, Is.True);
            // After CancellationTokenSource is disposed, accessing Token might throw ObjectDisposedException
            Assert.Throws<System.ObjectDisposedException>(() => _ = cts.Token);
        }

        [Test]
        public async Task TestWithCancellationTokenSource_BuildCancellationTokenCancelsContainer()
        {
            var cts = new CancellationTokenSource();
            using var buildCts = new CancellationTokenSource();
            
            var container = await new DiContainerBindings()
                .WithCancellationTokenSource(cts)
                .Build(buildCts.Token);

            Assert.That(container.CancellationToken.IsCancellationRequested, Is.False);
            Assert.That(cts.IsCancellationRequested, Is.False);

            buildCts.Cancel();

            Assert.That(container.CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(cts.IsCancellationRequested, Is.True);
        }

        [Test]
        public async Task TestDefault_BuildCancellationTokenCancelsContainer()
        {
            using var buildCts = new CancellationTokenSource();
            
            var container = await new DiContainerBindings()
                .Build(buildCts.Token);

            Assert.That(container.CancellationToken.IsCancellationRequested, Is.False);

            buildCts.Cancel();

            Assert.That(container.CancellationToken.IsCancellationRequested, Is.True);
        }

        [Test]
        public async Task TestCancelBuildTokenDuringAsyncDispose_DoesNotThrowObjectDisposedException()
        {
            using var buildCts = new CancellationTokenSource();

            var container = await new DiContainerBindings()
                .Install(b =>
                {
                    b.QueueAsyncDispose(async () =>
                    {
                        await Task.Yield();
                        buildCts.Cancel();
                    });
                })
                .Build(buildCts.Token);

            Assert.DoesNotThrowAsync(async () => await container.DisposeAsync());
        }

        [Test]
        public async Task TestCancelParentContainerDuringSubContainerDispose_DoesNotThrowObjectDisposedException()
        {
            var subDisposed = false;
            using var outerCts = new CancellationTokenSource();

            var container = await new DiContainerBindings()
                .Install(b =>
                {
                    b.BindSubContainer<object>(sub =>
                    {
                        sub.QueueAsyncDispose(async () =>
                        {
                            await Task.Yield();
                            outerCts.Cancel();
                            subDisposed = true;
                        });
                        sub.Bind<object>().FromInstance(new object());
                    });
                })
                .Build(outerCts.Token);

            Assert.DoesNotThrowAsync(async () => await container.DisposeAsync());
            Assert.That(subDisposed, Is.True);
        }

        [Test]
        public async Task TestConcurrentCancelAndDisposeAsync_DoesNotThrowObjectDisposedException()
        {
            for (int i = 0; i < 200; i++)
            {
                using var buildCts = new CancellationTokenSource();
                var container = await new DiContainerBindings().Build(buildCts.Token);

                using var startGate = new ManualResetEventSlim(false);
                var cancelTask = Task.Run(() =>
                {
                    startGate.Wait();
                    buildCts.Cancel();
                });
                var disposeTask = Task.Run(async () =>
                {
                    startGate.Wait();
                    await container.DisposeAsync();
                });

                startGate.Set();
                await Task.WhenAll(cancelTask, disposeTask);
            }
        }

        [Test]
        public async Task TestCancelBuildTokenFromCallbackCallingDisposeAsync_DoesNotDeadlock()
        {
            using var buildCts = new CancellationTokenSource();
            var container = await new DiContainerBindings().Build(buildCts.Token);

            container.CancellationToken.Register(() =>
            {
                container.DisposeAsync().AsTask().GetAwaiter().GetResult();
            });

            var cancelTask = Task.Run(() => buildCts.Cancel());
            var completed = await Task.WhenAny(cancelTask, Task.Delay(TimeSpan.FromSeconds(5)));
            Assert.That(completed, Is.SameAs(cancelTask));
            await cancelTask;
        }

        [Test]
        public async Task TestDisposedBuildTokenBeforeContainerDisposeAsync_DoesNotThrow()
        {
            var buildCts = new CancellationTokenSource();
            var container = await new DiContainerBindings().Build(buildCts.Token);

            buildCts.Dispose();

            Assert.DoesNotThrowAsync(async () => await container.DisposeAsync());
        }
    }
}
