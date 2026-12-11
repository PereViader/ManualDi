using System;

namespace ManualDi.Sync
{
    internal static class TypeHandleCache<T>
    {
        public static readonly IntPtr Value = typeof(T).TypeHandle.Value;
    }
}
