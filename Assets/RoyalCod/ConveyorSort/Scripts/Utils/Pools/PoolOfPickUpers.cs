// Provides pooling and placement setup for pickup machines.

using UnityEngine;

namespace ConveyorSort
{
    public class PoolOfPickUpers : Pool<PickUper>
    {
        public void Initialize(PickUper prefab)
        {
            this.prefab = prefab;
        }

        public PickUper Get(Vector3 spawnPos, Quaternion rotation)
        {
            var p = base.Get();

            p.transform.position = spawnPos;
            p.transform.rotation = rotation;

            return p;
        }
    }
}
