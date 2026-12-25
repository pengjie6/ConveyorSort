// Stores configuration values used by pickup machines.

using UnityEngine;

namespace ConveyorSort
{
    [CreateAssetMenu(fileName = "PickUperConfig", menuName = "Scriptable Objects/PickUperConfig")]
    public class PickUperConfig : ScriptableObject
    {
        [SerializeField] private ItemType _itemType;
        [SerializeField] private GameObject _holderPrefab;
        
        public ItemType ItemType => _itemType;
        public GameObject HolderPrefab => _holderPrefab;
    }
}
