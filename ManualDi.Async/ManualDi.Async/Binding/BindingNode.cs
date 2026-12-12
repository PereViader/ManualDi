namespace ManualDi.Async
{
    internal readonly struct BindingNode
    {
        public readonly Binding Binding;
        public readonly BindingChainHead? Next;

        public BindingNode(Binding binding, BindingChainHead? next = null)
        {
            Binding = binding;
            Next = next;
        }
    }
}
