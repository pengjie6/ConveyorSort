// Provides type-aware pooling and reset behavior for gameplay items.

using UnityEngine;

namespace ConveyorSort
{
    public class PoolOfItems : Pool<Item>
    {
        private ItemType _itemType;
        
        public void Initialize(ItemConfig config)
        {
            _itemType = config.Type;
            prefab = config.ItemPrefab;
        }

        public override void Put(Item item)
        {
            item.ResetState();
            base.Put(item);
        }

        public Item Get(Vector3 spawnPos)
        {
            var item = base.Get();

            item.Initialize(_itemType);
            
            item.transform.position = spawnPos;
            item.transform.rotation = Quaternion.identity;
            item.transform.localScale = Vector3.one;

            return item;
        }
    }
}
