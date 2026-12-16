using System;

namespace ManualDi.Sync
{
    internal sealed class ActionDisposableWrapper : IDisposable
    {
        private Action? action;

        public ActionDisposableWrapper(Action action)
        {
            this.action = action;
        }

        public void Dispose()
        {
            // Clear the delegate before invoking so a throwing callback cannot run twice.
            var action = this.action;
            if (action is null)
            {
                return;
            }

            this.action = null;
            action.Invoke();
        }
    }
}