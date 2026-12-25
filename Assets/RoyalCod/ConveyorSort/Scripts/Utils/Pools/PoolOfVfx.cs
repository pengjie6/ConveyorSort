// Provides pooling and placement setup for visual effects.

using UnityEngine;

namespace ConveyorSort
{
    public class PoolOfVfx : Pool<VisualFx>
    {
        private VfxType _vfxType;

        public void Initialize(VfxType vfxType, VisualFx vfxPrefab)
        {
            _vfxType = vfxType;
            base.Initialize(vfxPrefab);
        }
        
        public VisualFx Get(Vector3 position)
        {
            var fx = base.Get();
            fx.Init(_vfxType);
            fx.transform.position = position;
            return fx;
        }
    }
}
