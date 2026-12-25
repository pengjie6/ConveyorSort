// Stores the prefab, holder, and presentation data for an item type.

using UnityEngine;

namespace ConveyorSort
{
    [CreateAssetMenu(fileName = "ItemConfig", menuName = "Scriptable Objects/ItemConfig")]
    public class ItemConfig : ScriptableObject
    {
        [SerializeField] private ItemType _type;
        [SerializeField] private Item _itemPrefab;
        [SerializeField] private Holder _holderPrefab;
        [SerializeField] private Vector3 _itemSize;
        
        public ItemType Type => _type;
        public Item ItemPrefab => _itemPrefab;
        public Holder HolderPrefab => _holderPrefab;
        public Vector3 ItemSize => _itemSize;
    }
}
