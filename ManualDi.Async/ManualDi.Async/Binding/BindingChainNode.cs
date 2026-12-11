namespace ManualDi.Async
{
    internal class BindingChainNode
    {
        public readonly Binding Binding;
        public BindingChainNode? Next;

        public BindingChainNode(Binding binding)
        {
            Binding = binding;
        }
    }

    /// <summary>
    /// Head node of a multi-binding chain that caches the tail to support O(1) append
    /// without widening <see cref="BindingNode"/> or subsequent <see cref="BindingChainNode"/> instances.
    /// </summary>
    internal sealed class BindingChainHead : BindingChainNode
    {
        public BindingChainNode Tail;

        public BindingChainHead(Binding binding) : base(binding)
        {
            Tail = this;
        }

        public void Append(Binding binding)
        {
            var next = new BindingChainNode(binding);
            Tail.Next = next;
            Tail = next;
        }
    }
}
