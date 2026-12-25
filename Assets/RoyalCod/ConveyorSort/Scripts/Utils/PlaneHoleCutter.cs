// Defines a world-space shape that cuts a configurable hole in compatible plane materials.

using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ConveyorSort
{
    [ExecuteAlways]
    public class PlaneHoleCutter : MonoBehaviour
    {
        public enum HoleShape
        {
            Circle,
            Rectangle
        }

        private static readonly List<PlaneHoleCutter> ActiveCutters = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ActiveCutters.Clear();
        }

        public static IReadOnlyList<PlaneHoleCutter> All => ActiveCutters;

        [Header("Hole")]
        public HoleShape shape = HoleShape.Circle;

        [Min(0f)]
        public float radius = 0.5f;

        public Vector2 size = Vector2.one;

        [Min(0.0001f)]
        public float softness = 0.03f;

        [Header("Offset")]
        public Vector3 worldOffset;

        [Header("Gizmos")]
        public bool drawGizmo = true;
        public Color gizmoColor = new(0f, 1f, 1f, 0.9f);

        public Vector3 WorldCenter => transform.position + worldOffset;

        private void OnEnable()
        {
            if (!ActiveCutters.Contains(this))
                ActiveCutters.Add(this);

            PlaneHoleReceiver.NotifyReceiversChanged();
        }

        private void OnDisable()
        {
            ActiveCutters.Remove(this);
            PlaneHoleReceiver.NotifyReceiversChanged();
        }

        private void OnDestroy()
        {
            ActiveCutters.Remove(this);
            PlaneHoleReceiver.NotifyReceiversChanged();
        }

        private void OnValidate()
        {
            radius = Mathf.Max(0f, radius);
            size.x = Mathf.Max(0.0001f, size.x);
            size.y = Mathf.Max(0.0001f, size.y);
            softness = Mathf.Max(0.0001f, softness);

            PlaneHoleReceiver.NotifyReceiversChanged();
        }

    #if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!drawGizmo)
                return;

            Handles.color = gizmoColor;

            Vector3 center = WorldCenter;

            if (shape == HoleShape.Circle)
            {
                Handles.DrawWireDisc(center, transform.up, radius);
            }
            else
            {
                DrawRectGizmo(center);
            }

            Handles.Label(center, $"Hole Cutter: {shape}");
        }

        private void DrawRectGizmo(Vector3 center)
        {
            Vector3 right = transform.right * size.x * 0.5f;
            Vector3 forward = transform.forward * size.y * 0.5f;

            Vector3 p0 = center - right - forward;
            Vector3 p1 = center - right + forward;
            Vector3 p2 = center + right + forward;
            Vector3 p3 = center + right - forward;

            Handles.DrawLine(p0, p1);
            Handles.DrawLine(p1, p2);
            Handles.DrawLine(p2, p3);
            Handles.DrawLine(p3, p0);
        }
    #endif
    }
}
