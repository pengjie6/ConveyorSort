// Converts world-space renderer bounds into screen-space and Canvas-space rectangles.

using System.Collections.Generic;
using UnityEngine;

namespace ConveyorSort
{
    public static class ScreenBoundsUtility
    {
        public static bool TryGetScreenRect(Camera camera, Component root, out Rect screenRect)
        {
            screenRect = default;
            if (!camera || !root)
                return false;

            return TryGetScreenRect(camera, root.GetComponentsInChildren<Renderer>(false), out screenRect);
        }

        public static bool TryGetScreenRect(Camera camera, IEnumerable<Renderer> renderers, out Rect screenRect)
        {
            screenRect = default;
            if (!camera || renderers == null)
                return false;

            bool hasPoint = false;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

            foreach (var renderer in renderers)
            {
                if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    continue;

                Bounds bounds = renderer.bounds;
                Vector3 center = bounds.center;
                Vector3 extents = bounds.extents;

                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 worldPoint = center + Vector3.Scale(extents, new Vector3(x, y, z));
                    Vector3 screenPoint = camera.WorldToScreenPoint(worldPoint);

                    if (screenPoint.z <= 0f)
                        continue;

                    var point = new Vector2(screenPoint.x, screenPoint.y);
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                    hasPoint = true;
                }
            }

            if (!hasPoint)
                return false;

            screenRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return screenRect.width > 0f && screenRect.height > 0f;
        }

        public static bool TryScreenRectToCanvasRect(
            Rect screenRect,
            RectTransform canvasRoot,
            Camera uiCamera,
            out Rect canvasRect)
        {
            canvasRect = default;
            if (!canvasRoot)
                return false;

            Vector2[] screenCorners =
            {
                new Vector2(screenRect.xMin, screenRect.yMin),
                new Vector2(screenRect.xMin, screenRect.yMax),
                new Vector2(screenRect.xMax, screenRect.yMin),
                new Vector2(screenRect.xMax, screenRect.yMax)
            };

            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

            for (int i = 0; i < screenCorners.Length; i++)
            {
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        canvasRoot, screenCorners[i], uiCamera, out var localPoint))
                    return false;

                min = Vector2.Min(min, localPoint);
                max = Vector2.Max(max, localPoint);
            }

            canvasRect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return true;
        }
    }
}
