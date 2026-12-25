// Provides pooling and transform setup for generic scene objects.

using UnityEngine;

namespace ConveyorSort
{
    public class PoolOfSceneObjects : Pool<SceneObject>
    {
        public void Initialize(SceneObject prefab)
        {
            this.prefab = prefab;
        }

        public SceneObject Get(Vector3 spawnPos, Quaternion rotation)
        {
            var p = base.Get();

            p.transform.position = spawnPos;
            p.transform.rotation = rotation;

            return p;
        }
    }
}
