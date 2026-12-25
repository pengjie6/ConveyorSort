// Represents a pooled visual effect and returns it to its pool after playback.

using System.Collections;
using System.Linq;
using UnityEngine;

namespace ConveyorSort
{
    public class VisualFx : MonoBehaviour
    {
        private ParticleSystem[] _particleSystems;
        private VfxType _vfxType;
        private Coroutine _hideCoroutine;
        
        private float _hideDelay;
        
        public void Init(VfxType vfxType) => _vfxType = vfxType;
        
        private void Awake()
        {
            _particleSystems = GetComponentsInChildren<ParticleSystem>();
            if (_particleSystems is { Length: > 0 })
            {
                _hideDelay = _particleSystems.Max(p => p.main.duration);
            }
        }
        
        private void OnEnable()
        {
            if (_particleSystems is { Length: > 0 })
            {
                foreach (var p in _particleSystems)
                {
                    p.Play();
                }
            }

            _hideCoroutine ??= TweenRunner.DoAfterDelay(this, _hideDelay, () =>
            {
                Factory.HideVfx(_vfxType, this);
                _hideCoroutine = null;
            });
        }

        private void OnDisable()
        {
            StopCoroutine(_hideCoroutine);
        }
    }
}
