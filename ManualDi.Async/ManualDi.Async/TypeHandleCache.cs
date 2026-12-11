using System;

namespace ManualDi.Async
{
    internal static class TypeHandleCache<T>
    {
        public static readonly IntPtr Value = typeof(T).TypeHandle.Value;
    }
}
