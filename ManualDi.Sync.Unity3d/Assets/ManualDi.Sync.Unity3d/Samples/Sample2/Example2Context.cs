using UnityEngine;

namespace ManualDi.Sync.Unity3d.Examples.Example2
{
    [ManualDi]
    internal class Example2Context : MonoBehaviour
    {
        private Example2Data _data;

        public void Inject(Example2Data data)
        {
            _data = data;
        }

        public void Run()
        {
            GameObject.CreatePrimitive(_data.PrimitiveType);
        }
    }
}
