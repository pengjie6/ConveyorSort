// Provides pooling and playback setup for sound effects.

namespace ConveyorSort
{
    public class PoolOfSounds : Pool<SoundFx>
    {
        private SoundType _soundType;
        
        public void Initialize(SoundType soundType, SoundFx prefab)
        {
            _soundType = soundType;
            base.Initialize(prefab);
        }
        
        public SoundFx Get()
        {
            var fx = base.Get();
            fx.Init(_soundType);
            return fx;
        }
    }
}
