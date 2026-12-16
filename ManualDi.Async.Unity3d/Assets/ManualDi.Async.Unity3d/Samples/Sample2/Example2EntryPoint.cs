using UnityEngine;

namespace ManualDi.Async.Unity3d.Examples.Example2
{
    internal class Example2Data
    {
        public PrimitiveType PrimitiveType { get; }

        public Example2Data(PrimitiveType primitiveType)
        {
            PrimitiveType = primitiveType;
        }
    }

    internal class Example2EntryPoint : MonoBehaviourSubordinateEntryPoint<Example2Data, Example2Context>
    {
        public Example2Context context;

        public override void Install(DiContainerBindings b)
        {
            b.Bind<Example2Context>().Default().FromInstance(context);
            b.Bind<Example2Data>().FromInstance(Data);
        }
    }
}
