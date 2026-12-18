using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace ManualDi.Sync
{
    //In order to optimize the container, this is a struct that is modified by static ref extensions
    internal struct DiContainerDisposer
    {
        public readonly List<object> Disposables;
        public bool DisposedValue;

        public DiContainerDisposer(int? disposablesCount = null)
        {
            Disposables = disposablesCount.HasValue ? new(disposablesCount.Value) : new();
            DisposedValue = false;
        }
    }

    internal static class DiContainerDisposerExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void QueueDispose(ref this DiContainerDisposer o, IDisposable disposable)
        {
            o.Disposables.Add(disposable);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void QueueDispose(ref this DiContainerDisposer o, Action disposableAction)
        {
            o.Disposables.Add(disposableAction);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void QueueDisposeObject(ref this DiContainerDisposer o, object disposable)
        {
            o.Disposables.Add(disposable);
        }

        public static void Dispose(ref this DiContainerDisposer o, CancellationTokenSource cancellationTokenSource)
        {
            // Mark disposed before cancelling so re-entrant Dispose() calls from callbacks return immediately.
            if (o.DisposedValue)
            {
                return;
            }

            o.DisposedValue = true;

            Exception? firstException = null;
            List<Exception>? exceptions = null;

            try
            {
                cancellationTokenSource.Cancel();
            }
            catch (Exception ex)
            {
                RecordException(ex, ref firstException, ref exceptions);
            }

            try
            {
                cancellationTokenSource.Dispose();
            }
            catch (Exception ex)
            {
                RecordException(ex, ref firstException, ref exceptions);
            }

            try
            {
                for (int i = o.Disposables.Count - 1; i >= 0; i--)
                {
                    var disposable = o.Disposables[i];
                    try
                    {
                        switch (disposable)
                        {
                            case IDisposable disposableDisposable:
                                disposableDisposable.Dispose();
                                break;
                            case Action disposableAction:
                                disposableAction.Invoke();
                                break;
                            default:
                                throw new SwitchExpressionException(disposable);
                        }
                    }
                    catch (Exception ex)
                    {
                        RecordException(ex, ref firstException, ref exceptions);
                    }
                }
            }
            finally
            {
                o.Disposables.Clear();
            }

            ThrowIfExceptions(firstException, exceptions);
        }

        private static void RecordException(Exception ex, ref Exception? firstException, ref List<Exception>? exceptions)
        {
            if (firstException is null)
            {
                firstException = ex;
            }
            else
            {
                exceptions ??= new List<Exception>(2) { firstException };
                exceptions.Add(ex);
            }
        }

        private static void ThrowIfExceptions(Exception? firstException, List<Exception>? exceptions)
        {
            if (exceptions is not null)
            {
                throw new AggregateException(exceptions);
            }

            if (firstException is not null)
            {
                ExceptionDispatchInfo.Capture(firstException).Throw();
            }
        }
    }
}
