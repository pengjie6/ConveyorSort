// Collects active hole cutters and sends their data to a plane material.

using System;
using UnityEngine;

namespace ConveyorSort
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Renderer))]
    public class PlaneHoleReceiver : MonoBehaviour
    {
        private const int MaxCircles = 64;
        private const int MaxRects = 64;

        private static PlaneHoleReceiver[] cachedReceivers = Array.Empty<PlaneHoleReceiver>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            cachedReceivers = Array.Empty<PlaneHoleReceiver>();
        }

        [Header("Target")]
        [SerializeField] private Renderer targetRenderer;

        [Header("Filtering")]
        public bool useLayerMask = false;
        public LayerMask cutterLayerMask = ~0;

        [Header("Update")]
        public bool updateEveryFrame = true;

        [Tooltip("Если включено, объект-резак должен находиться рядом с плоскостью по локальной Y.")]
        public bool checkPlaneDistance = false;

        [Min(0f)]
        public float maxPlaneDistance = 1f;

        private MaterialPropertyBlock block;

        private readonly Vector4[] circles = new Vector4[MaxCircles];
        private readonly Vector4[] rectsA = new Vector4[MaxRects];
        private readonly Vector4[] rectsB = new Vector4[MaxRects];

        private static readonly int CircleCountId = Shader.PropertyToID("_CircleCount");
        private static readonly int RectCountId = Shader.PropertyToID("_RectCount");
        private static readonly int HoleCirclesId = Shader.PropertyToID("_HoleCircles");
        private static readonly int HoleRectsAId = Shader.PropertyToID("_HoleRectsA");
        private static readonly int HoleRectsBId = Shader.PropertyToID("_HoleRectsB");

        private void Reset()
        {
            targetRenderer = GetComponent<Renderer>();
        }

        private void OnEnable()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();

            RefreshReceiversCache();
            Apply();
        }

        private void OnDisable()
        {
            RefreshReceiversCache();
        }

        private void OnValidate()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();

            Apply();
        }

        private void Update()
        {
            if (updateEveryFrame || !Application.isPlaying)
                Apply();
        }

        public static void NotifyReceiversChanged()
        {
            RefreshReceiversCache();

            foreach (PlaneHoleReceiver receiver in cachedReceivers)
            {
                if (receiver != null)
                    receiver.Apply();
            }
        }

        private static void RefreshReceiversCache()
        {
            cachedReceivers = FindObjectsByType<PlaneHoleReceiver>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );
        }

        public void Apply()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();

            if (targetRenderer == null)
                return;

            block ??= new MaterialPropertyBlock();

            Array.Clear(circles, 0, circles.Length);
            Array.Clear(rectsA, 0, rectsA.Length);
            Array.Clear(rectsB, 0, rectsB.Length);

            int circleCount = 0;
            int rectCount = 0;

            foreach (PlaneHoleCutter cutter in PlaneHoleCutter.All)
            {
                if (cutter == null || !cutter.isActiveAndEnabled)
                    continue;

                if (useLayerMask && ((1 << cutter.gameObject.layer) & cutterLayerMask.value) == 0)
                    continue;

                Vector3 cutterLocalPos = transform.InverseTransformPoint(cutter.WorldCenter);

                if (checkPlaneDistance && Mathf.Abs(cutterLocalPos.y) > maxPlaneDistance)
                    continue;

                Vector2 centerOnPlane = new(cutterLocalPos.x, cutterLocalPos.z);

                if (cutter.shape == PlaneHoleCutter.HoleShape.Circle)
                {
                    if (circleCount >= MaxCircles)
                        continue;

                    float localRadius = WorldDistanceToPlaneLocalDistance(cutter.radius);

                    circles[circleCount] = new Vector4(
                        centerOnPlane.x,
                        centerOnPlane.y,
                        localRadius,
                        cutter.softness
                    );

                    circleCount++;
                }
                else
                {
                    if (rectCount >= MaxRects)
                        continue;

                    Vector2 localSize = WorldSizeToPlaneLocalSize(cutter.size);
                    float localAngle = GetCutterAngleOnPlane(cutter.transform);

                    rectsA[rectCount] = new Vector4(
                        centerOnPlane.x,
                        centerOnPlane.y,
                        localSize.x,
                        localSize.y
                    );

                    rectsB[rectCount] = new Vector4(
                        localAngle,
                        cutter.softness,
                        0f,
                        0f
                    );

                    rectCount++;
                }
            }

            targetRenderer.GetPropertyBlock(block);

            block.SetInt(CircleCountId, circleCount);
            block.SetInt(RectCountId, rectCount);
            block.SetVectorArray(HoleCirclesId, circles);
            block.SetVectorArray(HoleRectsAId, rectsA);
            block.SetVectorArray(HoleRectsBId, rectsB);

            targetRenderer.SetPropertyBlock(block);
        }

        private float WorldDistanceToPlaneLocalDistance(float worldDistance)
        {
            Vector3 lossy = transform.lossyScale;

            float averageScale = (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.z)) * 0.5f;

            if (averageScale <= 0.0001f)
                return worldDistance;

            return worldDistance / averageScale;
        }

        private Vector2 WorldSizeToPlaneLocalSize(Vector2 worldSize)
        {
            Vector3 lossy = transform.lossyScale;

            float scaleX = Mathf.Abs(lossy.x);
            float scaleZ = Mathf.Abs(lossy.z);

            if (scaleX <= 0.0001f)
                scaleX = 1f;

            if (scaleZ <= 0.0001f)
                scaleZ = 1f;

            return new Vector2(
                worldSize.x / scaleX,
                worldSize.y / scaleZ
            );
        }

        private float GetCutterAngleOnPlane(Transform cutterTransform)
        {
            Vector3 cutterForwardWorld = cutterTransform.forward;
            Vector3 cutterForwardLocal = transform.InverseTransformDirection(cutterForwardWorld);

            Vector2 dir = new(cutterForwardLocal.x, cutterForwardLocal.z);

            if (dir.sqrMagnitude < 0.0001f)
                return 0f;

            dir.Normalize();

            return Mathf.Atan2(dir.x, dir.y);
        }
    }
}
