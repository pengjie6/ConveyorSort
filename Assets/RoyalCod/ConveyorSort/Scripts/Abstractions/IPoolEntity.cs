// Defines lifecycle callbacks for objects managed by runtime pools.

using UnityEngine;

namespace ConveyorSort
{
    public interface IPoolEntity
    {
        public GameObject Obj { get; }
        public Transform Tr { get; }
        public string Id { get; }
        public void Activate();

        public void Deactivate();
        public void SetId(string id);
    }
}
