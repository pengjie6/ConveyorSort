// Marks the visual body transform of a pickup holder.

using UnityEngine;

namespace ConveyorSort
{
    public class HolderBody : MonoBehaviour
    {
        public Transform Tr { get; private set; }
        public ItemPoint[] ItemPoints => _itemPoints;
        
        private ItemPoint[] _itemPoints;
        
        private void Awake()
        {
            Tr = transform;
            _itemPoints = GetComponentsInChildren<ItemPoint>();
        }
    }
}
