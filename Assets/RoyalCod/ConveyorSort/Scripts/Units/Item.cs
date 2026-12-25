// Represents a movable gameplay item and tracks its type and conveyor state.

using UnityEngine;

namespace ConveyorSort
{
    public class Item : MonoBehaviour
    {
        public ItemType Type { get; private set; }
        public Transform ChildTr { get; private set; }
        public bool IsOnConveyor { get; private set; }

        public void Initialize(ItemType type)
        {
            Type = type;
            ChildTr = transform.childCount > 0 ? transform.GetChild(0) : transform;
        }
        
        public void SetConveyorMark()
        {
            IsOnConveyor = true;
        }

        public void ResetState()
        {
            IsOnConveyor = false;
        }
    }
}
