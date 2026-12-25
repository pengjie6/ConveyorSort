// Stores movement, timing, and visual settings for a conveyor.

using UnityEngine;

namespace ConveyorSort
{
    [CreateAssetMenu(fileName = "ConveyorConfig", menuName = "Scriptable Objects/ConveyorConfig")]
    public class ConveyorConfig : ScriptableObject
    {
        [SerializeField, Min(2)] private int _segmentsPerCurve = 12;
        [SerializeField, Min(0.01f)] private float _width = 1f;
        [SerializeField, Min(0.01f)] private float _height = 0.25f;
        [SerializeField, Min(0.01f)] private float _beltWidth = 0.9f;
        [SerializeField, Min(0f)] private float _beltYOffset = 0.01f;
        [SerializeField, Min(0f)] private float _pickUpTriggerOffset = 3f;
        [SerializeField, Min(0f)] private float _pickUpTriggerRadius = 1f;
        [SerializeField, Min(0f)] private float _toCounterFlyDuration = 0.5f;
        [SerializeField, Min(0f)] private float _nextItemMovementDelay = 0.1f;
        [SerializeField, Min(0.01f)] private float _toReceiverMovementSpeed = 5f;
        [SerializeField, Min(0f)] private float _itemJumpPower = 5f;
        [SerializeField] private Material _beltMaterial;
        [SerializeField] private Material _bodyMaterial;
        
        public int SegmentsPerCurve => _segmentsPerCurve;
        public float Width => _width;
        public float Height => _height;
        public float BeltWidth => _beltWidth;
        public float BeltYOffset => _beltYOffset;
        public float PickUpTriggerOffset => _pickUpTriggerOffset;
        public float PickUpTriggerRadius => _pickUpTriggerRadius;
        public float ToCounterFlyDuration => _toCounterFlyDuration;
        public float NextItemMovementDelay => _nextItemMovementDelay;
        public float ToReceiverMovementSpeed => _toReceiverMovementSpeed;
        public float ItemJumpPower => _itemJumpPower;
        public Material BeltMaterial => _beltMaterial;
        public Material BodyMaterial => _bodyMaterial;
    }
}