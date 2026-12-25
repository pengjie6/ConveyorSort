// Stores matching items for a pickup machine and tracks holder capacity.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public class Holder : MonoBehaviour
    {
        protected ItemPoint[] ItemPoints => _itemPoints;
        public Transform Tr { get; private set; }

        private ItemPoint[] _itemPoints;
        protected List<Item> _items;
        protected int _capacity;
        private int _curPointInd;

        public bool HasFreePoints => _curPointInd < _capacity;
        public bool IsFull => _items.Count >= _capacity;

        protected virtual void Awake()
        {
            Tr = transform;
            _itemPoints = GetComponentsInChildren<ItemPoint>();
            _capacity = _itemPoints.Length;
            _items = new List<Item>();
        }

        public virtual bool TryAddItem(Item item, Action successAction = null)
        {
            if (_items.Count >= _capacity || _curPointInd >= _capacity)
                return false;

            Transform itemPointTr = _itemPoints[_curPointInd++].transform;

            const float pickupDuration = 0.25f;

            item.ResetState();
            item.transform.SetParent(itemPointTr);

            var request = new DoJumpRequest
            {
                Runner = this,
                Target = item.transform,
                EndPosition = itemPointTr.position,
                Duration = pickupDuration,
                JumpPower = 5f,
                EndEulerAngles = itemPointTr.rotation.eulerAngles,
                PostAction = () =>
                {
                    // The holder can still be moving slightly because of the PickUper animator.
                    // DoJump uses a world-space end position captured before the tween starts,
                    // so always snap the item back to its ItemPoint in local space afterwards.
                    item.transform.localPosition = Vector3.zero;
                    item.transform.localRotation = Quaternion.identity;
                    item.ChildTr.localPosition = Vector3.zero;

                    _items.Add(item);
                    successAction?.Invoke();
                }
            };

            TweenRunner.DoJump(request);
            
            return true;
        }

        public void RemoveAllItems()
        {
            foreach (var item in _items)
            {
                Factory.HideItem(item);
            }

            _items.Clear();
            _curPointInd = 0;
        }
    }
}
