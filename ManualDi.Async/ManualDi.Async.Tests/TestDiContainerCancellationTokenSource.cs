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

        [Test]
        public async Task TestWithCancellationToken_CancelDuringBuild_CancelsBuildAndSkipsSubsequentBindings()
        {
            using var buildCts = new CancellationTokenSource();
            using var extraCts = new CancellationTokenSource();
            var buildStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var subsequentBindingRan = false;
            var disposed = false;

            var buildTask = new DiContainerBindings()
                .WithCancellationToken(extraCts.Token)
                .Install(b =>
                {
                    b.QueueDispose(() => disposed = true);
                    b.Bind<object>().FromMethodAsync(async (_, token) =>
                    {
                        buildStarted.TrySetResult(true);
                        await Task.Delay(Timeout.Infinite, token);
                        return new object();
                    });
                    b.Bind<string>().FromMethodAsync(async (_, _) =>
                    {
                        subsequentBindingRan = true;
                        await Task.Yield();
                        return "should_not_run";
                    });
                })
                .Build(buildCts.Token)
                .AsTask();

            await buildStarted.Task;
            extraCts.Cancel();

            Assert.ThrowsAsync<TaskCanceledException>(async () => await buildTask);
            Assert.That(subsequentBindingRan, Is.False);
            Assert.That(disposed, Is.True);
            Assert.That(buildCts.IsCancellationRequested, Is.False);
        }

        [Test]
        public async Task TestWithCancellationToken_CancelAfterBuild_CancelsContainerToken()
        {
            using var buildCts = new CancellationTokenSource();
            using var extraCts = new CancellationTokenSource();

            await using var container = await new DiContainerBindings()
                .WithCancellationToken(extraCts.Token)
                .Build(buildCts.Token);

            Assert.That(container.CancellationToken.IsCancellationRequested, Is.False);

            extraCts.Cancel();

            Assert.That(container.CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(buildCts.IsCancellationRequested, Is.False);
        }

        [Test]
        public async Task TestWithCancellationToken_BuildTokenCancelAfterBuild_CancelsContainerToken()
        {
            using var buildCts = new CancellationTokenSource();
            using var extraCts = new CancellationTokenSource();

            await using var container = await new DiContainerBindings()
                .WithCancellationToken(extraCts.Token)
                .Build(buildCts.Token);

            Assert.That(container.CancellationToken.IsCancellationRequested, Is.False);

            buildCts.Cancel();

            Assert.That(container.CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(extraCts.IsCancellationRequested, Is.False);
        }

        [Test]
        public void TestWithCancellationToken_CalledTwiceWithDifferentCancelableTokens_Throws()
        {
            using var cts1 = new CancellationTokenSource();
            using var cts2 = new CancellationTokenSource();

            var bindings = new DiContainerBindings()
                .WithCancellationToken(CancellationToken.None)
                .WithCancellationToken(cts1.Token)
                .WithCancellationToken(cts1.Token);

            Assert.Throws<InvalidOperationException>(() => bindings.WithCancellationToken(cts2.Token));
        }

        [Test]
        public async Task TestWithCancellationToken_ConcurrentCancelAndDisposeAsync_DoesNotThrowObjectDisposedException()
        {
            for (int i = 0; i < 200; i++)
            {
                using var buildCts = new CancellationTokenSource();
                using var extraCts = new CancellationTokenSource();
                var container = await new DiContainerBindings()
                    .WithCancellationToken(extraCts.Token)
                    .Build(buildCts.Token);

                using var startGate = new ManualResetEventSlim(false);
                var cancelTask = Task.Run(() =>
                {
                    startGate.Wait();
                    extraCts.Cancel();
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
        public async Task TestWithCancellationToken_SubContainer_CancelsSubContainer()
        {
            using var extraCts = new CancellationTokenSource();
            CancellationToken subToken = default;

            await using var container = await new DiContainerBindings()
                .Install(b =>
                {
                    b.BindSubContainer<object>(sub =>
                    {
                        sub.WithCancellationToken(extraCts.Token);
                        sub.Bind<object>().FromMethod(c =>
                        {
                            subToken = c.CancellationToken;
                            return new object();
                        });
                    });
                })
                .Build(CancellationToken.None);

            Assert.That(subToken.IsCancellationRequested, Is.False);
            extraCts.Cancel();
            Assert.That(subToken.IsCancellationRequested, Is.True);
        }
    }
}
