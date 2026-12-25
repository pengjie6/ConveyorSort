// Builds and manages a selectable stack of item sets for a level.

using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public struct DeckItemData
    {
        public ItemType Type;
        public Item ItemComponent;
        public GameObject Obj;
        public Transform Tr;
    }

    public class Deck : MonoBehaviour
    {
        private readonly Queue<DeckItemData> _items = new Queue<DeckItemData>();

        private Transform _itemsRoot;
        private float _itemOffsetY;
        private int _removedItemsCount;
        private bool _isBlocked;
        private Vector3 _itemStartJumpOffset;

        public Vector3 _itemRotInDeck;
        public ItemType TopItemType { get; private set; }
        public bool IsEmpty => _items.Count == 0;
        public Vector3 ClickAnchorWorldPosition
        {
            get
            {
                if (_items.Count <= 0)
                    return transform.position + _itemStartJumpOffset;

                var topItemPos = _items.Peek().Tr.position;
                return topItemPos + _itemStartJumpOffset;
            }
        }

        public bool TryGetVisualScreenRect(Camera camera, out Rect screenRect)
        {
            return ScreenBoundsUtility.TryGetScreenRect(camera, this, out screenRect);
        }

        public void Initialize(float itemOffsetY, int itemsCount, Vector3 itemRotInDeck, Vector3 itemStartJumpOffset)
        {
            _itemRotInDeck = itemRotInDeck;
            _itemOffsetY = itemOffsetY;
            _itemStartJumpOffset = itemStartJumpOffset;

            _itemsRoot = new GameObject("ItemsRoot").transform;
            _itemsRoot.SetParent(transform, false);
            _itemsRoot.localPosition = -Vector3.up * (_itemOffsetY * itemsCount);
            _itemsRoot.localRotation = Quaternion.identity;
            _itemsRoot.localScale = Vector3.one;
        }

        public void AddItemsToDeck(int count, ItemConfig itemConfig)
        {
            if (!itemConfig || count <= 0)
                return;

            for (var i = 0; i < count; i++)
                AddItem(itemConfig);

            Refresh();
        }

        private void AddItem(ItemConfig itemConfig)
        {
            var item = Instantiate(itemConfig.ItemPrefab, _itemsRoot);
            item.name = $"DeckItem3D_{itemConfig.Type}";
            item.Initialize(itemConfig.Type);

            _items.Enqueue(new DeckItemData
            {
                Type = itemConfig.Type,
                ItemComponent = item,
                Obj = item.gameObject,
                Tr = item.transform
            });

            item.transform.localPosition = new Vector3(
                0f,
                Mathf.Abs(_itemsRoot.localPosition.y) - _items.Count * _itemOffsetY + 2.5f,
                0f);
            item.transform.localRotation = Quaternion.Euler(_itemRotInDeck);
        }

        public void Refresh()
        {
            if (_items.Count == 0)
            {
                TopItemType = ItemType.None;
                return;
            }

            TopItemType = _items.Peek().Type;
            var targetLocalY = -Mathf.Max(2.5f, _itemOffsetY * _items.Count);

            TweenRunner.MoveToLocalPos(new MoveToPosRequest
            {
                Runner = this,
                Target = _itemsRoot,
                TargetPos = new Vector3(0f, targetLocalY, 0f),
                Duration = 0.5f
            });
        }

        private void RemoveTopItem()
        {
            var itemData = _items.Dequeue();
            Destroy(itemData.Obj);
            _removedItemsCount++;
        }

        public void Block(bool state)
        {
            _isBlocked = state;
        }

        public void Trigger()
        {
            if (_items.Count <= 0 || _isBlocked || CountingMachine.AvailableAmount <= 0)
                return;

            var selectedType = TopItemType;
            var limit = Mathf.Min(_items.Count, CountingMachine.AvailableAmount);
            var startJumpPos = ClickAnchorWorldPosition;

            for (var i = 0; i < limit; i++)
            {
                if (_items.Peek().Type != selectedType)
                    break;

                RemoveTopItem();
            }

            var spawnItemsAmount = _removedItemsCount;
            _removedItemsCount = 0;

            if (spawnItemsAmount <= 0)
                return;

            GameEvents.RaiseDeckSelected(
                selectedType,
                spawnItemsAmount,
                (startJumpPos.x, startJumpPos.y, startJumpPos.z));
        }
    }
}
