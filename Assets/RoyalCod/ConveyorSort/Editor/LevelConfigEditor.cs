using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ConveyorSort
{
    [CustomEditor(typeof(LevelConfig))]
    public class LevelConfigEditor : Editor
    {
        private enum ToolMode
        {
            Move,
            Delete,
            AddBezierPoint,
            AddDeck,
            AddPickUper,
            PlaceCountingMachine,
            PlaceItemSump,
            PlaceReceiver
        }

        private enum SelectionType
        {
            None,
            ConveyorPoint,
            Deck,
            PickUper,
            ItemSump,
            CountingMachine,
            Receiver
        }

        private const string ItemSetConfigProperty = "_itemSetConfig";
        private const string ConveyorConfigProperty = "_conveyorConfig";
        private const string FieldSizeProperty = "_fieldSize";
        private const string ConveyorPointsProperty = "_conveyorMapPoints";

        private const string DecksProperty = "_deckMapPlacements";
        private const string PickUpersProperty = "_pickUperMapPlacements";
        private const string ItemSumpProperty = "_itemSumpMapPlacement";
        private const string CountingMachineProperty = "_countingMachineMapPlacement";
        private const string ReceiverProperty = "_receiverMapPlacement";

        private const string OneTypeMinProperty = "_oneTypeMin";
        private const string OneTypeMaxProperty = "_oneTypeMax";

        private const int SegmentsPerCurve = 20;

        private const float CanvasHeight = 520f;
        private const float PointRadius = 6f;
        private const float PointPickRadius = 14f;
        private const float ObjectPickRadius = 18f;

        private const float ObjectSize = 36f;
        private const float DirectionArrowSpacingMultiplier = 1f;
        private const float DirectionArrowLengthMultiplier = 0.5f;
        private const float DirectionArrowWidthMultiplier = 0.25f;
        private const float DirectionArrowMinSpacing = 1.2f;
        private const float DirectionArrowMinLength = 0.45f;
        private const float DirectionArrowMinWidth = 0.28f;

        private static readonly ToolMode[] FirstToolRow =
        {
            ToolMode.AddBezierPoint,
            ToolMode.AddDeck,
            ToolMode.AddPickUper
        };

        private static readonly string[] FirstToolRowLabels =
        {
            "+ Bezier",
            "+ Deck",
            "+ PickUper"
        };

        private static readonly ToolMode[] SecondToolRow =
        {
            ToolMode.PlaceCountingMachine,
            ToolMode.PlaceItemSump,
            ToolMode.PlaceReceiver
        };

        private static readonly string[] SecondToolRowLabels =
        {
            "Place Counter",
            "Place Sump",
            "Place Receiver"
        };

        private ToolMode _tool;
        private SelectionType _selectionType = SelectionType.None;
        private int _selectedIndex = -1;

        private Vector2 _layoutScale = Vector2.one;
        private Vector2 _layoutOffset = Vector2.zero;
        private bool _compositionSettingsExpanded;
        private ItemSetConfig _itemSetConfig;
        private Vector3[] _footprintGuiPoints = System.Array.Empty<Vector3>();
        private Vector3[] _closedFootprintGuiPoints = System.Array.Empty<Vector3>();

        private void OnEnable()
        {
            ResolveItemSetConfig();
            EditorApplication.projectChanged += OnProjectChanged;
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= OnProjectChanged;
        }

        private void OnProjectChanged()
        {
            ResolveItemSetConfig();
            Repaint();
            SceneView.RepaintAll();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            LevelConfig config = (LevelConfig)target;
            ResolveItemSetConfig();

            DrawSettings(config);

            DrawCoordinateMigration(config);
            DrawLegacyMigration(config);

            EditorGUILayout.Space(8);
            DrawToolbar();

            EditorGUILayout.Space(8);
            DrawLevelView(config);

            DrawSelectedInspector();

            EditorGUILayout.Space(8);
            DrawRawData();
            DrawValidation(config);
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawSettings(LevelConfig config)
        {
            DrawCompositionSettings(config);
        }

        private void DrawCompositionSettings(LevelConfig config)
        {
            _compositionSettingsExpanded = EditorGUILayout.Foldout(
                _compositionSettingsExpanded,
                "Composition Settings",
                true);

            if (_compositionSettingsExpanded == false)
                return;

            EditorGUI.indentLevel++;
            DrawProperty(FieldSizeProperty);
            DrawProperty(ItemSetConfigProperty);
            DrawProperty(ConveyorConfigProperty);

            EditorGUILayout.Space(4f);
            DrawLayoutTransform(config);

            EditorGUILayout.Space(6f);
            DrawMapIconCacheControls();

            EditorGUI.indentLevel--;
        }

        private void DrawMapIconCacheControls()
        {
            EditorGUILayout.Space(4f);

            if (_itemSetConfig == null)
            {
                EditorGUILayout.HelpBox(
                    "ItemSetConfig is not assigned. Map objects use fallback icons until it is assigned.",
                    MessageType.Warning);

                if (GUILayout.Button("Refresh ItemSetConfig"))
                    ResolveItemSetConfig();

                return;
            }

            if (GUILayout.Button("Refresh Map & Scene"))
            {
                MapPrefabFootprintCache.Clear();
                WarmUpMapIconCache();

                EditorApplication.QueuePlayerLoopUpdate();
                Repaint();
                SceneView.RepaintAll();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
        }

        private void ResolveItemSetConfig()
        {
            _itemSetConfig = (target as LevelConfig)?.ItemSetConfig;
        }

        private void WarmUpMapIconCache()
        {
            if (_itemSetConfig == null)
                return;

            TryWarmUp(_itemSetConfig.DeckBodyPrefab);
            TryWarmUp(_itemSetConfig.PickUperPrefab ? _itemSetConfig.PickUperPrefab.gameObject : null);
            TryWarmUp(_itemSetConfig.ItemSumpPrefab ? _itemSetConfig.ItemSumpPrefab.gameObject : null);
            TryWarmUp(_itemSetConfig.CountingMachinePrefab ? _itemSetConfig.CountingMachinePrefab.gameObject : null);
            TryWarmUp(_itemSetConfig.ReceiverPrefab ? _itemSetConfig.ReceiverPrefab.gameObject : null);
        }

        private static void TryWarmUp(GameObject prefab)
        {
            if (prefab != null)
                MapPrefabFootprintCache.TryGet(prefab, out _);
        }

        private void DrawValidation(LevelConfig config)
        {
            if (config.IsValid(out string error))
            {
                EditorGUILayout.HelpBox("Level config is valid.", MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(error, MessageType.Warning);
        }

        private void DrawLayoutTransform(LevelConfig config)
        {
            _layoutScale = EditorGUILayout.Vector2Field("Composition Scale", _layoutScale);
            _layoutScale.x = Mathf.Max(0.01f, _layoutScale.x);
            _layoutScale.y = Mathf.Max(0.01f, _layoutScale.y);

            _layoutOffset = EditorGUILayout.Vector2Field("Composition Offset", _layoutOffset);

            bool hasTransform = _layoutScale != Vector2.one || _layoutOffset != Vector2.zero;

            using (new EditorGUI.DisabledScope(hasTransform == false))
            {
                if (GUILayout.Button("Apply Composition Transform"))
                {
                    serializedObject.ApplyModifiedProperties();

                    Undo.RecordObject(config, "Transform Level Composition");
                    config.TransformLayout(_layoutScale, _layoutOffset);
                    EditorUtility.SetDirty(config);

                    ClearSelection();
                    serializedObject.Update();
                    Repaint();
                }
            }

            using (new EditorGUI.DisabledScope(hasTransform == false))
            {
                if (GUILayout.Button("Apply And Reset To Identity"))
                {
                    serializedObject.ApplyModifiedProperties();

                    Undo.RecordObject(config, "Bake Level Composition Transform");
                    config.TransformLayout(_layoutScale, _layoutOffset);
                    EditorUtility.SetDirty(config);

                    _layoutScale = Vector2.one;
                    _layoutOffset = Vector2.zero;

                    ClearSelection();
                    serializedObject.Update();
                    Repaint();
                }
            }

            EditorGUILayout.HelpBox(
                "Scale works around world zero independently on X and Y. Offset moves the whole composition. " +
                "Apply changes the saved positions and keeps the current transform values. " +
                "Apply And Reset To Identity bakes the same change into the composition and then returns the controls " +
                "to Scale (1, 1) and Offset (0, 0).",
                MessageType.Info);
        }

        private void DrawCoordinateMigration(LevelConfig config)
        {
            if (config.UsesLegacyBottomLeftCoordinates == false)
                return;

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(
                "This asset still uses bottom-left map coordinates. Migrate it once to centered coordinates before editing or running the level.",
                MessageType.Warning);

            if (GUILayout.Button("Migrate To Centered Coordinates"))
            {
                serializedObject.ApplyModifiedProperties();

                Undo.RecordObject(config, "Migrate Level Coordinates");
                config.MigrateToCenteredCoordinates();

                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();

                ClearSelection();
                serializedObject.Update();
            }
        }

        private void DrawLegacyMigration(LevelConfig config)
        {
            if (config.HasLegacyObjects == false)
                return;

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(
                "This asset contains legacy Objects data. Press the button below to migrate it into Decks, PickUpers and singleton objects.",
                MessageType.Warning);

            if (GUILayout.Button("Migrate Legacy Objects"))
            {
                serializedObject.ApplyModifiedProperties();

                Undo.RecordObject(config, "Migrate Legacy Objects");
                config.MigrateLegacyObjects();

                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();

                ClearSelection();
                serializedObject.Update();
            }
        }

        private void DrawOneTypeRange()
        {
            SerializedProperty min = serializedObject.FindProperty(OneTypeMinProperty);
            SerializedProperty max = serializedObject.FindProperty(OneTypeMaxProperty);

            if (min == null || max == null)
            {
                EditorGUILayout.HelpBox("One type range properties not found.", MessageType.Error);
                return;
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("One type range", GUILayout.Width(110f));
            min.intValue = EditorGUILayout.IntField(min.intValue);
            max.intValue = EditorGUILayout.IntField(max.intValue);
            EditorGUILayout.EndHorizontal();

            min.intValue = Mathf.Max(1, min.intValue);
            max.intValue = Mathf.Max(min.intValue, max.intValue);
        }

        private void DrawToolbar()
        {
            EditorGUILayout.LabelField("Tools", EditorStyles.boldLabel);

            DrawToolRow(FirstToolRow, FirstToolRowLabels);
            DrawToolRow(SecondToolRow, SecondToolRowLabels);

            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();

            DrawToolToggle(ToolMode.Move, "Move");
            DrawToolToggle(ToolMode.Delete, "Delete");

            GUILayout.EndHorizontal();
        }

        private void DrawToolRow(ToolMode[] modes, string[] labels)
        {
            int selected = GetSelectedToolIndex(modes);
            int result = GUILayout.Toolbar(selected, labels);

            if (result >= 0)
                _tool = modes[result];
        }

        private void DrawToolToggle(ToolMode mode, string label)
        {
            if (GUILayout.Toggle(_tool == mode, label, EditorStyles.toolbarButton))
                _tool = mode;
        }

        private int GetSelectedToolIndex(ToolMode[] modes)
        {
            for (int i = 0; i < modes.Length; i++)
            {
                if (_tool == modes[i])
                    return i;
            }

            return -1;
        }

        private void DrawLevelView(LevelConfig config)
        {
            Rect rect = GetLevelViewRect(config);

            EditorGUI.DrawRect(rect, new Color(0.13f, 0.13f, 0.13f));

            DrawGrid(rect, config);
            DrawConveyor(config, rect);
            DrawObjects(config, rect);
            DrawConveyorPoints(config, rect);
            HandleInput(config, rect);
        }

        private Rect GetLevelViewRect(LevelConfig config)
        {
            Vector2 fieldSize = GetSafeFieldSize(config);
            float availableWidth = Mathf.Max(100f, EditorGUIUtility.currentViewWidth - 40f);
            float aspect = fieldSize.x / fieldSize.y;

            float height = Mathf.Min(CanvasHeight, availableWidth / aspect);
            float width = height * aspect;

            Rect rect = GUILayoutUtility.GetRect(
                width,
                height,
                GUILayout.Width(width),
                GUILayout.Height(height));

            rect.x += Mathf.Max(0f, (availableWidth - width) * 0.5f);
            return rect;
        }

        private void DrawGrid(Rect rect, LevelConfig config)
        {
            Vector2 fieldSize = GetSafeFieldSize(config);

            Handles.BeginGUI();
            Handles.color = new Color(1f, 1f, 1f, 0.08f);

            Vector2 halfSize = fieldSize * 0.5f;

            int minX = Mathf.CeilToInt(-halfSize.x);
            int maxX = Mathf.FloorToInt(halfSize.x);
            int minY = Mathf.CeilToInt(-halfSize.y);
            int maxY = Mathf.FloorToInt(halfSize.y);

            for (int x = minX; x <= maxX; x++)
                DrawGridLine(new Vector2(x, -halfSize.y), new Vector2(x, halfSize.y), rect, config);

            for (int y = minY; y <= maxY; y++)
                DrawGridLine(new Vector2(-halfSize.x, y), new Vector2(halfSize.x, y), rect, config);

            Handles.EndGUI();
        }

        private void DrawGridLine(Vector2 from, Vector2 to, Rect rect, LevelConfig config)
        {
            Handles.DrawLine(
                WorldToCanvas(from, rect, config),
                WorldToCanvas(to, rect, config));
        }

        private void DrawConveyor(LevelConfig config, Rect rect)
        {
            List<Vector2> path = BuildEditorPath(config);

            if (path.Count < 2)
                return;

            float halfWidth = GetConveyorPreviewWidth(config) * 0.5f;

            Handles.BeginGUI();

            Handles.color = new Color(1f, 1f, 0f, 0.2f);
            DrawConveyorFill(path, halfWidth, rect, config);

            Handles.color = Color.yellow;
            DrawOffsetPath(path, halfWidth, rect, config);
            DrawOffsetPath(path, -halfWidth, rect, config);

            DrawConveyorDirectionArrows(path, halfWidth, rect, config);

            Handles.EndGUI();
        }

        private float GetConveyorPreviewWidth(LevelConfig config)
        {
            if (config.ConveyorConfig == null)
                return 0.5f;

            return Mathf.Max(0.01f, config.ConveyorConfig.Width);
        }

        private List<Vector2> BuildEditorPath(LevelConfig config)
        {
            var path = new List<Vector2>();
            IReadOnlyList<Vector2> points = config.ConveyorMapPoints;

            if (points.Count < 2)
                return path;

            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector2 p0 = GetClampedPoint(points, i - 1);
                Vector2 p1 = GetClampedPoint(points, i);
                Vector2 p2 = GetClampedPoint(points, i + 1);
                Vector2 p3 = GetClampedPoint(points, i + 2);

                for (int segment = 0; segment < SegmentsPerCurve; segment++)
                {
                    float t = segment / (float)SegmentsPerCurve;
                    path.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }

            path.Add(points[^1]);
            return path;
        }

        private void DrawConveyorFill(List<Vector2> path, float halfWidth, Rect rect, LevelConfig config)
        {
            for (int i = 0; i < path.Count - 1; i++)
            {
                GetSegmentOffsets(path, i, halfWidth, out Vector2 leftA, out Vector2 rightA, out Vector2 leftB,
                    out Vector2 rightB);

                Handles.DrawAAConvexPolygon(
                    WorldToCanvas(leftA, rect, config),
                    WorldToCanvas(leftB, rect, config),
                    WorldToCanvas(rightB, rect, config),
                    WorldToCanvas(rightA, rect, config));
            }
        }

        private void DrawOffsetPath(List<Vector2> path, float offset, Rect rect, LevelConfig config)
        {
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 a = path[i] + GetPathNormal(path, i) * offset;
                Vector2 b = path[i + 1] + GetPathNormal(path, i + 1) * offset;

                Handles.DrawLine(WorldToCanvas(a, rect, config), WorldToCanvas(b, rect, config), 2f);
            }
        }

        private void DrawConveyorDirectionArrows(List<Vector2> path, float halfWidth, Rect rect, LevelConfig config)
        {
            float conveyorWidth = halfWidth * 2f;
            float spacing = Mathf.Max(DirectionArrowMinSpacing, conveyorWidth * DirectionArrowSpacingMultiplier);
            float arrowLength = Mathf.Max(DirectionArrowMinLength, conveyorWidth * DirectionArrowLengthMultiplier);
            float arrowWidth = Mathf.Max(DirectionArrowMinWidth, conveyorWidth * DirectionArrowWidthMultiplier);

            float nextArrowDistance = spacing * 0.5f;
            float travelledDistance = 0f;

            Handles.color = new Color(0.05f, 0.05f, 0.05f, 0.9f);

            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 segmentStart = path[i];
                Vector2 segmentEnd = path[i + 1];
                Vector2 segment = segmentEnd - segmentStart;
                float segmentLength = segment.magnitude;

                if (segmentLength < 0.0001f)
                    continue;

                Vector2 direction = segment / segmentLength;
                Vector2 normal = new(-direction.y, direction.x);

                while (travelledDistance + segmentLength >= nextArrowDistance)
                {
                    float distanceInSegment = nextArrowDistance - travelledDistance;
                    Vector2 center = segmentStart + direction * distanceInSegment;

                    DrawConveyorDirectionArrow(center, direction, normal, arrowLength, arrowWidth, rect, config);
                    nextArrowDistance += spacing;
                }

                travelledDistance += segmentLength;
            }
        }

        private void DrawConveyorDirectionArrow(
            Vector2 center,
            Vector2 direction,
            Vector2 normal,
            float length,
            float width,
            Rect rect,
            LevelConfig config)
        {
            Vector2 tip = center + direction * (length * 0.5f);
            Vector2 tail = center - direction * (length * 0.5f);
            Vector2 left = tail + normal * (width * 0.5f);
            Vector2 right = tail - normal * (width * 0.5f);

            Handles.DrawAAConvexPolygon(
                WorldToCanvas(tip, rect, config),
                WorldToCanvas(left, rect, config),
                WorldToCanvas(right, rect, config));
        }

        private void GetSegmentOffsets(
            List<Vector2> path,
            int index,
            float halfWidth,
            out Vector2 leftA,
            out Vector2 rightA,
            out Vector2 leftB,
            out Vector2 rightB)
        {
            Vector2 normalA = GetPathNormal(path, index);
            Vector2 normalB = GetPathNormal(path, index + 1);

            leftA = path[index] + normalA * halfWidth;
            rightA = path[index] - normalA * halfWidth;
            leftB = path[index + 1] + normalB * halfWidth;
            rightB = path[index + 1] - normalB * halfWidth;
        }

        private Vector2 GetPathNormal(List<Vector2> path, int index)
        {
            Vector2 direction;

            if (index <= 0)
                direction = path[1] - path[0];
            else if (index >= path.Count - 1)
                direction = path[^1] - path[^2];
            else
                direction = path[index + 1] - path[index - 1];

            if (direction.sqrMagnitude < 0.0001f)
                return Vector2.up;

            direction.Normalize();
            return new Vector2(-direction.y, direction.x);
        }

        private static Vector2 GetClampedPoint(IReadOnlyList<Vector2> points, int index)
        {
            return points[Mathf.Clamp(index, 0, points.Count - 1)];
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;

            return 0.5f * (
                2f * p1 +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private void DrawConveyorPoints(LevelConfig config, Rect rect)
        {
            for (int i = 0; i < config.ConveyorMapPoints.Count; i++)
            {
                Vector2 pos = WorldToCanvas(config.ConveyorMapPoints[i], rect, config);
                Rect pointRect = new(pos.x - PointRadius, pos.y - PointRadius, PointRadius * 2f, PointRadius * 2f);

                bool selected = _selectionType == SelectionType.ConveyorPoint && _selectedIndex == i;
                EditorGUI.DrawRect(pointRect, selected ? Color.green : Color.white);
            }
        }

        private void DrawObjects(LevelConfig config, Rect rect)
        {
            Handles.BeginGUI();

            for (int i = 0; i < config.DeckMapPlacements.Count; i++)
                DrawObject(config.DeckMapPlacements[i], LevelObjectType.Deck, IsSelected(SelectionType.Deck, i), rect,
                    config, i);

            for (int i = 0; i < config.PickUperMapPlacements.Count; i++)
                DrawObject(config.PickUperMapPlacements[i], LevelObjectType.PickUper,
                    IsSelected(SelectionType.PickUper, i), rect, config);

            DrawObject(config.ItemSumpMapPlacement, LevelObjectType.ItemSump, IsSelected(SelectionType.ItemSump), rect,
                config);
            DrawObject(config.CountingMachineMapPlacement, LevelObjectType.CounterMachine,
                IsSelected(SelectionType.CountingMachine), rect, config);
            DrawObject(config.ReceiverMapPlacement, LevelObjectType.Receiver, IsSelected(SelectionType.Receiver), rect,
                config);

            Handles.EndGUI();
        }

        private bool IsSelected(SelectionType type, int index = -1)
        {
            return _selectionType == type && _selectedIndex == index;
        }

        private void DrawObject(
            LevelPlacement obj,
            LevelObjectType type,
            bool selected,
            Rect rect,
            LevelConfig config,
            int deckIndex = -1)
        {
            if (obj == null)
                return;

            Vector2 center = WorldToCanvas(obj.mapPosition, rect, config);
            Matrix4x4 oldMatrix = GUI.matrix;

            GUIUtility.RotateAroundPivot(obj.rotationY, center);
            DrawObjectShape(type, center, selected, rect, config);

            if (type == LevelObjectType.Deck && deckIndex >= 0)
            {
                GUIStyle style = new GUIStyle(EditorStyles.boldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 18,
                    normal = { textColor = Color.black }
                };

                GUI.Label(
                    new Rect(center.x - 18, center.y - 18, 36, 36),
                    deckIndex.ToString(),
                    style);
            }

            GUI.matrix = oldMatrix;

            GUI.Label(
                new Rect(center.x - 55f, center.y + 18f, 110f, 20f),
                $"{GetObjectLabel(type)} {obj.rotationY:0}°",
                EditorStyles.centeredGreyMiniLabel);
        }

        private void DrawObjectShape(
            LevelObjectType type,
            Vector2 center,
            bool selected,
            Rect rect,
            LevelConfig config)
        {
            Color outlineColor = selected ? Color.green : Color.white;

            if (TryGetObjectFootprint(type, out MapPrefabFootprint footprint))
            {
                DrawFootprint(footprint, center, GetObjectColor(type), outlineColor, rect, config);
            }
            else
            {
                Rect mainRect = GetCenteredRect(center, ObjectSize, ObjectSize);
                EditorGUI.DrawRect(mainRect, GetObjectColor(type));
                DrawRectOutline(mainRect, outlineColor, 2f);
            }

            if (type == LevelObjectType.PickUper)
                DrawPickUperForward(center, rect, config);
        }

        private bool TryGetObjectFootprint(LevelObjectType type, out MapPrefabFootprint footprint)
        {
            footprint = default;

            if (_itemSetConfig == null)
                ResolveItemSetConfig();

            GameObject prefab = GetPrefabForType(type);
            return prefab != null && MapPrefabFootprintCache.TryGet(prefab, out footprint);
        }

        private GameObject GetPrefabForType(LevelObjectType type)
        {
            if (_itemSetConfig == null)
                return null;

            return type switch
            {
                LevelObjectType.Deck => _itemSetConfig.DeckBodyPrefab,
                LevelObjectType.PickUper => _itemSetConfig.PickUperPrefab ? _itemSetConfig.PickUperPrefab.gameObject : null,
                LevelObjectType.CounterMachine => _itemSetConfig.CountingMachinePrefab
                    ? _itemSetConfig.CountingMachinePrefab.gameObject
                    : null,
                LevelObjectType.ItemSump => _itemSetConfig.ItemSumpPrefab ? _itemSetConfig.ItemSumpPrefab.gameObject : null,
                LevelObjectType.Receiver => _itemSetConfig.ReceiverPrefab ? _itemSetConfig.ReceiverPrefab.gameObject : null,
                _ => null
            };
        }

        private void DrawFootprint(
            MapPrefabFootprint footprint,
            Vector2 center,
            Color fillColor,
            Color outlineColor,
            Rect rect,
            LevelConfig config)
        {
            if (footprint.Points == null || footprint.Points.Length < 3)
                return;

            EnsureFootprintGuiBuffers(footprint.Points.Length);

            Vector2 fieldSize = GetSafeFieldSize(config);
            float pixelsPerWorldUnitX = rect.width / fieldSize.x;
            float pixelsPerWorldUnitY = rect.height / fieldSize.y;

            for (int i = 0; i < footprint.Points.Length; i++)
            {
                Vector2 local = footprint.Points[i];

                Vector3 point = new(
                    center.x + local.x * pixelsPerWorldUnitX,
                    center.y - local.y * pixelsPerWorldUnitY,
                    0f);

                _footprintGuiPoints[i] = point;
                _closedFootprintGuiPoints[i] = point;
            }

            _closedFootprintGuiPoints[footprint.Points.Length] =
                _footprintGuiPoints[0];

            Handles.color = fillColor;
            Handles.DrawAAConvexPolygon(_footprintGuiPoints);

            Handles.color = outlineColor;
            Handles.DrawAAPolyLine(2f, _closedFootprintGuiPoints);
        }

        private void EnsureFootprintGuiBuffers(int pointCount)
        {
            if (_footprintGuiPoints.Length != pointCount)
                _footprintGuiPoints = new Vector3[pointCount];

            int closedPointCount = pointCount + 1;

            if (_closedFootprintGuiPoints.Length != closedPointCount)
                _closedFootprintGuiPoints = new Vector3[closedPointCount];
        }

        private void DrawPickUperForward(Vector2 center, Rect rect, LevelConfig config)
        {
            if (config.ConveyorConfig == null)
                return;

            Vector2 fieldSize = GetSafeFieldSize(config);
            float pixelsPerWorldUnitX = rect.width / fieldSize.x;
            float pixelsPerWorldUnitY = rect.height / fieldSize.y;
            float pixelsPerWorldUnit = Mathf.Min(pixelsPerWorldUnitX, pixelsPerWorldUnitY);

            float triggerOffset = Mathf.Max(0f, config.ConveyorConfig.PickUpTriggerOffset);
            float triggerRadius = Mathf.Max(0f, config.ConveyorConfig.PickUpTriggerRadius);

            Vector2 triggerCenter = center + Vector2.up * (triggerOffset * pixelsPerWorldUnitY);
            float triggerRadiusPixels = triggerRadius * pixelsPerWorldUnit;

            Handles.color = Color.white;
            Handles.DrawLine(center, triggerCenter);
            Handles.DrawWireDisc(triggerCenter, Vector3.forward, triggerRadiusPixels);
        }

        private static Rect GetCenteredRect(Vector2 center, float width, float height)
        {
            return new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
        }

        private static Color GetObjectColor(LevelObjectType type)
        {
            return type switch
            {
                LevelObjectType.Deck => new Color(0.3f, 0.7f, 1f),
                LevelObjectType.PickUper => new Color(1f, 0.45f, 0.35f),
                LevelObjectType.CounterMachine => new Color(0.7f, 0.45f, 1f),
                LevelObjectType.ItemSump => new Color(0.35f, 0.9f, 0.55f),
                LevelObjectType.Receiver => new Color(1f, 0.9f, 0.35f),
                _ => Color.gray
            };
        }

        private static string GetObjectLabel(LevelObjectType type)
        {
            return type switch
            {
                LevelObjectType.CounterMachine => "CountingMachine",
                _ => type.ToString()
            };
        }

        private static void DrawRectOutline(Rect rect, Color color, float thickness)
        {
            EditorGUI.DrawRect(new Rect(rect.xMin, rect.yMin, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.xMin, rect.yMax - thickness, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.xMin, rect.yMin, thickness, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - thickness, rect.yMin, thickness, rect.height), color);
        }

        private void HandleInput(LevelConfig config, Rect rect)
        {
            Event current = Event.current;

            if (!rect.Contains(current.mousePosition))
                return;

            if (current.type == EventType.MouseDown && current.button == 0)
            {
                HandleMouseDown(config, rect, current.mousePosition);
                current.Use();
            }

            if (current.type == EventType.MouseDrag && current.button == 0 && _tool == ToolMode.Move)
            {
                MoveSelection(config, CanvasToWorld(current.mousePosition, rect, config));
                current.Use();
            }

            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Delete)
            {
                DeleteSelection(config);
                current.Use();
            }
        }

        private void HandleMouseDown(LevelConfig config, Rect rect, Vector2 mousePosition)
        {
            Vector2 worldPosition = CanvasToWorld(mousePosition, rect, config);

            switch (_tool)
            {
                case ToolMode.AddBezierPoint:
                    Record(config, "Add Conveyor Point");
                    config.AddConveyorPoint(worldPosition);
                    SetSelection(SelectionType.ConveyorPoint, config.ConveyorMapPoints.Count - 1);
                    break;

                case ToolMode.AddDeck:
                    Record(config, "Add Deck");
                    config.AddDeck(worldPosition);
                    SetSelection(SelectionType.Deck, config.DeckMapPlacements.Count - 1);
                    break;

                case ToolMode.AddPickUper:
                    Record(config, "Add PickUper");
                    config.AddPickUper(worldPosition);
                    SetSelection(SelectionType.PickUper, config.PickUperMapPlacements.Count - 1);
                    break;

                case ToolMode.PlaceCountingMachine:
                    Record(config, "Place Counting Machine");
                    config.SetCountingMachinePosition(worldPosition);
                    SetSelection(SelectionType.CountingMachine);
                    break;

                case ToolMode.PlaceItemSump:
                    Record(config, "Place Item Sump");
                    config.SetItemSumpPosition(worldPosition);
                    SetSelection(SelectionType.ItemSump);
                    break;

                case ToolMode.PlaceReceiver:
                    Record(config, "Place Receiver");
                    config.SetReceiverPosition(worldPosition);
                    SetSelection(SelectionType.Receiver);
                    break;

                case ToolMode.Move:
                    SelectNearest(config, rect, mousePosition);
                    break;

                case ToolMode.Delete:
                    DeleteNearest(config, rect, mousePosition);
                    break;
            }
        }

        private void MoveSelection(LevelConfig config, Vector2 worldPosition)
        {
            if (_selectionType == SelectionType.None)
                return;

            Record(config, "Move Level Item");

            switch (_selectionType)
            {
                case SelectionType.ConveyorPoint:
                    config.SetConveyorPointPosition(_selectedIndex, worldPosition);
                    break;

                case SelectionType.Deck:
                    config.SetDeckPosition(_selectedIndex, worldPosition);
                    break;

                case SelectionType.PickUper:
                    config.SetPickUperPosition(_selectedIndex, worldPosition);
                    break;

                case SelectionType.ItemSump:
                    config.SetItemSumpPosition(worldPosition);
                    break;

                case SelectionType.CountingMachine:
                    config.SetCountingMachinePosition(worldPosition);
                    break;

                case SelectionType.Receiver:
                    config.SetReceiverPosition(worldPosition);
                    break;
            }
        }

        private void SelectNearest(LevelConfig config, Rect rect, Vector2 mousePosition)
        {
            FindNearest(config, rect, mousePosition, out SelectionType type, out int index);
            SetSelection(type, index);
        }

        private void DeleteNearest(LevelConfig config, Rect rect, Vector2 mousePosition)
        {
            FindNearest(config, rect, mousePosition, out SelectionType type, out int index);

            if (type == SelectionType.None)
                return;

            if (CanDelete(type) == false)
            {
                ClearSelection();
                return;
            }

            Record(config, "Delete Level Item");
            Delete(config, type, index);
            ClearSelection();
        }

        private void DeleteSelection(LevelConfig config)
        {
            if (_selectionType == SelectionType.None)
                return;

            if (CanDelete(_selectionType) == false)
            {
                ClearSelection();
                return;
            }

            Record(config, "Delete Level Item");
            Delete(config, _selectionType, _selectedIndex);
            ClearSelection();
        }

        private static bool CanDelete(SelectionType type)
        {
            return type == SelectionType.ConveyorPoint ||
                   type == SelectionType.Deck ||
                   type == SelectionType.PickUper;
        }

        private void Delete(LevelConfig config, SelectionType type, int index)
        {
            switch (type)
            {
                case SelectionType.ConveyorPoint:
                    config.RemoveConveyorPointAt(index);
                    break;

                case SelectionType.Deck:
                    config.RemoveDeckAt(index);
                    break;

                case SelectionType.PickUper:
                    config.RemovePickUperAt(index);
                    break;
            }
        }

        private void FindNearest(
            LevelConfig config,
            Rect rect,
            Vector2 mousePosition,
            out SelectionType selectionType,
            out int index)
        {
            selectionType = SelectionType.None;
            index = -1;

            float bestDistance = float.MaxValue;

            TryFindNearestPoint(config, rect, mousePosition, ref selectionType, ref index, ref bestDistance);
            TryFindNearestDeck(config, rect, mousePosition, ref selectionType, ref index, ref bestDistance);
            TryFindNearestPickUper(config, rect, mousePosition, ref selectionType, ref index, ref bestDistance);
            TryFindNearestSingleton(config.ItemSumpMapPlacement, SelectionType.ItemSump, config, rect, mousePosition,
                ref selectionType, ref index, ref bestDistance);
            TryFindNearestSingleton(config.CountingMachineMapPlacement, SelectionType.CountingMachine, config, rect,
                mousePosition, ref selectionType, ref index, ref bestDistance);
            TryFindNearestSingleton(config.ReceiverMapPlacement, SelectionType.Receiver, config, rect, mousePosition,
                ref selectionType, ref index, ref bestDistance);
        }

        private void TryFindNearestPoint(
            LevelConfig config,
            Rect rect,
            Vector2 mousePosition,
            ref SelectionType selectionType,
            ref int index,
            ref float bestDistance)
        {
            for (int i = 0; i < config.ConveyorMapPoints.Count; i++)
            {
                float distance = Vector2.Distance(WorldToCanvas(config.ConveyorMapPoints[i], rect, config),
                    mousePosition);

                if (distance > PointPickRadius || distance >= bestDistance)
                    continue;

                bestDistance = distance;
                index = i;
                selectionType = SelectionType.ConveyorPoint;
            }
        }

        private void TryFindNearestDeck(
            LevelConfig config,
            Rect rect,
            Vector2 mousePosition,
            ref SelectionType selectionType,
            ref int index,
            ref float bestDistance)
        {
            for (int i = 0; i < config.DeckMapPlacements.Count; i++)
            {
                float distance = Vector2.Distance(WorldToCanvas(config.DeckMapPlacements[i].mapPosition, rect, config),
                    mousePosition);

                float pickRadius = GetObjectPickRadiusPixels(LevelObjectType.Deck, rect, config);

                if (distance > pickRadius || distance >= bestDistance)
                    continue;

                bestDistance = distance;
                index = i;
                selectionType = SelectionType.Deck;
            }
        }

        private void TryFindNearestPickUper(
            LevelConfig config,
            Rect rect,
            Vector2 mousePosition,
            ref SelectionType selectionType,
            ref int index,
            ref float bestDistance)
        {
            for (int i = 0; i < config.PickUperMapPlacements.Count; i++)
            {
                float distance =
                    Vector2.Distance(WorldToCanvas(config.PickUperMapPlacements[i].mapPosition, rect, config),
                        mousePosition);

                float pickRadius = GetObjectPickRadiusPixels(LevelObjectType.PickUper, rect, config);

                if (distance > pickRadius || distance >= bestDistance)
                    continue;

                bestDistance = distance;
                index = i;
                selectionType = SelectionType.PickUper;
            }
        }

        private void TryFindNearestSingleton(
            LevelPlacement placement,
            SelectionType type,
            LevelConfig config,
            Rect rect,
            Vector2 mousePosition,
            ref SelectionType selectionType,
            ref int index,
            ref float bestDistance)
        {
            if (placement == null)
                return;

            float distance = Vector2.Distance(WorldToCanvas(placement.mapPosition, rect, config), mousePosition);
            float pickRadius = GetObjectPickRadiusPixels(ToLevelObjectType(type), rect, config);

            if (distance > pickRadius || distance >= bestDistance)
                return;

            bestDistance = distance;
            index = -1;
            selectionType = type;
        }

        private float GetObjectPickRadiusPixels(LevelObjectType type, Rect rect, LevelConfig config)
        {
            if (TryGetObjectFootprint(type, out MapPrefabFootprint footprint) == false)
                return ObjectPickRadius;

            Vector2 fieldSize = GetSafeFieldSize(config);
            float pixelsPerWorldUnitX = rect.width / fieldSize.x;
            float pixelsPerWorldUnitY = rect.height / fieldSize.y;
            float maxRadius = 0f;

            for (int i = 0; i < footprint.Points.Length; i++)
            {
                Vector2 point = footprint.Points[i];
                float radius = new Vector2(
                    point.x * pixelsPerWorldUnitX,
                    point.y * pixelsPerWorldUnitY).magnitude;
                maxRadius = Mathf.Max(maxRadius, radius);
            }

            return Mathf.Max(ObjectPickRadius, maxRadius);
        }

        private static LevelObjectType ToLevelObjectType(SelectionType type)
        {
            return type switch
            {
                SelectionType.ItemSump => LevelObjectType.ItemSump,
                SelectionType.CountingMachine => LevelObjectType.CounterMachine,
                SelectionType.Receiver => LevelObjectType.Receiver,
                SelectionType.Deck => LevelObjectType.Deck,
                SelectionType.PickUper => LevelObjectType.PickUper,
                _ => LevelObjectType.Deck
            };
        }

        private void SetSelection(SelectionType type, int index = -1)
        {
            _selectionType = type;
            _selectedIndex = index;
        }

        private void ClearSelection()
        {
            _selectionType = SelectionType.None;
            _selectedIndex = -1;
        }

        private void Record(LevelConfig config, string actionName)
        {
            Undo.RecordObject(config, actionName);
            EditorUtility.SetDirty(config);
        }

        private void DrawSelectedInspector()
        {
            if (_selectionType == SelectionType.None)
                return;

            if (_selectionType == SelectionType.ConveyorPoint)
                return;

            if (TryGetSelectedProperty(out SerializedProperty selected) == false)
                return;

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Selected Object", EditorStyles.boldLabel);

            SerializedProperty position = selected.FindPropertyRelative(nameof(LevelPlacement.mapPosition));
            SerializedProperty rotation = selected.FindPropertyRelative(nameof(LevelPlacement.rotationY));

            EditorGUILayout.PropertyField(position, new GUIContent("Map Position"));
            EditorGUILayout.PropertyField(rotation, new GUIContent("Y Rotation"));

            DrawObjectSpecificFields(selected, _selectionType);

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Rotate 90°"))
                rotation.floatValue = Mathf.Repeat(rotation.floatValue + 90f, 360f);

            if (CanDelete(_selectionType) && GUILayout.Button("Delete Selected Object"))
            {
                DeleteSelectedSerializedObject();
                ClearSelection();
            }

            EditorGUILayout.EndHorizontal();

            if (CanDelete(_selectionType) == false)
                EditorGUILayout.HelpBox(
                    "This object is unique and cannot be deleted. Use Place tool or Move tool to reposition it.",
                    MessageType.Info);
        }

        private bool TryGetSelectedProperty(out SerializedProperty selected)
        {
            selected = null;

            switch (_selectionType)
            {
                case SelectionType.Deck:
                {
                    SerializedProperty decks = serializedObject.FindProperty(DecksProperty);

                    if (decks == null || _selectedIndex < 0 || _selectedIndex >= decks.arraySize)
                        return false;

                    selected = decks.GetArrayElementAtIndex(_selectedIndex);
                    return true;
                }

                case SelectionType.PickUper:
                {
                    SerializedProperty pickUpers = serializedObject.FindProperty(PickUpersProperty);

                    if (pickUpers == null || _selectedIndex < 0 || _selectedIndex >= pickUpers.arraySize)
                        return false;

                    selected = pickUpers.GetArrayElementAtIndex(_selectedIndex);
                    return true;
                }

                case SelectionType.ItemSump:
                    selected = serializedObject.FindProperty(ItemSumpProperty);
                    return selected != null;

                case SelectionType.CountingMachine:
                    selected = serializedObject.FindProperty(CountingMachineProperty);
                    return selected != null;

                case SelectionType.Receiver:
                    selected = serializedObject.FindProperty(ReceiverProperty);
                    return selected != null;

                default:
                    return false;
            }
        }

        private void DeleteSelectedSerializedObject()
        {
            switch (_selectionType)
            {
                case SelectionType.Deck:
                {
                    SerializedProperty decks = serializedObject.FindProperty(DecksProperty);
                    decks.DeleteArrayElementAtIndex(_selectedIndex);
                    break;
                }

                case SelectionType.PickUper:
                {
                    SerializedProperty pickUpers = serializedObject.FindProperty(PickUpersProperty);
                    pickUpers.DeleteArrayElementAtIndex(_selectedIndex);
                    break;
                }
            }
        }

        private void DrawRawData()
        {
            DrawProperty(ConveyorPointsProperty, true);
            DrawProperty(DecksProperty, true);
            DrawProperty(PickUpersProperty, true);
            DrawProperty(ItemSumpProperty, true);
            DrawProperty(CountingMachineProperty, true);
            DrawProperty(ReceiverProperty, true);
        }

        private void DrawObjectSpecificFields(SerializedProperty element, SelectionType type)
        {
            if (type == SelectionType.PickUper)
            {
                EditorGUILayout.PropertyField(
                    element.FindPropertyRelative(nameof(PickUperLevelObject.itemQueue)),
                    new GUIContent("Item Queue"),
                    true);
            }

            if (type == SelectionType.Deck)
            {
                EditorGUILayout.PropertyField(
                    element.FindPropertyRelative(nameof(DeckLevelObject.deckData)),
                    new GUIContent("Deck Data"),
                    true);
            }
        }

        private void DrawProperty(string propertyName, bool includeChildren = false)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);

            if (property == null)
            {
                EditorGUILayout.HelpBox($"Serialized property '{propertyName}' not found in LevelConfig.",
                    MessageType.Error);
                return;
            }

            EditorGUILayout.PropertyField(property, includeChildren);
        }

        private Vector2 WorldToCanvas(Vector2 world, Rect rect, LevelConfig config)
        {
            Vector2 fieldSize = GetSafeFieldSize(config);

            Vector2 normalized = new(
                world.x / fieldSize.x + 0.5f,
                world.y / fieldSize.y + 0.5f);

            float x = rect.x + normalized.x * rect.width;
            float y = rect.yMax - normalized.y * rect.height;

            return new Vector2(x, y);
        }

        private Vector2 CanvasToWorld(Vector2 canvas, Rect rect, LevelConfig config)
        {
            Vector2 fieldSize = GetSafeFieldSize(config);

            Vector2 halfSize = fieldSize * 0.5f;
            float x = (Mathf.InverseLerp(rect.x, rect.xMax, canvas.x) - 0.5f) * fieldSize.x;
            float y = (Mathf.InverseLerp(rect.yMax, rect.y, canvas.y) - 0.5f) * fieldSize.y;

            return new Vector2(
                Mathf.Clamp(x, -halfSize.x, halfSize.x),
                Mathf.Clamp(y, -halfSize.y, halfSize.y));
        }

        private Vector2 GetSafeFieldSize(LevelConfig config)
        {
            return new Vector2(
                Mathf.Max(0.01f, config.FieldSize.x),
                Mathf.Max(0.01f, config.FieldSize.y));
        }
    }
}