// Stores shared prefabs, configurations, levels, and global gameplay settings.

using System;
using UnityEngine;

namespace ConveyorSort
{
    [CreateAssetMenu(fileName = "GameData", menuName = "Scriptable Objects/GameData")]
    public class GameData : ScriptableObject
    {
        [Header("Configs")]
        [SerializeField] private LevelConfig[] _levelConfigs;
        [SerializeField] private FxConfig _fxConfig;

        [Header("Screen Adaptation")]
        [Tooltip("Extra empty space around LevelConfig.FieldSize. 0.05 means 5% on each side.")]
        [Range(0f, 0.25f), SerializeField] private float _cameraPadding = 0.02f;
        [Tooltip("Camera zoom after fitting FieldSize. 1 = exact fit, values above 1 make the gameplay composition larger.")]
        [Range(0.5f, 2f), SerializeField] private float _cameraZoom = 1f;

        [Header("Touch Areas")]
        [Min(1f), SerializeField] private float _minimumTouchSize = 96f;
        [SerializeField] private Vector2 _touchAreaPadding = new Vector2(12f, 12f);

        public LevelConfig[] LevelConfigs => _levelConfigs;
        public FxConfig FxConfig => _fxConfig;
        public float CameraPadding => _cameraPadding;
        public float CameraZoom => _cameraZoom;
        public float MinimumTouchSize => _minimumTouchSize;
        public Vector2 TouchAreaPadding => _touchAreaPadding;

        public bool IsValid(out string error)
        {
            if (_levelConfigs == null || _levelConfigs.Length == 0) { error = "GameData must contain at least one LevelConfig."; return false; }
            if (!_fxConfig) { error = "FxConfig is not assigned."; return false; }
            foreach (var level in _levelConfigs)
            {
                if (!level) { error = "LevelConfigs contains a null entry."; return false; }
                if (!level.IsValid(out error)) { error = $"LevelConfig '{level.name}' is invalid: {error}"; return false; }
            }
            error = null; return true;
        }
    }

    [Serializable]
    public struct DeckSet
    {
        [SerializeField] private ItemType _itemType;
        [SerializeField] private int _amount;

        public ItemType ItemType => _itemType;
        public int Amount => _amount;

        public DeckSet(ItemType itemType, int amount)
        {
            _itemType = itemType;
            _amount = amount;
        }
    }

    [Serializable]
    public struct DeckData
    {
        [SerializeField] private DeckSet[] _deckSets;

        public DeckSet[] DeckSets => _deckSets;

        public DeckData(DeckSet[] deckSets)
        {
            _deckSets = deckSets;
        }
    }
}