// Moves items through the conveyor flow and coordinates counting, transfer, and reset behavior.

using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public class ConveyorSystem : MonoBehaviour
    {
        private GameData _gameData;
        private ItemSetConfig _itemSet;
        private Conveyor _conveyor;
        private CountingMachine _countingMachine;
        private ItemSump _itemSump;

        private ConveyorConfig _conveyorConfig;

        private Material _conveyorLineMat;
        private Vector3 _itemRotOnBelt;
        private Vector3 _itemOffsetOnBelt;
        private float _conveyorTextureSpeed;
        private float _conveyorTextureOffset;
        private double _conveyorRunStartedAt;
        private bool _isConveyorStopped = true;

        private void OnEnable()
        {
            GameEvents.LevelInitialized += OnLevelInitialized;
            GameEvents.DeckSelected += TransferItemsFromDeck;
            GameEvents.UpdateTick += OnUpdate;
            GameEvents.SendItemsBack += RunConveyorFromSump;
            GameEvents.ResetItem += OnResetItem;
            GameEvents.GameStateChanged += OnGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.LevelInitialized -= OnLevelInitialized;
            GameEvents.DeckSelected -= TransferItemsFromDeck;
            GameEvents.UpdateTick -= OnUpdate;
            GameEvents.SendItemsBack -= RunConveyorFromSump;
            GameEvents.ResetItem -= OnResetItem;
            GameEvents.GameStateChanged -= OnGameStateChanged;
        }

        public void Initialize(GameData gameData)
        {
            _gameData = gameData;
        }

        private void OnLevelInitialized(LevelConfig lvlConfig, ItemSump itemSump,
            CountingMachine countingMachine, Receiver receiver, Conveyor conveyor,
            List<PickUper> pickUpers, List<Deck> decks)
        {
            _itemSump = itemSump;
            _countingMachine = countingMachine;
            _conveyor = conveyor;
            _conveyorConfig = lvlConfig.ConveyorConfig;
            _itemSet = lvlConfig.ItemSetConfig;

            _conveyorLineMat = conveyor.BeltRenderer ? conveyor.BeltRenderer.material : null;
            _itemRotOnBelt = _itemSet.ItemRotOnConveyor;
            _itemOffsetOnBelt = _itemSet.ItemOffsetOnConveyor;
            _conveyorTextureSpeed = CalculateConveyorTextureSpeed();
            _conveyorTextureOffset = _conveyorLineMat
                ? _conveyorLineMat.mainTextureOffset.y
                : 0f;

            RunConveyor();
        }

        public void StopConveyor()
        {
            if (_isConveyorStopped)
                return;

            SaveCurrentTextureOffset();
            _isConveyorStopped = true;
            StopAllCoroutines();
        }

        private void OnGameStateChanged(GameState previous, GameState current)
        {
            if (current == GameState.Playing)
                RunConveyor();
            else
                StopConveyor();
        }

        public void RunConveyor()
        {
            if (!_isConveyorStopped)
                return;

            _conveyorRunStartedAt = Time.timeAsDouble;
            _isConveyorStopped = false;
        }

        private void TransferItemsFromDeck(ItemType itemType, int amount,
            (float x, float y, float z) startJumpPos)
        {
            if (!_countingMachine || !_itemSump || amount <= 0)
                return;

            var spawnPos = new Vector3(startJumpPos.x, startJumpPos.y, startJumpPos.z);
            var counterItems = SpawnItems(itemType, amount, spawnPos);

            RunConveyor(counterItems, false);
        }

        private void RunConveyorFromSump(List<Item> items)
        {
            RunConveyor(items, true);
        }

        private void RunConveyor(List<Item> items, bool returnSurplusToSump)
        {
            if (items == null || items.Count == 0)
                return;

            int itemsCount = items.Count;
            int surplus = _countingMachine.AddAmount(itemsCount);

            if (surplus > 0)
            {
                int startIndex = itemsCount - surplus;
                List<Item> excessItems = items.GetRange(startIndex, surplus);
                items.RemoveRange(startIndex, surplus);

                foreach (Item item in excessItems)
                {
                    if (returnSurplusToSump)
                        _itemSump.AddItemInSameType(item);
                    else
                        Factory.HideItem(item);
                }
            }

            DoItemsJourney(items);
        }

        private List<Item> SpawnItems(ItemType itemType, int amount, Vector3 position)
        {
            var items = new List<Item>();

            for (var i = 0; i < amount; i++)
            {
                var item = Factory.SpawnItem(itemType, position);

                if (item != null)
                {
                    item.ChildTr.localEulerAngles = _itemSet.ItemStartJumpRotation;
                    items.Add(item);
                }
            }

            return items;
        }

        private void DoItemsJourney(List<Item> items)
        {
            var conveyorPath = _conveyor.ConveyorPath;

            TweenRunner.DoAfterDelay(
                this,
                _conveyorConfig.NextItemMovementDelay * items.Count,
                () => GameEvents.RaiseConveyorSetRegistered(items));

            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var itemDelay = i * _conveyorConfig.NextItemMovementDelay;

                item.SetConveyorMark();

                var jumpRequest = new DoJumpRequest
                {
                    Runner = this,
                    Target = item.transform,
                    EndPosition = _countingMachine.ItemInputWorldPos,
                    JumpPower = _conveyorConfig.ItemJumpPower,
                    Duration = _conveyorConfig.ToCounterFlyDuration,
                    Delay = itemDelay,
                    PreAction = () => { Factory.SpawnSound(SoundType.ItemFlySound); },
                    PostAction = () =>
                    {
                        Factory.SpawnVfx(VfxType.ItemInsertVfx, _countingMachine.ItemInputWorldPos);
                        Factory.SpawnSound(SoundType.InsertSound);
                    }
                };

                TweenRunner.DoJump(jumpRequest);

                var moveAlongConveyorPathRequest = new MoveAlongPathRequest
                {
                    Runner = this,
                    Target = item.transform,
                    Path = conveyorPath,
                    Duration = GetConveyorMovementDuration(),
                    Delay = _conveyorConfig.ToCounterFlyDuration + itemDelay,
                    IsPostActionByCondition = true,
                    PreAction = () =>
                    {
                        if (item.ChildTr != item.transform)
                        {
                            item.ChildTr.localPosition = _itemOffsetOnBelt;
                            item.ChildTr.localEulerAngles = _itemRotOnBelt;
                        }

                        GameEvents.RaiseConveyorItemStarted(item);
                    },
                    PostAction = () =>
                    {
                        if (item.ChildTr != item.transform)
                        {
                            item.ChildTr.localPosition = default;
                            item.ChildTr.localEulerAngles = _itemSet.ItemRotInSump;
                        }

                        SendItemToSump(item);
                    },
                    Condition = () => item.IsOnConveyor
                };

                TweenRunner.MoveAlongPath(moveAlongConveyorPathRequest);
            }
        }

        private void SendItemToSump(Item conveyorItem)
        {
            conveyorItem.ResetState();
            GameEvents.RaiseResetItem(conveyorItem);
            GameEvents.RaiseItemFly();

            _itemSump.AddItemInSameType(conveyorItem);
        }

        private void OnResetItem(Item item)
        {
            _countingMachine.AddAmount(-1);
        }

        private float GetConveyorMovementDuration()
        {
            if (!_conveyor || _conveyor.ConveyorPath == null ||
                _conveyorConfig.ToReceiverMovementSpeed <= Mathf.Epsilon)
                return 0f;

            return _conveyor.ConveyorPath.GetLength() /
                   _conveyorConfig.ToReceiverMovementSpeed;
        }

        private float CalculateConveyorTextureSpeed()
        {
            if (!_conveyor || _conveyor.ConveyorPath == null ||
                _conveyorConfig.ToReceiverMovementSpeed <= Mathf.Epsilon)
                return 0f;

            return _conveyorConfig.ToReceiverMovementSpeed;
        }

        private void OnUpdate(float deltaTime)
        {
            if (_isConveyorStopped || !_conveyorLineMat ||
                _conveyorTextureSpeed <= 0f)
                return;

            ApplyTextureOffset(GetCurrentTextureOffset());
        }

        private float GetCurrentTextureOffset()
        {
            var elapsed = Time.timeAsDouble - _conveyorRunStartedAt;
            var travelled = elapsed * _conveyorTextureSpeed;

            return Mathf.Repeat(_conveyorTextureOffset - (float)travelled, 1f);
        }

        private void SaveCurrentTextureOffset()
        {
            if (!_conveyorLineMat || _conveyorTextureSpeed <= 0f)
                return;

            _conveyorTextureOffset = GetCurrentTextureOffset();
            ApplyTextureOffset(_conveyorTextureOffset);
        }

        private void ApplyTextureOffset(float y)
        {
            var offset = _conveyorLineMat.mainTextureOffset;
            offset.y = y;
            _conveyorLineMat.mainTextureOffset = offset;
        }
    }
}