// Stores overflow items, groups their visible items for touch input, and reports overflow.

using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public class SumpItemGroup
    {
        public ItemType Type { get; }
        public List<Item> Items { get; }

        public SumpItemGroup(ItemType type)
        {
            Type = type;
            Items = new List<Item>();
        }
    }

    public class ItemSump : Holder
    {
        private void OnEnable()
        {
            GameEvents.TapSumpItem += OnTapSumpItem;
        }

        private void OnDisable()
        {
            GameEvents.TapSumpItem -= OnTapSumpItem;
        }

        private void OnTapSumpItem(ItemType tappedItemType)
        {
            var sameTypeItems = new List<Item>();
            for (var i = 0; i < _items.Count; i++)
            {
                if (_items[i].Type == tappedItemType)
                    sameTypeItems.Add(_items[i]);
            }

            if (sameTypeItems.Count == 0)
                return;

            foreach (var item in sameTypeItems)
                _items.Remove(item);

            SendItemsBackToConveyor(sameTypeItems);
            RebuildItems();
        }

        private void RebuildItems()
        {
            const float flyDuration = 0.18f;
            const float flyDelay = 0.02f;

            TweenRunner.DoAfterDelay(
                this,
                _items.Count * flyDelay + flyDuration,
                GameEvents.RaiseSumpItemAction);

            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];

                TweenRunner.DoJump(new DoJumpRequest
                {
                    Runner = this,
                    Target = item.transform,
                    EndPosition = ItemPoints[i].WorldPos,
                    JumpPower = 1f,
                    Duration = flyDuration,
                    Delay = i * flyDelay,
                    EndEulerAngles = ItemPoints[i].WorldRot.eulerAngles
                });
            }
        }

        private void SendItemsBackToConveyor(List<Item> items)
        {
            foreach (var item in items)
            {
                item.transform.Translate(0f, 1f, 0f);
                if (Camera.main)
                    item.transform.LookAt(Camera.main.transform);
            }

            GameEvents.RaiseSendItemsBack(items);
        }

        public void AddItemInSameType(Item newItem)
        {
            AddItemSetToSameType(new List<Item> { newItem });
        }

        private void AddItemSetToSameType(List<Item> newItems)
        {
            if (newItems == null || newItems.Count == 0)
                return;

            var newItemsType = newItems[0].Type;
            var insertIndex = GetInsertIndex(newItemsType);
            _items.InsertRange(insertIndex, newItems);

            var isOverflow = _items.Count > _capacity;
            if (isOverflow)
            {
                GameEvents.RaiseSumpOverflow();
                _items.RemoveRange(_capacity, _items.Count - _capacity);
            }

            for (var i = 0; i < _items.Count && i < _capacity; i++)
            {
                var item = _items[i];

                TweenRunner.DoJump(new DoJumpRequest
                {
                    Runner = this,
                    Target = item.transform,
                    EndPosition = ItemPoints[i].WorldPos,
                    JumpPower = 1f,
                    Duration = 0.15f,
                    EndEulerAngles = ItemPoints[i].WorldRotEuler,
                    PostAction = GameEvents.RaiseSumpItemAction
                });
            }
        }

        private int GetInsertIndex(ItemType itemType)
        {
            if (_items.Count == 0)
                return 0;

            var lastSameTypeIndex = _items.FindLastIndex(item => item.Type == itemType);
            return lastSameTypeIndex >= 0 ? lastSameTypeIndex + 1 : _items.Count;
        }

        public List<SumpItemGroup> GetItemTypeGroups()
        {
            var result = new List<SumpItemGroup>();
            if (_items == null || _items.Count == 0)
                return result;

            var groupsByType = new Dictionary<ItemType, SumpItemGroup>();

            foreach (var item in _items)
            {
                if (!item)
                    continue;

                if (!groupsByType.TryGetValue(item.Type, out var group))
                {
                    group = new SumpItemGroup(item.Type);
                    groupsByType.Add(item.Type, group);
                    result.Add(group);
                }

                group.Items.Add(item);
            }

            return result;
        }
    }
}
