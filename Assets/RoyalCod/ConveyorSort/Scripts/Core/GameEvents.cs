// Defines and raises the global events used to coordinate gameplay systems.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public static class GameEvents
    {
        public static event Action<GameData> GameCoreStart;
        public static event Action<GameState, GameState> GameStateChanged;
        public static event Action LevelCleared;
        public static event Action<LevelConfig, ItemSump, CountingMachine, Receiver, Conveyor, List<PickUper>, List<Deck>> LevelInitialized;
        public static event Action<float> UpdateTick;
        public static event Action VisualLayoutChanged;
        public static event Action<ItemType, int, (float, float, float)> DeckSelected;
        public static event Action<List<Item>> ConveyorSetRegistered;
        public static event Action<Item> ConveyorItemStarted;
        public static event Action<ItemType> TapSumpItem;
        public static event Action ItemFly;
        public static event Action<List<Item>> SendItemsBack;
        public static event Action SumpItemAction;
        public static event Action<Item> ResetItem;
        public static event Action PickUpSet;
        public static event Action ReloadHolder;
        public static event Action SumpOverflow;
        public static event Action LevelWin;
        public static event Action LevelFail;
        public static event Action RetryButtonClicked;
        public static event Action NextLevelButtonClicked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            GameCoreStart = null;
            GameStateChanged = null;
            LevelCleared = null;
            LevelInitialized = null;
            UpdateTick = null;
            VisualLayoutChanged = null;
            DeckSelected = null;
            ConveyorSetRegistered = null;
            ConveyorItemStarted = null;
            TapSumpItem = null;
            ItemFly = null;
            SendItemsBack = null;
            SumpItemAction = null;
            ResetItem = null;
            PickUpSet = null;
            ReloadHolder = null;
            SumpOverflow = null;
            LevelWin = null;
            LevelFail = null;
            RetryButtonClicked = null;
            NextLevelButtonClicked = null;
        }

        public static void RaiseGameCoreStart(GameData gameData) => GameCoreStart?.Invoke(gameData);
        public static void RaiseGameStateChanged(GameState previous, GameState current) => GameStateChanged?.Invoke(previous, current);
        public static void RaiseLevelCleared() => LevelCleared?.Invoke();

        public static void RaiseLevelInitialized(
            LevelConfig levelConfig,
            ItemSump itemSump,
            CountingMachine countingMachine,
            Receiver receiver,
            Conveyor conveyor,
            List<PickUper> pickUpers,
            List<Deck> decks)
            => LevelInitialized?.Invoke(levelConfig, itemSump, countingMachine, receiver, conveyor, pickUpers, decks);

        public static void RaiseUpdateTick(float deltaTime) => UpdateTick?.Invoke(deltaTime);
        public static void RaiseVisualLayoutChanged() => VisualLayoutChanged?.Invoke();

        public static void RaiseDeckSelected(ItemType itemType, int amount, (float x, float y, float z) startJumpPosition)
            => DeckSelected?.Invoke(itemType, amount, startJumpPosition);

        public static void RaiseConveyorSetRegistered(List<Item> items) => ConveyorSetRegistered?.Invoke(items);
        public static void RaiseConveyorItemStarted(Item item) => ConveyorItemStarted?.Invoke(item);
        public static void RaiseTapSumpItem(ItemType itemType) => TapSumpItem?.Invoke(itemType);
        public static void RaiseItemFly() => ItemFly?.Invoke();
        public static void RaiseSendItemsBack(List<Item> items) => SendItemsBack?.Invoke(items);
        public static void RaiseSumpItemAction() => SumpItemAction?.Invoke();
        public static void RaiseResetItem(Item item) => ResetItem?.Invoke(item);
        public static void RaisePickUpSet() => PickUpSet?.Invoke();
        public static void RaiseReloadHolder() => ReloadHolder?.Invoke();
        public static void RaiseSumpOverflow() => SumpOverflow?.Invoke();
        public static void RaiseLevelWin() => LevelWin?.Invoke();
        public static void RaiseLevelFail() => LevelFail?.Invoke();
        public static void RaiseRetryButtonClicked() => RetryButtonClicked?.Invoke();
        public static void RaiseNextLevelButtonClicked() => NextLevelButtonClicked?.Invoke();
    }
}