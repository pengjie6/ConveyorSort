// Stores level layout, object placements, deck contents, and validation data.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    [CreateAssetMenu(fileName = "LevelConfig", menuName = "Scriptable Objects/LevelConfig")]
    public class LevelConfig : ScriptableObject
    {
        private const int CurrentCoordinateSystemVersion = 1;

        [SerializeField] private Vector2 _fieldSize = new(20f, 30f);
        [SerializeField] private ConveyorConfig _conveyorConfig;
        [SerializeField] private ItemSetConfig _itemSetConfig;
        [SerializeField] private List<Vector2> _conveyorMapPoints = new();
        [SerializeField, HideInInspector] private int _coordinateSystemVersion = CurrentCoordinateSystemVersion;

        [SerializeField] private List<DeckLevelObject> _deckMapPlacements = new();
        [SerializeField] private List<PickUperLevelObject> _pickUperMapPlacements = new();

        [SerializeField] private LevelPlacement _itemSumpMapPlacement = new();
        [SerializeField] private LevelPlacement _countingMachineMapPlacement = new();
        [SerializeField] private LevelPlacement _receiverMapPlacement = new();

        [SerializeField, HideInInspector] private List<LevelObject> _objects = new();

        public Vector2 FieldSize => _fieldSize;
        public ConveyorConfig ConveyorConfig => _conveyorConfig;
        public ItemSetConfig ItemSetConfig => _itemSetConfig;
        public IReadOnlyList<Vector2> ConveyorMapPoints => _conveyorMapPoints;
        public IReadOnlyList<DeckLevelObject> DeckMapPlacements => _deckMapPlacements;
        public IReadOnlyList<PickUperLevelObject> PickUperMapPlacements => _pickUperMapPlacements;

        public LevelPlacement ItemSumpMapPlacement => _itemSumpMapPlacement;
        public LevelPlacement CountingMachineMapPlacement => _countingMachineMapPlacement;
        public LevelPlacement ReceiverMapPlacement => _receiverMapPlacement;

    #if UNITY_EDITOR
        public bool UsesLegacyBottomLeftCoordinates => _coordinateSystemVersion < CurrentCoordinateSystemVersion;
        public bool HasLegacyObjects => _objects != null && _objects.Count > 0;
    #endif

        private void OnValidate()
        {
            EnsureSingletonObjectsExist();
        }

        public bool IsValid(out string error)
        {
            if (!_itemSetConfig)
            {
                error = "ItemSetConfig is not assigned.";
                return false;
            }

            if (!_itemSetConfig.IsValid(out error))
            {
                error = $"ItemSetConfig '{_itemSetConfig.name}' is invalid: {error}";
                return false;
            }

            if (!_conveyorConfig)
            {
                error = "ConveyorConfig is not assigned.";
                return false;
            }

            if (_conveyorMapPoints == null || _conveyorMapPoints.Count < 2)
            {
                error = "Conveyor must have at least 2 points.";
                return false;
            }

            if (_deckMapPlacements == null || _deckMapPlacements.Count < 1)
            {
                error = "Level must have at least 1 Deck.";
                return false;
            }

            if (_pickUperMapPlacements == null || _pickUperMapPlacements.Count < 1)
            {
                error = "Level must have at least 1 PickUper.";
                return false;
            }

            if (_itemSumpMapPlacement == null || _countingMachineMapPlacement == null || _receiverMapPlacement == null)
            {
                error = "Singleton level object placements are missing.";
                return false;
            }

            for (var i = 0; i < _deckMapPlacements.Count; i++)
            {
                var deck = _deckMapPlacements[i];
                if (deck == null)
                {
                    error = $"Deck placement {i} is null.";
                    return false;
                }

                var sets = deck.deckData.DeckSets;
                if (sets == null || sets.Length == 0)
                {
                    error = $"Deck placement {i} has no item sets.";
                    return false;
                }

                foreach (var set in sets)
                {
                    if (set.ItemType == ItemType.None || set.Amount <= 0)
                    {
                        error = $"Deck placement {i} contains an invalid item set.";
                        return false;
                    }
                }
            }

            for (var i = 0; i < _pickUperMapPlacements.Count; i++)
            {
                var pickUper = _pickUperMapPlacements[i];
                if (pickUper == null || pickUper.itemQueue == null || pickUper.itemQueue.Length == 0)
                {
                    error = $"PickUper placement {i} must have a non-empty item queue.";
                    return false;
                }

                foreach (var type in pickUper.itemQueue)
                {
                    if (type == ItemType.None)
                    {
                        error = $"PickUper placement {i} contains ItemType.None.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        public void AddConveyorPoint(Vector2 position)
        {
            _conveyorMapPoints.Add(position);
        }

        public void RemoveConveyorPointAt(int index)
        {
            if (IsValidIndex(index, _conveyorMapPoints.Count) == false)
                return;

            _conveyorMapPoints.RemoveAt(index);
        }

        public void SetConveyorPointPosition(int index, Vector2 position)
        {
            if (IsValidIndex(index, _conveyorMapPoints.Count) == false)
                return;

            _conveyorMapPoints[index] = position;
        }

        public void AddDeck(Vector2 position)
        {
            _deckMapPlacements.Add(DeckLevelObject.Create(position));
        }

        public void RemoveDeckAt(int index)
        {
            if (IsValidIndex(index, _deckMapPlacements.Count) == false)
                return;

            _deckMapPlacements.RemoveAt(index);
        }

        public void SetDeckPosition(int index, Vector2 position)
        {
            if (IsValidIndex(index, _deckMapPlacements.Count) == false)
                return;

            _deckMapPlacements[index].mapPosition = position;
        }

        public void AddPickUper(Vector2 position)
        {
            _pickUperMapPlacements.Add(PickUperLevelObject.Create(position));
        }

        public void RemovePickUperAt(int index)
        {
            if (IsValidIndex(index, _pickUperMapPlacements.Count) == false)
                return;

            _pickUperMapPlacements.RemoveAt(index);
        }

        public void SetPickUperPosition(int index, Vector2 position)
        {
            if (IsValidIndex(index, _pickUperMapPlacements.Count) == false)
                return;

            _pickUperMapPlacements[index].mapPosition = position;
        }

        public void SetItemSumpPosition(Vector2 position)
        {
            EnsureSingletonObjectsExist();
            _itemSumpMapPlacement.mapPosition = position;
        }

        public void SetCountingMachinePosition(Vector2 position)
        {
            EnsureSingletonObjectsExist();
            _countingMachineMapPlacement.mapPosition = position;
        }

        public void SetReceiverPosition(Vector2 position)
        {
            EnsureSingletonObjectsExist();
            _receiverMapPlacement.mapPosition = position;
        }

    #if UNITY_EDITOR
        public void TransformLayout(Vector2 scale, Vector2 offset)
        {
            if (_conveyorMapPoints != null)
            {
                for (int i = 0; i < _conveyorMapPoints.Count; i++)
                    _conveyorMapPoints[i] = TransformPosition(_conveyorMapPoints[i], scale, offset);
            }

            TransformPlacements(_deckMapPlacements, scale, offset);
            TransformPlacements(_pickUperMapPlacements, scale, offset);

            EnsureSingletonObjectsExist();
            TransformPlacement(_itemSumpMapPlacement, scale, offset);
            TransformPlacement(_countingMachineMapPlacement, scale, offset);
            TransformPlacement(_receiverMapPlacement, scale, offset);

            if (_objects != null)
            {
                for (int i = 0; i < _objects.Count; i++)
                    _objects[i].mapPosition = TransformPosition(_objects[i].mapPosition, scale, offset);
            }
        }

        private static void TransformPlacements<T>(List<T> placements, Vector2 scale, Vector2 offset)
            where T : LevelPlacement
        {
            if (placements == null)
                return;

            for (int i = 0; i < placements.Count; i++)
                TransformPlacement(placements[i], scale, offset);
        }

        private static void TransformPlacement(LevelPlacement placement, Vector2 scale, Vector2 offset)
        {
            if (placement != null)
                placement.mapPosition = TransformPosition(placement.mapPosition, scale, offset);
        }

        private static Vector2 TransformPosition(Vector2 position, Vector2 scale, Vector2 offset)
        {
            return Vector2.Scale(position, scale) + offset;
        }


        public void MigrateToCenteredCoordinates()
        {
            if (UsesLegacyBottomLeftCoordinates == false)
                return;

            Vector2 offset = _fieldSize * 0.5f;

            if (_conveyorMapPoints != null)
            {
                for (int i = 0; i < _conveyorMapPoints.Count; i++)
                    _conveyorMapPoints[i] -= offset;
            }

            ShiftPlacements(_deckMapPlacements, offset);
            ShiftPlacements(_pickUperMapPlacements, offset);

            EnsureSingletonObjectsExist();
            ShiftPlacement(_itemSumpMapPlacement, offset);
            ShiftPlacement(_countingMachineMapPlacement, offset);
            ShiftPlacement(_receiverMapPlacement, offset);

            if (_objects != null)
            {
                for (int i = 0; i < _objects.Count; i++)
                    _objects[i].mapPosition -= offset;
            }

            _coordinateSystemVersion = CurrentCoordinateSystemVersion;
        }

        private static void ShiftPlacements<T>(List<T> placements, Vector2 offset) where T : LevelPlacement
        {
            if (placements == null)
                return;

            for (int i = 0; i < placements.Count; i++)
                ShiftPlacement(placements[i], offset);
        }

        private static void ShiftPlacement(LevelPlacement placement, Vector2 offset)
        {
            if (placement != null)
                placement.mapPosition -= offset;
        }

        public void MigrateLegacyObjects()
        {
            if (_objects == null || _objects.Count == 0)
                return;

            EnsureSingletonObjectsExist();

            bool itemSumpMigrated = false;
            bool countingMachineMigrated = false;
            bool receiverMigrated = false;

            foreach (LevelObject obj in _objects)
            {
                switch (obj.type)
                {
                    case LevelObjectType.Deck:
                        _deckMapPlacements.Add(new DeckLevelObject
                        {
                            mapPosition = obj.mapPosition,
                            rotationY = obj.rotationY,
                            deckData = obj.deckData
                        });
                        break;

                    case LevelObjectType.PickUper:
                        _pickUperMapPlacements.Add(new PickUperLevelObject
                        {
                            mapPosition = obj.mapPosition,
                            rotationY = obj.rotationY,
                            itemQueue = obj.itemQueue ?? Array.Empty<ItemType>()
                        });
                        break;

                    case LevelObjectType.ItemSump:
                        if (itemSumpMigrated == false)
                        {
                            CopyPlacement(obj, _itemSumpMapPlacement);
                            itemSumpMigrated = true;
                        }
                        break;

                    case LevelObjectType.CounterMachine:
                        if (countingMachineMigrated == false)
                        {
                            CopyPlacement(obj, _countingMachineMapPlacement);
                            countingMachineMigrated = true;
                        }
                        break;

                    case LevelObjectType.Receiver:
                        if (receiverMigrated == false)
                        {
                            CopyPlacement(obj, _receiverMapPlacement);
                            receiverMigrated = true;
                        }
                        break;
                }
            }

            _objects.Clear();
        }

        private static void CopyPlacement(LevelObject source, LevelPlacement target)
        {
            target.mapPosition = source.mapPosition;
            target.rotationY = source.rotationY;
        }
    #endif

        private void EnsureSingletonObjectsExist()
        {
            _itemSumpMapPlacement ??= new LevelPlacement();
            _countingMachineMapPlacement ??= new LevelPlacement();
            _receiverMapPlacement ??= new LevelPlacement();
        }

        private static bool IsValidIndex(int index, int count)
        {
            return index >= 0 && index < count;
        }
    }

    [Serializable]
    public class LevelPlacement
    {
        public Vector2 mapPosition;
        public float rotationY;

        public Vector3 GetWorldPos(Vector2 mapSize)
        {
            return new Vector3(mapPosition.x, 0f, mapPosition.y);
        }
    }

    [Serializable]
    public class DeckLevelObject : LevelPlacement
    {
        public DeckData deckData;

        public static DeckLevelObject Create(Vector2 position)
        {
            return new DeckLevelObject
            {
                mapPosition = position,
                rotationY = 0f,
                deckData = new DeckData(Array.Empty<DeckSet>())
            };
        }
    }

    [Serializable]
    public class PickUperLevelObject : LevelPlacement
    {
        public ItemType[] itemQueue;

        public static PickUperLevelObject Create(Vector2 position)
        {
            return new PickUperLevelObject
            {
                mapPosition = position,
                rotationY = 0f,
                itemQueue = Array.Empty<ItemType>()
            };
        }
    }

    public enum LevelObjectType
    {
        Deck,
        PickUper,
        CounterMachine,
        ItemSump,
        Receiver
    }

    [Serializable]
    public class LevelObject
    {
        public LevelObjectType type;
        public Vector2 mapPosition;
        public float rotationY;
        public ItemType[] itemQueue;
        public DeckData deckData;
    }
}