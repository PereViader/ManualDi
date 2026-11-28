using System;

namespace ManualDi.Async
{
    [AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.Field)]
    public sealed class KeyedAttribute : Attribute
    {
        public Type KeyType { get; }

        public KeyedAttribute(Type keyType)
        {
            KeyType = keyType;
        }
    }
}
