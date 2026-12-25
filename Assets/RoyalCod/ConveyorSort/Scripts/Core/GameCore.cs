// Initializes core systems and manages the central game state lifecycle.

using UnityEngine;

namespace ConveyorSort
{
    public class GameCore : MonoBehaviour
    {
        [SerializeField] private GameData _gameData;

        private DeckSystem _deckSystem;
        private Factory _factory;
        private LevelSystem _levelSystem;
        private ConveyorSystem _conveyorSystem;
        private CameraFramingSystem _cameraFramingSystem;

        public GameState CurrentState { get; private set; } = GameState.None;
        public bool IsPlaying => CurrentState == GameState.Playing;

        private void Awake()
        {
            _deckSystem = GetComponentInChildren<DeckSystem>();
            _factory = GetComponent<Factory>();
            _levelSystem = GetComponent<LevelSystem>();
            _conveyorSystem = GetComponent<ConveyorSystem>();

            _cameraFramingSystem = GetComponent<CameraFramingSystem>();
            if (!_cameraFramingSystem)
                _cameraFramingSystem = gameObject.AddComponent<CameraFramingSystem>();
        }

        private void OnEnable()
        {
            GameEvents.LevelInitialized += OnLevelInitialized;
            GameEvents.LevelWin += OnLevelWin;
            GameEvents.LevelFail += OnLevelFail;
            GameEvents.RetryButtonClicked += BeginTransition;
            GameEvents.NextLevelButtonClicked += BeginTransition;
        }

        private void OnDisable()
        {
            GameEvents.LevelInitialized -= OnLevelInitialized;
            GameEvents.LevelWin -= OnLevelWin;
            GameEvents.LevelFail -= OnLevelFail;
            GameEvents.RetryButtonClicked -= BeginTransition;
            GameEvents.NextLevelButtonClicked -= BeginTransition;
        }

        private void Start()
        {
            _factory.Initialize(_gameData);
            _deckSystem.Initialize(_gameData);
            _conveyorSystem.Initialize(_gameData);
            _cameraFramingSystem.Initialize(_gameData);

            GameEvents.RaiseGameCoreStart(_gameData);
            _levelSystem.Initialize(_gameData);
        }

        private void Update()
        {
            if (IsPlaying)
                GameEvents.RaiseUpdateTick(Time.deltaTime);
        }

        private void OnLevelInitialized(LevelConfig config, ItemSump sump, CountingMachine counter,
            Receiver receiver, Conveyor conveyor, System.Collections.Generic.List<PickUper> pickUpers,
            System.Collections.Generic.List<Deck> decks)
        {
            _cameraFramingSystem.Fit(config);
            SetState(GameState.Playing);
        }

        private void OnLevelWin() => TryFinishLevel(GameState.LevelCompleted);
        private void OnLevelFail() => TryFinishLevel(GameState.LevelFailed);
        private void BeginTransition() => SetState(GameState.Transition);

        private bool TryFinishLevel(GameState result)
        {
            if (!IsPlaying)
                return false;

            SetState(result);
            return true;
        }

        private void SetState(GameState state)
        {
            if (CurrentState == state)
                return;

            var previous = CurrentState;
            CurrentState = state;
            GameEvents.RaiseGameStateChanged(previous, state);
        }
    }
}