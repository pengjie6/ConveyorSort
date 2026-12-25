// Marks a transform used as an item placement point.

using UnityEngine;

namespace ConveyorSort
{
    public class ItemPoint : MonoBehaviour
    {
        public Transform Tr { get; private set; }
        public Vector3 WorldPos => Tr.position;
        public Vector3 WorldRotEuler => Tr.rotation.eulerAngles;
        public Quaternion WorldRot => Tr.rotation;

        private void Awake()
        {
            Tr = transform;
        }
    }
}
