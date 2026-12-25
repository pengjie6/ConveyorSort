// Coordinates item pickup processing between the conveyor, pickup machines, and holders.

using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public class PickUpingSystem : MonoBehaviour
    {
        private readonly List<Item> _itemsOnConveyor = new();
        private readonly Dictionary<Item, Vector3> _previousItemPositions = new();

        private List<PickUper> _pickUpers;
        private GameData _gameData;
        private ItemSetConfig _itemSet;

        private void OnEnable()
        {
            GameEvents.GameCoreStart += Initialize;
            GameEvents.LevelInitialized += OnLevelInitialized;
            GameEvents.ConveyorItemStarted += RegisterConveyorItem;
            GameEvents.UpdateTick += UpdateTick;
        }

        private void OnDisable()
        {
            GameEvents.GameCoreStart -= Initialize;
            GameEvents.LevelInitialized -= OnLevelInitialized;
            GameEvents.ConveyorItemStarted -= RegisterConveyorItem;
            GameEvents.UpdateTick -= UpdateTick;
        }

        private void Initialize(GameData gameData)
        {
            _gameData = gameData;
        }

        private void OnLevelInitialized(LevelConfig lvlConfig, ItemSump itemSump,
            CountingMachine countingMachine, Receiver receiver, Conveyor conveyor,
            List<PickUper> pickUpers, List<Deck> decks)
        {
            _itemSet = lvlConfig.ItemSetConfig;
            _itemsOnConveyor.Clear();
            _previousItemPositions.Clear();
            _pickUpers = pickUpers;
        }

        private void RegisterConveyorItem(Item item)
        {
            if (!item || !item.IsOnConveyor)
                return;

            if (!_itemsOnConveyor.Contains(item))
                _itemsOnConveyor.Add(item);

            _previousItemPositions[item] = item.transform.position;
        }

        private void UpdateTick(float deltaTime)
        {
            if (_pickUpers == null || _pickUpers.Count == 0 || _itemsOnConveyor.Count == 0)
                return;

            for (int i = 0; i < _itemsOnConveyor.Count;)
            {
                Item item = _itemsOnConveyor[i];

                if (!item)
                {
                    RemoveTrackedItemAt(i, item);
                    continue;
                }

                if (!item.IsOnConveyor)
                {
                    RemoveTrackedItemAt(i, item);
                    GameEvents.RaiseItemFly();
                    continue;
                }

                Vector3 currentPosition = item.transform.position;
                Vector3 previousPosition = _previousItemPositions.TryGetValue(item, out Vector3 previous)
                    ? previous
                    : currentPosition;

                bool wasPickedUp = CheckTriggers(item, previousPosition, currentPosition);
                if (wasPickedUp || !item.IsOnConveyor)
                {
                    RemoveTrackedItemAt(i, item);
                    GameEvents.RaiseItemFly();
                    continue;
                }

                _previousItemPositions[item] = currentPosition;
                i++;
            }
        }

        private void RemoveTrackedItemAt(int index, Item item)
        {
            _itemsOnConveyor.RemoveAt(index);

            if (item)
                _previousItemPositions.Remove(item);
        }

        private bool CheckTriggers(Item item, Vector3 previousPosition, Vector3 currentPosition)
        {
            PickUper targetPickUper = null;
            Holder targetHolder = null;
            float earliestHitT = float.MaxValue;

            for (int i = 0; i < _pickUpers.Count;)
            {
                PickUper pickUper = _pickUpers[i];

                if (!pickUper || pickUper.IsComplete)
                {
                    _pickUpers.RemoveAt(i);
                    continue;
                }

                Holder activeHolder = pickUper.ActiveHolder;
                bool canAccept = activeHolder != null &&
                                 activeHolder.HasFreePoints &&
                                 !pickUper.IsReloading &&
                                 pickUper.Type == item.Type;

                if (canAccept &&
                    pickUper.TryGetTriggerHitT(previousPosition, currentPosition, out float hitT) &&
                    hitT < earliestHitT)
                {
                    earliestHitT = hitT;
                    targetPickUper = pickUper;
                    targetHolder = activeHolder;
                }

                i++;
            }

            if (!targetPickUper || targetHolder == null)
                return false;

            if (!targetHolder.TryAddItem(item, () =>
                {
                    item.ChildTr.localRotation = Quaternion.Euler(_itemSet.ItemRotInPickUper);
                    if (targetHolder.IsFull)
                        targetPickUper.Reload();
                }))
            {
                return false;
            }

            GameEvents.RaiseResetItem(item);
            return true;
        }

    }
}