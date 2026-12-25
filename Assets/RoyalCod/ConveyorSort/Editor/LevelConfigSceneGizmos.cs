#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ConveyorSort
{
    [InitializeOnLoad]
    internal static class LevelConfigSceneGizmos
    {
        private const int ConveyorSegmentsPerCurve = 20;
        private const float ConveyorY = 0.03f;

        private static readonly Color DeckColor = new(0.30f, 0.70f, 1.00f, 1f);
        private static readonly Color PickUperColor = new(1.00f, 0.45f, 0.35f, 1f);
        private static readonly Color CounterColor = new(0.70f, 0.45f, 1.00f, 1f);
        private static readonly Color SumpColor = new(0.35f, 0.90f, 0.55f, 1f);
        private static readonly Color ReceiverColor = new(1.00f, 0.90f, 0.35f, 1f);
        private static readonly Color ConveyorColor = new(1.00f, 0.90f, 0.10f, 1f);

        private static readonly List<Vector2> ConveyorPath = new(256);
        private static Vector3[] _worldPoints = System.Array.Empty<Vector3>();


        static LevelConfigSceneGizmos()
        {
            SceneView.duringSceneGui += OnSceneGui;
            EditorApplication.projectChanged += OnProjectChanged;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        }

        private static void OnBeforeAssemblyReload()
        {
            SceneView.duringSceneGui -= OnSceneGui;
            EditorApplication.projectChanged -= OnProjectChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;

        }

        private static void OnProjectChanged()
        {
            SceneView.RepaintAll();
        }

        // Scene View:
        // Preserve the convenient workflow where simply selecting a LevelConfig
        // asset in Project shows its complete layout without a scene component.
        private static void OnSceneGui(SceneView sceneView)
        {
            if (Selection.activeObject is not LevelConfig config)
                return;

            if (config.ItemSetConfig == null)
                return;

            CompareFunction oldZTest = Handles.zTest;
            Color oldColor = Handles.color;

            Handles.zTest = CompareFunction.Always;

            DrawConveyorHandles(config);
            DrawObjectHandles(config);

            Handles.color = oldColor;
            Handles.zTest = oldZTest;
        }

        // Game View:
        // Game View's Gizmos toggle renders Unity's real Gizmo pipeline, not
        // SceneView.duringSceneGui. A lightweight LevelConfigGizmoHost provides
        // a scene object for that pipeline.
        private static void DrawObjectHandles(LevelConfig config)
        {
            for (int i = 0; i < config.DeckMapPlacements.Count; i++)
            {
                DrawPlacementHandles(
                    config.DeckMapPlacements[i],
                    config.ItemSetConfig.DeckBodyPrefab,
                    DeckColor);
            }

            GameObject pickUperPrefab = config.ItemSetConfig.PickUperPrefab
                ? config.ItemSetConfig.PickUperPrefab.gameObject
                : null;

            for (int i = 0; i < config.PickUperMapPlacements.Count; i++)
            {
                DrawPlacementHandles(
                    config.PickUperMapPlacements[i],
                    pickUperPrefab,
                    PickUperColor);
            }

            DrawPlacementHandles(
                config.ItemSumpMapPlacement,
                config.ItemSetConfig.ItemSumpPrefab
                    ? config.ItemSetConfig.ItemSumpPrefab.gameObject
                    : null,
                SumpColor);

            DrawPlacementHandles(
                config.CountingMachineMapPlacement,
                config.ItemSetConfig.CountingMachinePrefab
                    ? config.ItemSetConfig.CountingMachinePrefab.gameObject
                    : null,
                CounterColor);

            DrawPlacementHandles(
                config.ReceiverMapPlacement,
                config.ItemSetConfig.ReceiverPrefab
                    ? config.ItemSetConfig.ReceiverPrefab.gameObject
                    : null,
                ReceiverColor);
        }

        private static void DrawPlacementHandles(
            LevelPlacement placement,
            GameObject prefab,
            Color color)
        {
            if (!TryBuildPlacementWorldPoints(
                    placement,
                    prefab,
                    0f,
                    out int count))
            {
                return;
            }

            Color fill = color;
            fill.a = 0.14f;
            Handles.color = fill;
            Handles.DrawAAConvexPolygon(_worldPoints);

            Color outline = color;
            outline.a = 1f;
            Handles.color = outline;

            for (int i = 0; i < count; i++)
            {
                Handles.DrawAAPolyLine(
                    2.5f,
                    _worldPoints[i],
                    _worldPoints[(i + 1) % count]);
            }

            DrawForwardDirectionHandles(placement, color);
        }

        private static bool TryBuildPlacementWorldPoints(
            LevelPlacement placement,
            GameObject prefab,
            float y,
            out int count)
        {
            count = 0;

            if (placement == null ||
                prefab == null ||
                !MapPrefabFootprintCache.TryGet(
                    prefab,
                    out MapPrefabFootprint footprint) ||
                footprint.Points == null ||
                footprint.Points.Length < 3)
            {
                return false;
            }

            count = footprint.Points.Length;
            EnsureWorldPointBuffer(count);

            float yaw = placement.rotationY * Mathf.Deg2Rad;
            float cos = Mathf.Cos(yaw);
            float sin = Mathf.Sin(yaw);

            for (int i = 0; i < count; i++)
            {
                Vector2 local = footprint.Points[i];

                float rotatedX = local.x * cos + local.y * sin;
                float rotatedZ = -local.x * sin + local.y * cos;

                _worldPoints[i] = new Vector3(
                    placement.mapPosition.x + rotatedX,
                    y,
                    placement.mapPosition.y + rotatedZ);
            }

            return true;
        }

        private static void EnsureWorldPointBuffer(int pointCount)
        {
            if (_worldPoints.Length != pointCount)
                _worldPoints = new Vector3[pointCount];
        }

        private static void DrawForwardDirectionHandles(
            LevelPlacement placement,
            Color color)
        {
            Vector3 center = GetPlacementWorldPosition(placement, 0f);
            Vector3 direction = GetForward(placement.rotationY);

            float length = HandleUtility.GetHandleSize(center) * 0.45f;

            color.a = 1f;
            Handles.color = color;
            Handles.DrawAAPolyLine(
                2f,
                center,
                center + direction * length);
        }

        private static Vector3 GetForward(float yawDegrees)
        {
            float yaw = yawDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        }

        private static Vector3 GetPlacementWorldPosition(
            LevelPlacement placement,
            float y)
        {
            return new Vector3(
                placement.mapPosition.x,
                y,
                placement.mapPosition.y);
        }

        private static void DrawConveyorHandles(LevelConfig config)
        {
            if (!TryBuildConveyorPath(config, out float halfWidth))
                return;

            Color fill = ConveyorColor;
            fill.a = 0.12f;
            Handles.color = fill;

            for (int i = 0; i < ConveyorPath.Count - 1; i++)
            {
                GetConveyorSegmentOffsets(
                    i,
                    halfWidth,
                    out Vector2 leftA,
                    out Vector2 rightA,
                    out Vector2 leftB,
                    out Vector2 rightB);

                Handles.DrawAAConvexPolygon(
                    ToWorld(leftA, ConveyorY),
                    ToWorld(leftB, ConveyorY),
                    ToWorld(rightB, ConveyorY),
                    ToWorld(rightA, ConveyorY));
            }

            Handles.color = ConveyorColor;

            for (int i = 0; i < ConveyorPath.Count - 1; i++)
            {
                Vector2 leftA =
                    ConveyorPath[i] + GetConveyorNormal(i) * halfWidth;
                Vector2 leftB =
                    ConveyorPath[i + 1] + GetConveyorNormal(i + 1) * halfWidth;

                Vector2 rightA =
                    ConveyorPath[i] - GetConveyorNormal(i) * halfWidth;
                Vector2 rightB =
                    ConveyorPath[i + 1] - GetConveyorNormal(i + 1) * halfWidth;

                Handles.DrawAAPolyLine(
                    2f,
                    ToWorld(leftA, ConveyorY),
                    ToWorld(leftB, ConveyorY));

                Handles.DrawAAPolyLine(
                    2f,
                    ToWorld(rightA, ConveyorY),
                    ToWorld(rightB, ConveyorY));
            }

            DrawConveyorDirectionHandles();
        }

        private static bool TryBuildConveyorPath(
            LevelConfig config,
            out float halfWidth)
        {
            ConveyorPath.Clear();
            halfWidth = 0f;

            if (config == null ||
                config.ConveyorConfig == null ||
                config.ConveyorMapPoints == null ||
                config.ConveyorMapPoints.Count < 2)
            {
                return false;
            }

            IReadOnlyList<Vector2> points = config.ConveyorMapPoints;

            // Use the same editor approximation as LevelConfigEditor so the
            // Scene gizmo matches the Level Map preview.
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector2 p0 = GetClampedPoint(points, i - 1);
                Vector2 p1 = GetClampedPoint(points, i);
                Vector2 p2 = GetClampedPoint(points, i + 1);
                Vector2 p3 = GetClampedPoint(points, i + 2);

                for (int segment = 0;
                     segment < ConveyorSegmentsPerCurve;
                     segment++)
                {
                    float t =
                        segment / (float)ConveyorSegmentsPerCurve;

                    ConveyorPath.Add(
                        CatmullRom(p0, p1, p2, p3, t));
                }
            }

            ConveyorPath.Add(points[^1]);

            halfWidth =
                Mathf.Max(0.01f, config.ConveyorConfig.Width) * 0.5f;

            return ConveyorPath.Count >= 2;
        }

        private static void DrawConveyorDirectionHandles()
        {
            const float spacing = 2f;
            const float arrowLength = 0.55f;
            const float arrowHalfWidth = 0.22f;

            float nextDistance = spacing * 0.5f;
            float travelled = 0f;

            for (int i = 0; i < ConveyorPath.Count - 1; i++)
            {
                Vector2 start = ConveyorPath[i];
                Vector2 end = ConveyorPath[i + 1];
                Vector2 segment = end - start;
                float length = segment.magnitude;

                if (length < 0.0001f)
                    continue;

                Vector2 direction = segment / length;
                Vector2 normal = new(-direction.y, direction.x);

                while (travelled + length >= nextDistance)
                {
                    float localDistance =
                        nextDistance - travelled;

                    Vector2 center =
                        start + direction * localDistance;

                    Vector2 tip =
                        center + direction * (arrowLength * 0.5f);

                    Vector2 tail =
                        center - direction * (arrowLength * 0.5f);

                    Handles.DrawAAConvexPolygon(
                        ToWorld(tip, ConveyorY + 0.005f),
                        ToWorld(
                            tail + normal * arrowHalfWidth,
                            ConveyorY + 0.005f),
                        ToWorld(
                            tail - normal * arrowHalfWidth,
                            ConveyorY + 0.005f));

                    nextDistance += spacing;
                }

                travelled += length;
            }
        }

        private static void GetConveyorSegmentOffsets(
            int index,
            float halfWidth,
            out Vector2 leftA,
            out Vector2 rightA,
            out Vector2 leftB,
            out Vector2 rightB)
        {
            Vector2 normalA = GetConveyorNormal(index);
            Vector2 normalB = GetConveyorNormal(index + 1);

            leftA = ConveyorPath[index] + normalA * halfWidth;
            rightA = ConveyorPath[index] - normalA * halfWidth;
            leftB = ConveyorPath[index + 1] + normalB * halfWidth;
            rightB = ConveyorPath[index + 1] - normalB * halfWidth;
        }

        private static Vector2 GetConveyorNormal(int index)
        {
            Vector2 direction;

            if (index <= 0)
            {
                direction =
                    ConveyorPath[1] - ConveyorPath[0];
            }
            else if (index >= ConveyorPath.Count - 1)
            {
                direction =
                    ConveyorPath[^1] - ConveyorPath[^2];
            }
            else
            {
                direction =
                    ConveyorPath[index + 1] -
                    ConveyorPath[index - 1];
            }

            if (direction.sqrMagnitude < 0.0001f)
                return Vector2.up;

            direction.Normalize();
            return new Vector2(-direction.y, direction.x);
        }

        private static Vector2 GetClampedPoint(
            IReadOnlyList<Vector2> points,
            int index)
        {
            return points[
                Mathf.Clamp(index, 0, points.Count - 1)];
        }

        private static Vector2 CatmullRom(
            Vector2 p0,
            Vector2 p1,
            Vector2 p2,
            Vector2 p3,
            float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;

            return 0.5f * (
                2f * p1 +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static Vector3 ToWorld(Vector2 point, float y)
        {
            return new Vector3(point.x, y, point.y);
        }

    }
}
#endif