using UnityEngine;

namespace ConveyorSort
{
    /// <summary>
    /// Minimal orthographic camera fitter.
    /// The level editor uses centered X/Z coordinates, so the camera always
    /// centers world origin and changes only Orthographic Size to fit FieldSize.
    /// </summary>
    public class CameraFramingSystem : MonoBehaviour
    {
        private GameData _gameData;
        private Camera _camera;
        private LevelConfig _levelConfig;

        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private float _lastCameraPadding = float.NaN;
        private float _lastCameraZoom = float.NaN;

        public void Initialize(GameData gameData)
        {
            _gameData = gameData;
            _camera = Camera.main;
        }

        public void Fit(LevelConfig levelConfig)
        {
            _levelConfig = levelConfig;
            FitCurrentLevel();
        }

        private void Update()
        {
            if (!_levelConfig)
                return;

            bool screenChanged = Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight;
            bool settingsChanged = !Mathf.Approximately(_lastCameraPadding, _gameData.CameraPadding) ||
                                   !Mathf.Approximately(_lastCameraZoom, _gameData.CameraZoom);

            if (screenChanged || settingsChanged)
                FitCurrentLevel();
        }

        private void FitCurrentLevel()
        {
            if (!_levelConfig || !_gameData)
                return;

            if (!_camera)
                _camera = Camera.main;

            if (!_camera || !_camera.orthographic || Screen.width <= 0 || Screen.height <= 0)
                return;

            CenterCameraOnField();
            FitFieldIntoScreen();

            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            _lastCameraPadding = _gameData.CameraPadding;
            _lastCameraZoom = _gameData.CameraZoom;

            // Deck/Sump hit areas are screen-space, so refresh them after camera changes.
            GameEvents.RaiseVisualLayoutChanged();
        }

        private void CenterCameraOnField()
        {
            Vector3 forward = _camera.transform.forward;
            float forwardCoordinate = Vector3.Dot(_camera.transform.position, forward);

            // LevelConfig coordinates are centered around world (0, 0, 0).
            // Preserve only the camera distance along its viewing direction.
            _camera.transform.position = forward * forwardCoordinate;
        }

        private void FitFieldIntoScreen()
        {
            Vector2 fieldSize = _levelConfig.FieldSize;
            float halfX = Mathf.Max(0.01f, fieldSize.x * 0.5f);
            float halfZ = Mathf.Max(0.01f, fieldSize.y * 0.5f);

            Vector3 right = _camera.transform.right;
            Vector3 up = _camera.transform.up;

            Vector3[] corners =
            {
                new Vector3(-halfX, 0f, -halfZ),
                new Vector3(-halfX, 0f,  halfZ),
                new Vector3( halfX, 0f, -halfZ),
                new Vector3( halfX, 0f,  halfZ)
            };

            float minX = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;

            foreach (Vector3 corner in corners)
            {
                float x = Vector3.Dot(corner, right);
                float y = Vector3.Dot(corner, up);

                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }

            float projectedWidth = maxX - minX;
            float projectedHeight = maxY - minY;
            float aspect = (float)Screen.width / Screen.height;
            float padding = 1f + Mathf.Max(0f, _gameData.CameraPadding) * 2f;
            float zoom = Mathf.Max(0.01f, _gameData.CameraZoom);

            float sizeForHeight = projectedHeight * 0.5f * padding;
            float sizeForWidth = projectedWidth * 0.5f / aspect * padding;

            _camera.orthographicSize = Mathf.Max(sizeForHeight, sizeForWidth, 0.01f) / zoom;
        }
    }
}