// Stores the complete visual/item set used by a level.

using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    [CreateAssetMenu(fileName = "ItemSetConfig", menuName = "Scriptable Objects/ItemSetConfig")]
    public class ItemSetConfig : ScriptableObject
    {
        [Header("Items")]
        [SerializeField] private ItemConfig[] _itemConfigs;

        [Header("Item Placement")]
        [Range(0.01f, 1f), SerializeField] private float _deckItemOffsetY;
        [SerializeField] private Vector3 _itemOffsetOnConveyor;
        [SerializeField] private Vector3 _itemRotOnConveyor;
        [SerializeField] private Vector3 _itemRotInSump;
        [SerializeField] private Vector3 _itemRotInPickUper;
        [SerializeField] private Vector3 _itemRotInDeck;
        [SerializeField] private Vector3 _itemStartJumpOffset;
        [SerializeField] private Vector3 _itemStartJumpRotation;

        [Header("Prefabs")]
        [SerializeField] private PickUper _pickUperPrefab;
        [SerializeField] private ItemSump _itemSumpPrefab;
        [SerializeField] private CountingMachine _countingMachinePrefab;
        [SerializeField] private GameObject _deckBodyPrefab;
        [SerializeField] private Receiver _receiverPrefab;

        public ItemConfig[] ItemConfigs => _itemConfigs;
        public float DeckItemOffsetY => _deckItemOffsetY;
        public Vector3 ItemOffsetOnConveyor => _itemOffsetOnConveyor;
        public Vector3 ItemRotOnConveyor => _itemRotOnConveyor;
        public Vector3 ItemRotInSump => _itemRotInSump;
        public Vector3 ItemRotInPickUper => _itemRotInPickUper;
        public Vector3 ItemRotInDeck => _itemRotInDeck;
        public Vector3 ItemStartJumpOffset => _itemStartJumpOffset;
        public Vector3 ItemStartJumpRotation => _itemStartJumpRotation;
        public PickUper PickUperPrefab => _pickUperPrefab;
        public ItemSump ItemSumpPrefab => _itemSumpPrefab;
        public CountingMachine CountingMachinePrefab => _countingMachinePrefab;
        public GameObject DeckBodyPrefab => _deckBodyPrefab;
        public Receiver ReceiverPrefab => _receiverPrefab;

        public bool IsValid(out string error)
        {
            if (_itemConfigs == null || _itemConfigs.Length == 0) { error = "ItemSetConfig must contain at least one ItemConfig."; return false; }
            var types = new HashSet<ItemType>();
            foreach (var config in _itemConfigs)
            {
                if (!config) { error = "ItemConfigs contains a null entry."; return false; }
                if (config.Type == ItemType.None) { error = $"ItemConfig '{config.name}' uses ItemType.None."; return false; }
                if (!config.ItemPrefab || !config.HolderPrefab) { error = $"ItemConfig '{config.name}' must have both Item and Holder prefabs."; return false; }
                if (!types.Add(config.Type)) { error = $"Duplicate ItemConfig type: {config.Type}."; return false; }
            }
            if (!_pickUperPrefab || !_itemSumpPrefab || !_countingMachinePrefab || !_deckBodyPrefab || !_receiverPrefab)
            { error = "All ItemSetConfig prefabs must be assigned."; return false; }
            error = null; return true;
        }
    }
}
