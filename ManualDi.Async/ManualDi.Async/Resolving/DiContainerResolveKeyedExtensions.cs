using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace ManualDi.Async
{
    public static class DiContainerResolveKeyedExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TApparent ResolveKeyed<TApparent, TKey>(this IDiContainer diContainer)
            where TApparent : class
            where TKey : struct
        {
            var resolution = diContainer.ResolveContainer(typeof(Keyed<TApparent, TKey>));
            if (resolution is null)
            {
                ThrowHelper.ThrowCouldNotResolveElement(typeof(Keyed<TApparent, TKey>), diContainer);
            }
            return (TApparent)resolution;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static TApparent? ResolveKeyedNullable<TApparent, TKey>(this IDiContainer diContainer)
            where TApparent : class
            where TKey : struct
        {
            return (TApparent?)diContainer.ResolveContainer(typeof(Keyed<TApparent, TKey>));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryResolveKeyed<TApparent, TKey>(this IDiContainer diContainer, [NotNullWhen(true)] out TApparent? resolution)
            where TApparent : class
            where TKey : struct
        {
            var result = diContainer.ResolveContainer(typeof(Keyed<TApparent, TKey>));
            if (result is null)
            {
                resolution = default;
                return false;
            }

            resolution = (TApparent)result;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool WouldResolveKeyed<TApparent, TKey>(this IDiContainer diContainer)
            where TApparent : class
            where TKey : struct
        {
            return diContainer.WouldResolveContainer(typeof(Keyed<TApparent, TKey>));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static List<TApparent> ResolveAllKeyed<TApparent, TKey>(this IDiContainer diContainer)
            where TApparent : class
            where TKey : struct
        {
            var resolutions = new List<TApparent>();
            diContainer.ResolveAllContainer(typeof(Keyed<TApparent, TKey>), resolutions);
            return resolutions;
        }
    }
}
