namespace ManualDi.Async.Unity3d
{
    public static class BindingLinkExtensions
    {
        public static Binding<TConcrete> LinkDontDestroyOnLoad<TConcrete>(
            this Binding<TConcrete> binding,
            bool setAsRootTransform = true,
            bool keepPreviousParent = true,
            bool destroyIfPreviousParentDestroyed = true
        )
            where TConcrete : UnityEngine.Component
        {
            binding.Inject((o, c) =>
            {
                var transform = o.transform;
                var previousParent = transform.parent;
                if (setAsRootTransform)
                {
                    transform.parent = null;
                }
                UnityEngine.Object.DontDestroyOnLoad(o);

                if (keepPreviousParent && previousParent != null)
                {
                    c.QueueDispose(() =>
                    {
                        if (o == null)
                        {
                            return;
                        }

                        if (previousParent == null)
                        {
                            if (destroyIfPreviousParentDestroyed)
                            {
                                UnityEngine.Object.Destroy(o.gameObject);
                            }

                            return;
                        }

                        o.transform.parent = previousParent;
                    });
                }
            });
            return binding;
        }
    }
}