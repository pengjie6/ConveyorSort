// Owns runtime pools and creates, reuses, and clears level objects and effects.

using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public class Factory : MonoBehaviour
    {
        private readonly Dictionary<ItemType, PoolOfItems> _itemPools = new();
        private readonly Dictionary<VfxType, PoolOfVfx> _vfxPools = new();
        private readonly Dictionary<SoundType, PoolOfSounds> _audioPools = new();
        private readonly HashSet<Item> _activeItems = new();
        private readonly List<GameObject> _poolRoots = new();

        private static Factory _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }
        private Transform _levelRoot;

        public Transform LevelRoot => EnsureLevelRoot();

        public void Initialize(GameData gameData)
        {
            if (!gameData)
            {
                Debug.LogError("Factory cannot initialize without GameData.", this);
                return;
            }

            if (_instance && _instance != this)
                _instance.ResetRuntimeState();

            ResetRuntimeState();
            _instance = this;
            EnsureLevelRoot();


            if (gameData.FxConfig)
            {
                AddVfxPool(VfxType.PickUpVfx, gameData.FxConfig.PickUpVfx);
                AddVfxPool(VfxType.ItemInsertVfx, gameData.FxConfig.ItemInsertVfx);
                AddAudioPool(SoundType.PickUpSound, gameData.FxConfig.PickUpSfx);
                AddAudioPool(SoundType.ItemFlySound, gameData.FxConfig.ItemFlySfx);
                AddAudioPool(SoundType.HolderReloadSound, gameData.FxConfig.HolderReloadSfx);
                AddAudioPool(SoundType.InsertSound, gameData.FxConfig.InsertItemSfx);
                AddAudioPool(SoundType.FailSound, gameData.FxConfig.FailSfx);
            }
        }

        public void ClearLevel()
        {
            foreach (var item in new List<Item>(_activeItems))
                HideItemInternal(item);

            if (_levelRoot)
                Destroy(_levelRoot.gameObject);

            _levelRoot = null;
            EnsureLevelRoot();
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void ResetRuntimeState()
        {
            foreach (var item in new List<Item>(_activeItems))
            {
                if (item)
                    Destroy(item.gameObject);
            }

            _activeItems.Clear();
            _itemPools.Clear();
            _vfxPools.Clear();
            _audioPools.Clear();

            foreach (var poolRoot in _poolRoots)
            {
                if (poolRoot)
                    Destroy(poolRoot);
            }

            _poolRoots.Clear();
        }

        private Transform EnsureLevelRoot()
        {
            if (_levelRoot)
                return _levelRoot;

            var root = new GameObject("LevelRuntime");
            root.transform.SetParent(transform, false);
            _levelRoot = root.transform;
            return _levelRoot;
        }


        public void SetItemSet(ItemSetConfig itemSet)
        {
            if (!itemSet)
            {
                Debug.LogError("Factory cannot switch to a null ItemSetConfig.", this);
                return;
            }

            foreach (var item in _activeItems)
                if (item) Destroy(item.gameObject);
            _activeItems.Clear();

            foreach (var pool in _itemPools.Values)
                if (pool) Destroy(pool.gameObject);
            _itemPools.Clear();

            FillItemPools(itemSet.ItemConfigs);
        }

        private void FillItemPools(IEnumerable<ItemConfig> configs)
        {
            if (configs == null)
                return;

            foreach (var config in configs)
            {
                if (config)
                    AddItemPool(config);
            }
        }

        private void AddItemPool(ItemConfig config)
        {
            if (!config.ItemPrefab)
            {
                Debug.LogError($"ItemConfig '{config.name}' has no Item prefab.", config);
                return;
            }

            if (_itemPools.ContainsKey(config.Type))
            {
                Debug.LogWarning($"Duplicate ItemConfig type ignored: {config.Type}", config);
                return;
            }

            var pool = CreatePool<PoolOfItems>($"Pool_{config.Type}");
            pool.Initialize(config);
            _itemPools.Add(config.Type, pool);
        }

        private void AddVfxPool(VfxType type, VisualFx prefab)
        {
            if (!prefab || _vfxPools.ContainsKey(type))
                return;

            var pool = CreatePool<PoolOfVfx>($"Pool_{type}");
            pool.Initialize(type, prefab);
            _vfxPools.Add(type, pool);
        }

        private void AddAudioPool(SoundType type, SoundFx prefab)
        {
            if (!prefab || _audioPools.ContainsKey(type))
                return;

            var pool = CreatePool<PoolOfSounds>($"Pool_{type}");
            pool.Initialize(type, prefab);
            _audioPools.Add(type, pool);
        }

        private T CreatePool<T>(string poolName) where T : Component
        {
            var go = new GameObject(poolName);
            go.transform.SetParent(transform, false);
            _poolRoots.Add(go);
            return go.AddComponent<T>();
        }

        private static bool TryGetInstance(out Factory factory)
        {
            factory = _instance;
            if (factory)
                return true;

            Debug.LogError("Factory is not initialized.");
            return false;
        }

        public static Item SpawnItem(ItemType type, Vector3 position)
        {
            if (!TryGetInstance(out var factory))
                return null;

            if (!factory._itemPools.TryGetValue(type, out var pool))
            {
                Debug.LogError($"Item pool not found: {type}", factory);
                return null;
            }

            var item = pool.Get(position);
            factory._activeItems.Add(item);
            return item;
        }

        public static void HideItem(Item item)
        {
            if (TryGetInstance(out var factory))
                factory.HideItemInternal(item);
        }

        private void HideItemInternal(Item item)
        {
            if (!item || !_activeItems.Remove(item))
                return;

            if (_itemPools.TryGetValue(item.Type, out var pool))
                pool.Put(item);
            else
                Destroy(item.gameObject);
        }

        public static T SpawnLevelObject<T>(T prefab, Vector3 position, Quaternion rotation) where T : Component
        {
            if (!TryGetInstance(out var factory) || !prefab)
                return null;

            return Instantiate(prefab, position, rotation, factory.LevelRoot);
        }

        public static GameObject SpawnLevelObject(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (!TryGetInstance(out var factory) || !prefab)
                return null;

            return Instantiate(prefab, position, rotation, factory.LevelRoot);
        }

        public static GameObject CreateLevelObject(string name)
        {
            if (!TryGetInstance(out var factory))
                return null;

            var go = new GameObject(name);
            go.transform.SetParent(factory.LevelRoot, false);
            return go;
        }

        public static void SpawnVfx(VfxType type, Vector3 position)
        {
            if (TryGetInstance(out var factory) && factory._vfxPools.TryGetValue(type, out var pool))
                pool.Get(position);
        }

        public static void HideVfx(VfxType type, VisualFx fx)
        {
            if (fx && TryGetInstance(out var factory) && factory._vfxPools.TryGetValue(type, out var pool))
                pool.Put(fx);
        }

        public static void SpawnSound(SoundType type)
        {
            if (TryGetInstance(out var factory) && factory._audioPools.TryGetValue(type, out var pool))
                pool.Get();
        }

        public static void HideSound(SoundType type, SoundFx fx)
        {
            if (fx && TryGetInstance(out var factory) && factory._audioPools.TryGetValue(type, out var pool))
                pool.Put(fx);
        }
    }

    public enum VfxType { PickUpVfx, ItemInsertVfx }
    public enum SoundType { PickUpSound, HolderReloadSound, ItemFlySound, FailSound, InsertSound }
}
