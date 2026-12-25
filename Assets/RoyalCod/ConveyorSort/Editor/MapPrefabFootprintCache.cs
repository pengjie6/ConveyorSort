#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ConveyorSort
{
    internal readonly struct MapPrefabFootprint
    {
        public readonly Vector2[] Points;

        public MapPrefabFootprint(Vector2[] points)
        {
            Points = points;
        }
    }

    internal static class MapPrefabFootprintCache
    {
        private const int DirectionCount = 32;
        private const int HeightSampleCount = 3;
        private const float SliceHalfThicknessNormalized = 0.12f;
        private const float MinimumRadius = 0.05f;
        private const float Epsilon = 0.0001f;

        private sealed class CacheEntry
        {
            public bool HasFootprint;
            public MapPrefabFootprint Footprint;
        }

        private static readonly Dictionary<string, CacheEntry> Cache = new();

        private static readonly List<Vector3> AllVertices = new(4096);
        private static readonly List<Vector3> MeshVertexBuffer = new(4096);
        private static readonly List<Vector2> SlicePoints = new(1024);
        private static readonly List<Vector2> UniquePoints = new(1024);
        private static readonly List<Vector2> Hull = new(1024);

        private static readonly Vector2[] Directions = BuildDirections();

        static MapPrefabFootprintCache()
        {
            EditorApplication.projectChanged += Clear;
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
        }

        public static bool TryGet(GameObject prefab, out MapPrefabFootprint footprint)
        {
            footprint = default;

            if (prefab == null)
                return false;

            string cacheKey = null;

            if (TryGetStableAssetKey(prefab, out cacheKey) &&
                Cache.TryGetValue(cacheKey, out CacheEntry cached))
            {
                footprint = cached.Footprint;
                return cached.HasFootprint;
            }

            CacheEntry entry = CalculateFootprint(prefab);

            if (!string.IsNullOrEmpty(cacheKey))
                Cache[cacheKey] = entry;

            footprint = entry.Footprint;
            return entry.HasFootprint;
        }

        public static void Clear()
        {
            Cache.Clear();
            AllVertices.Clear();
            MeshVertexBuffer.Clear();
            SlicePoints.Clear();
            UniquePoints.Clear();
            Hull.Clear();
        }

        private static Vector2[] BuildDirections()
        {
            var result = new Vector2[DirectionCount];

            for (int i = 0; i < DirectionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / DirectionCount;
                result[i] = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            }

            return result;
        }

        private static bool TryGetStableAssetKey(GameObject prefab, out string key)
        {
            key = null;

            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                    prefab,
                    out string guid,
                    out long localFileId))
            {
                return false;
            }

            if (string.IsNullOrEmpty(guid))
                return false;

            key = $"{guid}:{localFileId}";
            return true;
        }

        private static CacheEntry CalculateFootprint(GameObject prefab)
        {
            CollectVertices(prefab);

            if (AllVertices.Count == 0)
            {
                return new CacheEntry
                {
                    HasFootprint = false,
                    Footprint = default
                };
            }

            float minY = float.PositiveInfinity;
            float maxY = float.NegativeInfinity;

            for (int i = 0; i < AllVertices.Count; i++)
            {
                minY = Mathf.Min(minY, AllVertices[i].y);
                maxY = Mathf.Max(maxY, AllVertices[i].y);
            }

            float height = Mathf.Max(Epsilon, maxY - minY);
            float sliceHalfThickness =
                Mathf.Max(0.01f, height * SliceHalfThicknessNormalized);

            float[] sampleHeights =
            {
                Mathf.Lerp(minY, maxY, 0.12f),
                Mathf.Lerp(minY, maxY, 0.50f),
                Mathf.Lerp(minY, maxY, 0.88f)
            };

            float[] maxRayDistances = new float[DirectionCount];

            for (int sample = 0; sample < HeightSampleCount; sample++)
            {
                BuildSlicePoints(sampleHeights[sample], sliceHalfThickness);

                if (SlicePoints.Count < 3)
                    continue;

                BuildConvexHull(SlicePoints, Hull);

                if (Hull.Count < 3)
                    continue;

                for (int directionIndex = 0;
                     directionIndex < DirectionCount;
                     directionIndex++)
                {
                    if (TryGetRayHullDistance(
                            Directions[directionIndex],
                            Hull,
                            out float distance))
                    {
                        maxRayDistances[directionIndex] =
                            Mathf.Max(maxRayDistances[directionIndex], distance);
                    }
                }
            }

            bool hasAnyDistance = false;

            for (int i = 0; i < maxRayDistances.Length; i++)
            {
                if (maxRayDistances[i] > Epsilon)
                {
                    hasAnyDistance = true;
                    break;
                }
            }

            if (!hasAnyDistance)
            {
                SlicePoints.Clear();

                for (int i = 0; i < AllVertices.Count; i++)
                {
                    Vector3 point = AllVertices[i];
                    SlicePoints.Add(new Vector2(point.x, point.z));
                }

                BuildConvexHull(SlicePoints, Hull);

                for (int directionIndex = 0;
                     directionIndex < DirectionCount;
                     directionIndex++)
                {
                    if (TryGetRayHullDistance(
                            Directions[directionIndex],
                            Hull,
                            out float distance))
                    {
                        maxRayDistances[directionIndex] = distance;
                    }
                }
            }

            // Do not rebuild the outline from radial samples. That approach turns long
            // rectangles into diamond-like shapes because every point is forced onto a
            // ray starting at the prefab origin. The convex hull already contains the
            // actual projected silhouette, so return its vertices directly.
            SlicePoints.Clear();

            for (int i = 0; i < AllVertices.Count; i++)
            {
                Vector3 point = AllVertices[i];
                SlicePoints.Add(new Vector2(point.x, point.z));
            }

            BuildConvexHull(SlicePoints, Hull);

            if (Hull.Count >= 3)
            {
                Vector2[] points = Hull.ToArray();

                return new CacheEntry
                {
                    HasFootprint = true,
                    Footprint = new MapPrefabFootprint(points)
                };
            }

            Vector2[] fallbackPoints = new Vector2[DirectionCount];

            for (int i = 0; i < DirectionCount; i++)
            {
                float distance =
                    Mathf.Max(MinimumRadius, maxRayDistances[i]);

                fallbackPoints[i] = Directions[i] * distance;
            }

            return new CacheEntry
            {
                HasFootprint = true,
                Footprint = new MapPrefabFootprint(fallbackPoints)
            };
        }

        private static void CollectVertices(GameObject prefab)
        {
            AllVertices.Clear();

            Transform root = prefab.transform;
            Matrix4x4 worldToRoot = root.worldToLocalMatrix;
            Vector3 rootScale = root.localScale;

            MeshFilter[] meshFilters =
                prefab.GetComponentsInChildren<MeshFilter>(true);

            foreach (MeshFilter meshFilter in meshFilters)
            {
                if (meshFilter == null || meshFilter.sharedMesh == null)
                    continue;

                AddMeshVertices(
                    meshFilter.sharedMesh,
                    meshFilter.transform,
                    worldToRoot,
                    rootScale);
            }

            SkinnedMeshRenderer[] skinnedRenderers =
                prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            foreach (SkinnedMeshRenderer skinnedRenderer in skinnedRenderers)
            {
                if (skinnedRenderer == null ||
                    skinnedRenderer.sharedMesh == null)
                {
                    continue;
                }

                AddMeshVertices(
                    skinnedRenderer.sharedMesh,
                    skinnedRenderer.transform,
                    worldToRoot,
                    rootScale);
            }

            if (AllVertices.Count == 0)
                AddRendererBounds(prefab, worldToRoot, rootScale);
        }

        private static void AddMeshVertices(
            Mesh mesh,
            Transform meshTransform,
            Matrix4x4 worldToRoot,
            Vector3 rootScale)
        {
            Matrix4x4 meshToRoot =
                worldToRoot * meshTransform.localToWorldMatrix;

            MeshVertexBuffer.Clear();

            try
            {
                mesh.GetVertices(MeshVertexBuffer);
            }
            catch (Exception)
            {
                return;
            }

            for (int i = 0; i < MeshVertexBuffer.Count; i++)
            {
                Vector3 rootLocal =
                    meshToRoot.MultiplyPoint3x4(MeshVertexBuffer[i]);

                rootLocal = Vector3.Scale(rootLocal, rootScale);
                AllVertices.Add(rootLocal);
            }
        }

        private static void AddRendererBounds(
            GameObject prefab,
            Matrix4x4 worldToRoot,
            Vector3 rootScale)
        {
            Renderer[] renderers =
                prefab.GetComponentsInChildren<Renderer>(true);

            foreach (Renderer renderer in renderers)
            {
                if (renderer == null)
                    continue;

                Matrix4x4 rendererToRoot =
                    worldToRoot * renderer.transform.localToWorldMatrix;

                Bounds bounds = renderer.localBounds;
                Vector3 min = bounds.min;
                Vector3 max = bounds.max;

                AddBoundsPoint(rendererToRoot, rootScale, new Vector3(min.x, min.y, min.z));
                AddBoundsPoint(rendererToRoot, rootScale, new Vector3(min.x, min.y, max.z));
                AddBoundsPoint(rendererToRoot, rootScale, new Vector3(min.x, max.y, min.z));
                AddBoundsPoint(rendererToRoot, rootScale, new Vector3(min.x, max.y, max.z));
                AddBoundsPoint(rendererToRoot, rootScale, new Vector3(max.x, min.y, min.z));
                AddBoundsPoint(rendererToRoot, rootScale, new Vector3(max.x, min.y, max.z));
                AddBoundsPoint(rendererToRoot, rootScale, new Vector3(max.x, max.y, min.z));
                AddBoundsPoint(rendererToRoot, rootScale, new Vector3(max.x, max.y, max.z));
            }
        }

        private static void AddBoundsPoint(
            Matrix4x4 rendererToRoot,
            Vector3 rootScale,
            Vector3 localPoint)
        {
            Vector3 rootLocal =
                rendererToRoot.MultiplyPoint3x4(localPoint);

            rootLocal = Vector3.Scale(rootLocal, rootScale);
            AllVertices.Add(rootLocal);
        }

        private static void BuildSlicePoints(
            float targetY,
            float sliceHalfThickness)
        {
            SlicePoints.Clear();

            for (int i = 0; i < AllVertices.Count; i++)
            {
                Vector3 point = AllVertices[i];

                if (Mathf.Abs(point.y - targetY) <= sliceHalfThickness)
                    SlicePoints.Add(new Vector2(point.x, point.z));
            }

            if (SlicePoints.Count >= 3)
                return;

            SlicePoints.Clear();

            float nearestDistance = float.PositiveInfinity;

            for (int i = 0; i < AllVertices.Count; i++)
            {
                nearestDistance = Mathf.Min(
                    nearestDistance,
                    Mathf.Abs(AllVertices[i].y - targetY));
            }

            for (int i = 0; i < AllVertices.Count; i++)
            {
                Vector3 point = AllVertices[i];
                float distance = Mathf.Abs(point.y - targetY);

                if (Mathf.Abs(distance - nearestDistance) <= Epsilon)
                    SlicePoints.Add(new Vector2(point.x, point.z));
            }
        }

        private static void BuildConvexHull(
            List<Vector2> source,
            List<Vector2> result)
        {
            result.Clear();
            UniquePoints.Clear();

            if (source.Count == 0)
                return;

            source.Sort(ComparePoints);

            for (int i = 0; i < source.Count; i++)
            {
                Vector2 point = source[i];

                if (UniquePoints.Count == 0 ||
                    Vector2.SqrMagnitude(
                        point - UniquePoints[^1]) > Epsilon * Epsilon)
                {
                    UniquePoints.Add(point);
                }
            }

            if (UniquePoints.Count <= 2)
            {
                result.AddRange(UniquePoints);
                return;
            }

            for (int i = 0; i < UniquePoints.Count; i++)
            {
                Vector2 point = UniquePoints[i];

                while (result.Count >= 2 &&
                       Cross(result[^2], result[^1], point) <= Epsilon)
                {
                    result.RemoveAt(result.Count - 1);
                }

                result.Add(point);
            }

            int lowerCount = result.Count;

            for (int i = UniquePoints.Count - 2; i >= 0; i--)
            {
                Vector2 point = UniquePoints[i];

                while (result.Count > lowerCount &&
                       Cross(result[^2], result[^1], point) <= Epsilon)
                {
                    result.RemoveAt(result.Count - 1);
                }

                result.Add(point);
            }

            if (result.Count > 1)
                result.RemoveAt(result.Count - 1);
        }

        private static bool TryGetRayHullDistance(
            Vector2 rayDirection,
            List<Vector2> hull,
            out float distance)
        {
            distance = 0f;
            bool found = false;

            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i];
                Vector2 b = hull[(i + 1) % hull.Count];
                Vector2 edge = b - a;

                float denominator = Cross(rayDirection, edge);

                if (Mathf.Abs(denominator) <= Epsilon)
                    continue;

                float t = Cross(a, edge) / denominator;
                float u = Cross(a, rayDirection) / denominator;

                if (t < -Epsilon ||
                    u < -Epsilon ||
                    u > 1f + Epsilon)
                {
                    continue;
                }

                if (!found || t > distance)
                {
                    distance = Mathf.Max(0f, t);
                    found = true;
                }
            }

            return found;
        }

        private static int ComparePoints(Vector2 a, Vector2 b)
        {
            int xComparison = a.x.CompareTo(b.x);
            return xComparison != 0
                ? xComparison
                : a.y.CompareTo(b.y);
        }

        private static float Cross(
            Vector2 origin,
            Vector2 a,
            Vector2 b)
        {
            Vector2 first = a - origin;
            Vector2 second = b - origin;

            return first.x * second.y -
                   first.y * second.x;
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }
    }
}
#endif