// Handles Deck/Sump input and automatically sizes touch areas from their visible geometry.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ConveyorSort
{
    public class DeckSystem : MonoBehaviour
    {
        private readonly List<Button> _deckHitAreas = new List<Button>();
        private readonly List<Button> _sumpHitAreas = new List<Button>();

        private RectTransform _uiDecksRoot;
        private Canvas _canvas;
        private Camera _uiCamera;
        private Camera _worldCamera;

        private List<Deck> _decks;
        private ItemSump _itemSump;
        private LevelConfig _currentLvlConfig;
        private GameData _gameData;

        private float _lastMinimumTouchSize = float.NaN;
        private Vector2 _lastTouchAreaPadding = new Vector2(float.NaN, float.NaN);

        private void Awake()
        {
            _canvas = GetComponentInChildren<Canvas>();
            if (!_canvas)
            {
                Debug.LogError("DeckSystem requires a Canvas in its children.", this);
                return;
            }

            var rootGo = new GameObject("UI_Decks_Root", typeof(RectTransform));
            _uiDecksRoot = rootGo.GetComponent<RectTransform>();
            _uiDecksRoot.SetParent(_canvas.transform, false);
            _uiDecksRoot.anchorMin = Vector2.zero;
            _uiDecksRoot.anchorMax = Vector2.one;
            _uiDecksRoot.offsetMin = Vector2.zero;
            _uiDecksRoot.offsetMax = Vector2.zero;
            _uiDecksRoot.pivot = new Vector2(0.5f, 0.5f);

            _worldCamera = Camera.main;
            _uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : (_canvas.worldCamera ? _canvas.worldCamera : Camera.main);
        }

        public void Initialize(GameData gameData)
        {
            _gameData = gameData;
            if (_gameData != null)
            {
                _lastMinimumTouchSize = _gameData.MinimumTouchSize;
                _lastTouchAreaPadding = _gameData.TouchAreaPadding;
            }
        }

        private void Update()
        {
            if (_gameData == null || _decks == null)
                return;

            // Deck visuals move during refresh/tween animations. Keep their invisible
            // UI hit areas synchronized with the rendered items so a tap never targets
            // a stale rectangle after the stack has moved. The number of decks is small,
            // so this screen-bounds update is inexpensive and much more robust than
            // trying to predict every layout-changing animation.
            UpdateDeckHitAreas();

            bool touchSettingsChanged =
                !Mathf.Approximately(_lastMinimumTouchSize, _gameData.MinimumTouchSize) ||
                _lastTouchAreaPadding != _gameData.TouchAreaPadding;

            if (!touchSettingsChanged)
                return;

            _lastMinimumTouchSize = _gameData.MinimumTouchSize;
            _lastTouchAreaPadding = _gameData.TouchAreaPadding;
            RefreshAllHitAreas();
        }

        private void OnEnable()
        {
            GameEvents.LevelInitialized += OnLevelInitialized;
            GameEvents.SumpItemAction += RefreshSumpTriggerAreas;
            GameEvents.DeckSelected += OnDeckSelected;
            GameEvents.ConveyorSetRegistered += OnConveyorSetRegistered;
            GameEvents.GameStateChanged += OnGameStateChanged;
            GameEvents.VisualLayoutChanged += RefreshAllHitAreas;
        }

        private void OnDisable()
        {
            GameEvents.LevelInitialized -= OnLevelInitialized;
            GameEvents.SumpItemAction -= RefreshSumpTriggerAreas;
            GameEvents.DeckSelected -= OnDeckSelected;
            GameEvents.ConveyorSetRegistered -= OnConveyorSetRegistered;
            GameEvents.GameStateChanged -= OnGameStateChanged;
            GameEvents.VisualLayoutChanged -= RefreshAllHitAreas;
        }

        private void OnLevelInitialized(
            LevelConfig lvlConfig,
            ItemSump itemSump,
            CountingMachine countingMachine,
            Receiver receiver,
            Conveyor conveyor,
            List<PickUper> pickUpers,
            List<Deck> decks)
        {
            ClearHitAreas(_deckHitAreas);
            ClearHitAreas(_sumpHitAreas);

            _currentLvlConfig = lvlConfig;
            _itemSump = itemSump;
            _decks = decks;

            if (!_worldCamera)
                _worldCamera = Camera.main;

            CreateDeckHitAreas();

            int sumpAreaCount = lvlConfig.ItemSetConfig != null && lvlConfig.ItemSetConfig.ItemConfigs != null
                ? lvlConfig.ItemSetConfig.ItemConfigs.Length
                : 0;

            for (var i = 0; i < sumpAreaCount; i++)
                _sumpHitAreas.Add(CreateTriggerArea($"SumpHitArea_{i + 1}"));

            RefreshAllHitAreas();

            // AddItemsToDeck/Deck.Refresh can still be tweening when LevelInitialized
            // is raised. Refresh once more after the initial stack animation settles.
            TweenRunner.DoAfterDelay(this, 0.55f, RefreshAllHitAreas);
        }

        private void ClearHitAreas(List<Button> buttons)
        {
            foreach (var button in buttons)
            {
                if (button)
                    Destroy(button.gameObject);
            }

            buttons.Clear();
        }

        private void CreateDeckHitAreas()
        {
            if (_currentLvlConfig == null ||
                _currentLvlConfig.DeckMapPlacements == null ||
                _currentLvlConfig.DeckMapPlacements.Count == 0 ||
                _decks == null)
                return;

            for (var i = 0; i < _decks.Count; i++)
            {
                var deck = _decks[i];
                var button = CreateTriggerArea($"DeckHitArea_{i + 1}");
                if (deck)
                    button.onClick.AddListener(deck.Trigger);
                _deckHitAreas.Add(button);
            }
        }

        private Button CreateTriggerArea(string objectName)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = _canvas.gameObject.layer;
            go.transform.SetParent(_uiDecksRoot, false);
            go.transform.SetAsLastSibling();

            var image = go.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;

            var button = go.GetComponent<Button>();
            button.transition = Selectable.Transition.None;

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;

            return button;
        }

        private void RefreshAllHitAreas()
        {
            UpdateDeckHitAreas();
            RefreshSumpTriggerAreas();
        }

        private void UpdateDeckHitAreas()
        {
            if (_decks == null || !_worldCamera || !_uiDecksRoot || _gameData == null)
                return;

            for (var i = 0; i < _deckHitAreas.Count; i++)
            {
                var hitArea = _deckHitAreas[i];
                if (!hitArea)
                    continue;

                if (i >= _decks.Count)
                {
                    hitArea.gameObject.SetActive(false);
                    continue;
                }

                var deck = _decks[i];
                if (!deck || deck.IsEmpty || !deck.TryGetVisualScreenRect(_worldCamera, out var screenRect))
                {
                    hitArea.gameObject.SetActive(false);
                    continue;
                }

                ApplyScreenRect(hitArea, screenRect);
                hitArea.gameObject.SetActive(true);
            }
        }

        private void RefreshSumpTriggerAreas()
        {
            if (!_itemSump || !_worldCamera || !_uiDecksRoot || _gameData == null)
                return;

            foreach (var hitArea in _sumpHitAreas)
            {
                if (hitArea)
                    hitArea.gameObject.SetActive(false);
            }

            var groups = _itemSump.GetItemTypeGroups();
            int count = Mathf.Min(groups.Count, _sumpHitAreas.Count);

            for (var i = 0; i < count; i++)
            {
                var group = groups[i];
                var renderers = new List<Renderer>();

                foreach (var item in group.Items)
                {
                    if (item)
                        renderers.AddRange(item.GetComponentsInChildren<Renderer>(false));
                }

                if (!ScreenBoundsUtility.TryGetScreenRect(_worldCamera, renderers, out var screenRect))
                    continue;

                var button = _sumpHitAreas[i];
                button.gameObject.name = $"SumpHitArea_{group.Type}";
                ApplyScreenRect(button, screenRect);

                ItemType itemType = group.Type;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => GameEvents.RaiseTapSumpItem(itemType));
                button.gameObject.SetActive(true);
            }
        }

        private void ApplyScreenRect(Button button, Rect screenRect)
        {
            if (!button || !ScreenBoundsUtility.TryScreenRectToCanvasRect(
                    screenRect, _uiDecksRoot, _uiCamera, out var canvasRect))
                return;

            Vector2 visualSize = canvasRect.size + _gameData.TouchAreaPadding * 2f;
            Vector2 finalSize = new Vector2(
                Mathf.Max(visualSize.x, _gameData.MinimumTouchSize),
                Mathf.Max(visualSize.y, _gameData.MinimumTouchSize));

            var rt = button.GetComponent<RectTransform>();
            rt.anchoredPosition = canvasRect.center;
            rt.sizeDelta = finalSize;
        }

        private void OnDeckSelected(ItemType itemType, int amount, (float, float, float) p)
        {
            if (amount <= 0 || _decks == null)
                return;

            foreach (var deck in _decks)
            {
                if (deck)
                    deck.Block(true);
            }
        }

        private void OnGameStateChanged(GameState previous, GameState current)
        {
            bool interactable = current == GameState.Playing;

            foreach (var button in _deckHitAreas)
                if (button) button.interactable = interactable;

            foreach (var button in _sumpHitAreas)
                if (button) button.interactable = interactable;

            if (_decks == null)
                return;

            foreach (var deck in _decks)
                if (deck) deck.Block(!interactable);
        }

        private void OnConveyorSetRegistered(List<Item> items)
        {
            if (_decks == null)
                return;

            foreach (var deck in _decks)
            {
                if (!deck)
                    continue;

                deck.Refresh();
                deck.Block(false);
            }

            // Deck.Refresh animates the stack for 0.5 seconds; update the visual bounds after it settles.
            TweenRunner.DoAfterDelay(this, 0.5f, UpdateDeckHitAreas);
        }
    }
}