// Controls a pickup machine, its holder sequence, trigger area, and reload animations.

using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public class PickUper : MonoBehaviour
    {
        private const float AnimationFallbackDelay = 1f;

        private float _triggerOffset = 1f;
        private float _triggerRadius = 1f;

        public bool HasActiveType =>
            _typeOrder != null &&
            _typeIndex >= 0 &&
            _typeIndex < _typeOrder.Length;

        public ItemType Type
        {
            get
            {
                if (!HasActiveType)
                {
                    throw new System.InvalidOperationException(
                        $"PickUper has no active type. Index: {_typeIndex}, " +
                        $"Length: {_typeOrder?.Length ?? 0}, Object: {name}");
                }

                return _typeOrder[_typeIndex];
            }
        }

        public Holder ActiveHolder => HasActiveType && _holders.TryGetValue(Type, out var holder) ? holder : null;
        public bool IsComplete { get; private set; }
        public bool IsReloading { get; private set; } = true;

        private ItemType[] _typeOrder;
        private Transform _holderBodyTr;
        private Transform _trigger;
        private Dictionary<ItemType, Holder> _holders;
        private Animator _animator;
        private int _typeIndex;
        private bool _isInitialized;
        private Coroutine _animationFallback;

        public void Initialize(Dictionary<ItemType, Holder> holders, ItemType[] typeOrder, float triggerOffset, float triggerRadius)
        {
            if (_isInitialized)
                return;

            if (holders == null || holders.Count == 0)
                throw new System.ArgumentException("PickUper requires at least one holder.", nameof(holders));
            if (typeOrder == null || typeOrder.Length == 0)
                throw new System.ArgumentException("PickUper requires a non-empty item queue.", nameof(typeOrder));

            _triggerOffset = triggerOffset;
            _triggerRadius = triggerRadius;

            _holders = holders;
            _typeOrder = typeOrder;
            _animator = GetComponent<Animator>();
            _trigger = new GameObject("Trigger").transform;
            _holderBodyTr = new GameObject("HolderBody").transform;
            _trigger.SetParent(transform, false);
            _holderBodyTr.SetParent(transform, false);
            _trigger.localPosition = Vector3.back * _triggerOffset;
            _holderBodyTr.localPosition = Vector3.zero;

            foreach (var holder in holders.Values)
                holder.transform.SetParent(_holderBodyTr, false);

            SwitchHolderBody();

            if (_animator)
            {
                _animator.Rebind();
                _animator.Update(0f);
            }

            _isInitialized = true;
            ScheduleAnimationFallback(AnimationFallbackDelay, AfterInitAnimationAction);
        }

        public bool IsPosInTrigger(Vector3 pos)
        {
            if (!_trigger)
                return false;

            return (pos - _trigger.position).sqrMagnitude <= _triggerRadius * _triggerRadius;
        }

        public bool TryGetTriggerHitT(Vector3 from, Vector3 to, out float hitT)
        {
            hitT = 0f;

            if (!_trigger)
                return false;

            Vector3 direction = to - from;
            float a = Vector3.Dot(direction, direction);
            float radiusSqr = _triggerRadius * _triggerRadius;
            Vector3 fromCenter = from - _trigger.position;

            if (fromCenter.sqrMagnitude <= radiusSqr)
                return true;

            if (a <= Mathf.Epsilon)
                return false;

            float b = Vector3.Dot(fromCenter, direction);
            float c = Vector3.Dot(fromCenter, fromCenter) - radiusSqr;
            float discriminant = b * b - a * c;

            if (discriminant < 0f)
                return false;

            float t = (-b - Mathf.Sqrt(discriminant)) / a;
            if (t < 0f || t > 1f)
                return false;

            hitT = t;
            return true;
        }

        private void SwitchHolderBody()
        {
            foreach (var holder in _holders.Values)
                holder.gameObject.SetActive(false);

            if (ActiveHolder)
                ActiveHolder.gameObject.SetActive(true);
        }

        public void Reload()
        {
            if (IsReloading || IsComplete)
                return;

            IsReloading = true;
            GameEvents.RaisePickUpSet();
            Factory.SpawnVfx(VfxType.PickUpVfx, transform.position + Vector3.up * 2);

            if (_animator)
                _animator.SetTrigger("Reload");

            ScheduleAnimationFallback(AnimationFallbackDelay, AfterReloadAnimationAction);
        }

        public void AfterInitAnimationAction()
        {
            if (!IsReloading || IsComplete)
                return;

            CancelAnimationFallback();
            IsReloading = false;
        }

        public void AfterReloadAnimationAction()
        {
            if (!IsReloading || IsComplete)
                return;

            CancelAnimationFallback();

            if (_animator)
                _animator.ResetTrigger("Reload");

            GameEvents.RaiseReloadHolder();
            ActiveHolder?.RemoveAllItems();
            _typeIndex++;

            if (_typeIndex >= _typeOrder.Length)
            {
                IsComplete = true;
                IsReloading = false;

                if (_animator)
                    _animator.enabled = false;

                return;
            }

            SwitchHolderBody();
            IsReloading = false;
        }

        private void ScheduleAnimationFallback(float delay, System.Action action)
        {
            CancelAnimationFallback();
            _animationFallback = TweenRunner.DoAfterDelay(this, delay, () =>
            {
                _animationFallback = null;
                action?.Invoke();
            });
        }

        private void CancelAnimationFallback()
        {
            if (_animationFallback == null)
                return;

            StopCoroutine(_animationFallback);
            _animationFallback = null;
        }

        private void OnDisable()
        {
            CancelAnimationFallback();
        }
    }
}