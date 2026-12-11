using System;
using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    /// <summary>
    /// Specialized <see cref="IntPtr"/>-to-<see cref="BindingNode"/> map exposing by-ref lookup/insert
    /// (<see cref="GetOrAddValueRef"/>) so netstandard2.1 callers avoid multi-probe dictionary updates.
    /// </summary>
    internal sealed class BindingDictionary
    {
        private const int StartOfFreeList = -3;

        private struct Entry
        {
            public IntPtr Key;
            public BindingNode Value;
            public int Next;
        }

        private int[]? buckets;
        private Entry[]? entries;
        private int count;
        private int freeList;
        private int freeCount;

        public int Count => count - freeCount;

        public BindingDictionary(int capacity = 0)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            freeList = -1;
            if (capacity > 0)
            {
                Initialize(capacity);
            }
        }

        public ValueEnumerator Values => new(this);

        /// <summary>
        /// Looks up <paramref name="key"/> or inserts an empty slot in a single probe, returning a by-ref
        /// reference to the stored <see cref="BindingNode"/> so callers can initialize or update it in place.
        /// </summary>
        public ref BindingNode GetOrAddValueRef(IntPtr key, out bool exists)
        {
            if (buckets is null)
            {
                Initialize(4);
            }

            var bucketMask = buckets!.Length - 1;
            var bucketIndex = GetBucketIndex(key, bucketMask);
            var entries = this.entries!;
            var i = buckets[bucketIndex] - 1;
            while (i >= 0)
            {
                ref var entry = ref entries[i];
                if (entry.Key == key)
                {
                    exists = true;
                    return ref entry.Value;
                }
                i = entry.Next;
            }

            int index;
            if (freeCount > 0)
            {
                index = freeList;
                freeList = StartOfFreeList - entries[index].Next;
                freeCount--;
            }
            else
            {
                if (count == entries.Length)
                {
                    Resize();
                    entries = this.entries!;
                    bucketMask = buckets!.Length - 1;
                    bucketIndex = GetBucketIndex(key, bucketMask);
                }
                index = count++;
            }

            ref var newEntry = ref entries[index];
            newEntry.Key = key;
            newEntry.Next = buckets[bucketIndex] - 1;
            buckets[bucketIndex] = index + 1;
            exists = false;
            return ref newEntry.Value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetValue(IntPtr key, out BindingNode value)
        {
            if (buckets is not null)
            {
                var bucketIndex = GetBucketIndex(key, buckets.Length - 1);
                var entries = this.entries!;
                var i = buckets[bucketIndex] - 1;
                while (i >= 0)
                {
                    ref var entry = ref entries[i];
                    if (entry.Key == key)
                    {
                        value = entry.Value;
                        return true;
                    }
                    i = entry.Next;
                }
            }

            value = default;
            return false;
        }

        public bool Remove(IntPtr key)
        {
            if (buckets is not null)
            {
                var bucketIndex = GetBucketIndex(key, buckets.Length - 1);
                var entries = this.entries!;
                var last = -1;
                var i = buckets[bucketIndex] - 1;
                while (i >= 0)
                {
                    ref var entry = ref entries[i];
                    if (entry.Key == key)
                    {
                        if (last < 0)
                        {
                            buckets[bucketIndex] = entry.Next + 1;
                        }
                        else
                        {
                            entries[last].Next = entry.Next;
                        }

                        entry.Key = IntPtr.Zero;
                        entry.Value = default;
                        entry.Next = StartOfFreeList - freeList;
                        freeList = i;
                        freeCount++;
                        return true;
                    }

                    last = i;
                    i = entry.Next;
                }
            }

            return false;
        }

        private void Initialize(int capacity)
        {
            var bucketCount = NextPowerOfTwo(capacity);
            buckets = new int[bucketCount];
            entries = new Entry[capacity];
        }

        private void Resize()
        {
            var oldEntries = entries!;
            var newSize = oldEntries.Length < 4 ? 4 : oldEntries.Length * 2;
            var newEntries = new Entry[newSize];
            Array.Copy(oldEntries, newEntries, count);

            var newBucketCount = NextPowerOfTwo(newSize);
            var newBuckets = new int[newBucketCount];
            var bucketMask = newBucketCount - 1;

            for (int i = 0; i < count; i++)
            {
                if (newEntries[i].Next >= -1)
                {
                    var bucket = GetBucketIndex(newEntries[i].Key, bucketMask);
                    newEntries[i].Next = newBuckets[bucket] - 1;
                    newBuckets[bucket] = i + 1;
                }
            }

            entries = newEntries;
            buckets = newBuckets;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetBucketIndex(IntPtr key, int bucketMask)
        {
            // Fold upper bits and multiply by the 64-bit golden ratio constant so aligned TypeHandle pointers distribute across power-of-2 buckets.
            ulong x = unchecked((ulong)(long)key);
            x = (x ^ (x >> 32)) * 11400714819323198485UL;
            return (int)(x >> 32) & bucketMask;
        }

        private static int NextPowerOfTwo(int value)
        {
            if (value <= 4)
            {
                return 4;
            }
            if (value >= 0x4000_0000)
            {
                return 0x4000_0000;
            }

            uint v = (uint)(value - 1);
            v |= v >> 1;
            v |= v >> 2;
            v |= v >> 4;
            v |= v >> 8;
            v |= v >> 16;
            return (int)(v + 1);
        }

        public struct ValueEnumerator
        {
            private readonly Entry[]? entries;
            private readonly int count;
            private int index;
            private BindingNode current;

            internal ValueEnumerator(BindingDictionary dictionary)
            {
                entries = dictionary.entries;
                count = dictionary.count;
                index = 0;
                current = default;
            }

            public ValueEnumerator GetEnumerator() => this;

            public BindingNode Current => current;

            public bool MoveNext()
            {
                var entries = this.entries;
                if (entries is null)
                {
                    return false;
                }

                while ((uint)index < (uint)count)
                {
                    ref var entry = ref entries[index++];
                    if (entry.Next >= -1)
                    {
                        current = entry.Value;
                        return true;
                    }
                }

                current = default;
                return false;
            }
        }
    }
}
