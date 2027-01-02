using System.Collections.Generic;

namespace ManualDi.Async.Unity3d.Samples.Ticking
{
    public sealed class TickableContainerTickable : ITickable
    {
        readonly List<ITickable> _tickablesToAdd = new();
        readonly List<ITickable> _tickablesToRemove = new();
        readonly List<ITickable> _tickables = new();
        bool _isTicking;
        bool _clearRequested;

        public void Tick()
        {
            _isTicking = true;
            try
            {
                foreach (ITickable tickable in _tickables)
                {
                    if (_clearRequested)
                    {
                        break;
                    }

                    if (_tickablesToRemove.Count > 0 && _tickablesToRemove.Contains(tickable))
                    {
                        continue;
                    }

                    tickable.Tick();
                }
            }
            finally
            {
                _isTicking = false;

                if (_clearRequested)
                {
                    _clearRequested = false;
                    _tickables.Clear();
                    _tickablesToRemove.Clear();
                }
                else if (_tickablesToRemove.Count > 0)
                {
                    ActuallyRemoveTickables();
                }

                if (_tickablesToAdd.Count > 0)
                {
                    ActuallyAddTickables();
                }
            }
        }

        /// <summary>
        /// Adds a tickable object to the container.
        /// </summary>
        /// <param name="tickable">The tickable object to add.</param>
        public void Add(ITickable tickable)
        {
            if (!_isTicking)
            {
                _tickables.Add(tickable);
                return;
            }

            if (_tickablesToRemove.Remove(tickable))
            {
                return;
            }

            _tickablesToAdd.Add(tickable);
        }

        /// <summary>
        /// Removes a tickable object from the container.
        /// </summary>
        /// <param name="tickable">The tickable object to remove.</param>
        public void Remove(ITickable tickable)
        {
            if (!_isTicking)
            {
                _tickables.Remove(tickable);
                return;
            }

            if (_tickablesToAdd.Remove(tickable))
            {
                return;
            }

            if (!_clearRequested && _tickables.Contains(tickable) && !_tickablesToRemove.Contains(tickable))
            {
                _tickablesToRemove.Add(tickable);
            }
        }

        /// <summary>
        /// Clears the container by removing all tickable objects.
        /// </summary>
        public void Clear()
        {
            if (!_isTicking)
            {
                _tickables.Clear();
                return;
            }

            _clearRequested = true;
            _tickablesToAdd.Clear();
            _tickablesToRemove.Clear();
        }

        void ActuallyAddTickables()
        {
            foreach(ITickable tickable in _tickablesToAdd)
            {
                _tickables.Add(tickable);
            }

            _tickablesToAdd.Clear();
        }

        void ActuallyRemoveTickables()
        {
            foreach (ITickable tickable in _tickablesToRemove)
            {
                _tickables.Remove(tickable);
            }

            _tickablesToRemove.Clear();
        }
    }
}