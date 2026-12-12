using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class DiContainerResolveKeyedExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TApparent ResolveKeyed<TApparent, TKey>(this IDiContainer diContainer)
            where TKey : struct
        {
            return (TApparent)diContainer.ResolveContainer(typeof(Keyed<TApparent, TKey>))!;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TApparent? ResolveKeyedNullable<TApparent, TKey>(this IDiContainer diContainer)
            where TApparent : class
            where TKey : struct
        {
            return (TApparent?)diContainer.ResolveContainer(typeof(Keyed<TApparent, TKey>));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TApparent? ResolveKeyedNullableValue<TApparent, TKey>(this IDiContainer diContainer)
            where TApparent : struct
            where TKey : struct
        {
            var result = diContainer.ResolveContainer(typeof(Keyed<TApparent, TKey>));
            if (result is null)
            {
                return null;
            }

            return (TApparent)result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TApparent? ResolveKeyedNullableUnconstrained<TApparent, TKey>(this IDiContainer diContainer)
            where TKey : struct
        {
            var result = diContainer.ResolveContainer(typeof(Keyed<TApparent, TKey>));
            if (result is null)
            {
                return default;
            }

            return (TApparent)result;
        }
    }
}
