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
    }
}
