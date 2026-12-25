// Creates, clears, reloads, and advances runtime levels from level configuration data.

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ConveyorSort
{
    public class LevelSystem : MonoBehaviour
    {
        private readonly Dictionary<ItemType, ItemConfig> _itemConfigs = new Dictionary<ItemType, ItemConfig>();
        private LevelConfig[] _levelConfigs;
        private LevelConfig _currentLvlConfig;
        private GameData _gameData;
        private Factory _factory;
        
        private Conveyor _conveyor;
        private ItemSump _itemSump;
        private CountingMachine _countingMachine;
        private Receiver _receiver;
        private List<PickUper> _pickUpers;
        private List<Deck> _decks;
        
        private int _pickUpersCount;
        private int _currentLvl;

        private int CurrentLvl
        {
            get => _currentLvl;
            set => _currentLvl = value >= _levelConfigs.Length ? 0 : value;
        }

        private void OnEnable()
        {
            GameEvents.RetryButtonClicked += ReloadLevel;
            GameEvents.NextLevelButtonClicked += LoadNextLevel;
            GameEvents.PickUpSet += OnPickUpSet;
            GameEvents.SumpOverflow += OnSumpOverflow;
            GameEvents.LevelFail += StopAllCoroutines;
            GameEvents.LevelWin += StopAllCoroutines;
        }

        private void OnDisable()
        {
            GameEvents.RetryButtonClicked -= ReloadLevel;
            GameEvents.NextLevelButtonClicked -= LoadNextLevel;
            GameEvents.PickUpSet -= OnPickUpSet;
            GameEvents.SumpOverflow -= OnSumpOverflow;
            GameEvents.LevelWin -= StopAllCoroutines;
            GameEvents.LevelFail -= StopAllCoroutines;
        }

        public void Initialize(GameData gameData)
        {
            if (!gameData)
            {
                Debug.LogError("Cannot initialize levels without GameData.", this);
                return;
            }

            if (!gameData.IsValid(out var error))
            {
                Debug.LogError($"Cannot initialize levels: {error}", this);
                return;
            }

            _gameData = gameData;
            _factory = GetComponent<Factory>();
            if (!_factory)
            {
                Debug.LogError("LevelSystem requires a Factory component on the same GameObject.", this);
                return;
            }

            _levelConfigs = gameData.LevelConfigs;
            InitCurrentLevel();
        }

        private void InitCurrentLevel()
        {
            _currentLvlConfig = _levelConfigs[CurrentLvl];
            var itemSet = _currentLvlConfig.ItemSetConfig;
            _factory.SetItemSet(itemSet);
            _pickUpersCount = _currentLvlConfig.PickUperMapPlacements.Sum(pump => pump.itemQueue?.Length ?? 0);
            _itemConfigs.Clear();

            for (var i = 0; i < itemSet.ItemConfigs.Length; i++)
            {
                var config = itemSet.ItemConfigs[i];
                _itemConfigs[config.Type] = config;
            }
            
            SpawnMachines();
            
            GameEvents.RaiseLevelInitialized(_currentLvlConfig, _itemSump, _countingMachine, _receiver, _conveyor, new List<PickUper>(_pickUpers), new List<Deck>(_decks));
        }

        private void ClearLevel()
        {
            StopAllCoroutines();
            _factory.ClearLevel();

            _pickUpers?.Clear();
            _decks?.Clear();
            _itemSump = null;
            _countingMachine = null;
            _receiver = null;
            _conveyor = null;

            GameEvents.RaiseLevelCleared();
        }
        
        private void SpawnMachines()
        {
            var itemSet = _currentLvlConfig.ItemSetConfig;
            var conveyorObj = Factory.CreateLevelObject("Conveyor");
            _conveyor = conveyorObj.AddComponent<Conveyor>();
            _conveyor.Initialize(_currentLvlConfig);
            
            var mapSize = _currentLvlConfig.FieldSize;
            var itemSumpLevelData = _currentLvlConfig.ItemSumpMapPlacement;
            _itemSump = Factory.SpawnLevelObject(itemSet.ItemSumpPrefab, itemSumpLevelData.GetWorldPos(mapSize), Quaternion.Euler(0,itemSumpLevelData.rotationY,0));
            var countingMachineLevelData = _currentLvlConfig.CountingMachineMapPlacement;
            _countingMachine = Factory.SpawnLevelObject(itemSet.CountingMachinePrefab, countingMachineLevelData.GetWorldPos(mapSize), Quaternion.Euler(0,countingMachineLevelData.rotationY,0));
            var receiverLevelData = _currentLvlConfig.ReceiverMapPlacement;
            _receiver = Factory.SpawnLevelObject(itemSet.ReceiverPrefab, receiverLevelData.GetWorldPos(mapSize), Quaternion.Euler(0,receiverLevelData.rotationY,0));
            _pickUpers = SpawnPickUpers();
            _decks = BuildDecks();
        }

        private List<PickUper> SpawnPickUpers()
        {
            var itemSet = _currentLvlConfig.ItemSetConfig;
            var prefabMap = itemSet.ItemConfigs
                .ToDictionary(x => x.Type, x => x.HolderPrefab);

            var ps = _currentLvlConfig.PickUperMapPlacements;
            var fieldSize = _currentLvlConfig.FieldSize;
            var prefab = itemSet.PickUperPrefab;
            
            var pickUpers = new List<PickUper>();
            
            for (var i = 0; i < ps.Count; i++)
            {
                var data = ps[i];
                var spawnPos = data.GetWorldPos(fieldSize);
                var rotation = Quaternion.Euler(0, data.rotationY, 0);
                var pickUper = Factory.SpawnLevelObject(prefab, spawnPos, rotation);
                
                var dict = data.itemQueue
                    .Distinct()
                    .ToDictionary(
                        type => type,
                        type => Instantiate(prefabMap[type], pickUper.transform));

                pickUper.Initialize(dict, data.itemQueue, _currentLvlConfig.ConveyorConfig.PickUpTriggerOffset, _currentLvlConfig.ConveyorConfig.PickUpTriggerRadius);

                pickUpers.Add(pickUper);
            }
            
            return pickUpers;
        }
        
        private List<Deck> BuildDecks()
        {
            var itemSet = _currentLvlConfig.ItemSetConfig;
            var deckPlacements = _currentLvlConfig.DeckMapPlacements;
            var decks = new List<Deck>();
            for (var i = 0; i < deckPlacements.Count; i++)
            {
                var deckData = deckPlacements[i].deckData;
                var go = Factory.CreateLevelObject($"Deck_{i + 1}");

                var decksData = _currentLvlConfig.DeckMapPlacements;
                var spawnPos = decksData[i].GetWorldPos(_currentLvlConfig.FieldSize);
                var spawnRot = Quaternion.Euler(0,decksData[i].rotationY,0);
            
                go.transform.localPosition = spawnPos;
                go.transform.localRotation = Quaternion.identity;
            
                var body = Factory.SpawnLevelObject(itemSet.DeckBodyPrefab, spawnPos, spawnRot);
                body.transform.SetParent(go.transform, true);

                var deck = go.AddComponent<Deck>();
                var deckSets = deckData.DeckSets;
                deck.Initialize(
                    itemSet.DeckItemOffsetY,
                    deckSets.Sum(s => s.Amount),
                    itemSet.ItemRotInDeck,
                    itemSet.ItemStartJumpOffset);
                
                foreach (var set in deckData.DeckSets)
                {
                    if (_itemConfigs.TryGetValue(set.ItemType, out var config))
                        deck.AddItemsToDeck(set.Amount, config);
                    else
                        Debug.LogWarning($"ItemConfig for {set.ItemType} was not found.");
                }

                decks.Add(deck);
            }

            return decks;
        }
        
        private void ReloadLevel()
        {
            ClearLevel();
            InitCurrentLevel();
        }
        
        private void LoadNextLevel()
        {
            ClearLevel();
            CurrentLvl++;
            InitCurrentLevel();
        }
        
        private void OnPickUpSet()
        {
            _pickUpersCount--;
            if (_pickUpersCount <= 0)
            {
                GameEvents.RaiseLevelWin();
            }
        }

        private void OnSumpOverflow()
        {
            GameEvents.RaiseLevelFail();
        }
    }
}
