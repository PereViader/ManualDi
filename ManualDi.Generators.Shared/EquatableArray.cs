using System;
using System.Collections;
using System.Collections.Generic;

namespace ManualDi.Generators
{
    internal readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IEnumerable<T>
        where T : IEquatable<T>
    {
        private readonly T[]? _array;

        public EquatableArray(T[] array)
        {
            _array = array;
        }

        public T this[int index] => (_array ?? Array.Empty<T>())[index];
        public int Count => _array?.Length ?? 0;
        public bool HasValue => _array is not null;

        public bool Equals(EquatableArray<T> other)
        {
            if (HasValue != other.HasValue)
            {
                return false;
            }

            if (Count != other.Count)
            {
                return false;
            }

            if (Count == 0)
            {
                return true;
            }

            if (ReferenceEquals(_array, other._array))
            {
                return true;
            }

            if (_array is null || other._array is null)
            {
                return false;
            }

            for (int i = 0; i < _array.Length; i++)
            {
                var left = _array[i];
                var right = other._array[i];
                if (left is null)
                {
                    if (right is not null)
                    {
                        return false;
                    }
                }
                else if (!left.Equals(right))
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object? obj)
        {
            return obj is EquatableArray<T> other && Equals(other);
        }

        public override int GetHashCode()
        {
            if (_array is null)
            {
                return 0;
            }

            int hash = 17;
            foreach (var item in _array)
            {
                hash = hash * 23 + (item?.GetHashCode() ?? 0);
            }
            return hash;
        }

        public Enumerator GetEnumerator() => new(_array);
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => ((IEnumerable<T>)(_array ?? Array.Empty<T>())).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)(_array ?? Array.Empty<T>())).GetEnumerator();

        public struct Enumerator
        {
            private readonly T[]? _array;
            private int _index;

            internal Enumerator(T[]? array)
            {
                _array = array;
                _index = -1;
            }

            public T Current => _array![_index];

            public bool MoveNext()
            {
                if (_array is null)
                {
                    return false;
                }

                int next = _index + 1;
                if (next < _array.Length)
                {
                    _index = next;
                    return true;
                }

                return false;
            }
        }

        public static bool operator ==(EquatableArray<T> left, EquatableArray<T> right) => left.Equals(right);
        public static bool operator !=(EquatableArray<T> left, EquatableArray<T> right) => !left.Equals(right);

        public static implicit operator EquatableArray<T>(T[] array) => new EquatableArray<T>(array);
        public static implicit operator EquatableArray<T>(List<T> list) => new EquatableArray<T>(list.ToArray());
    }
}
