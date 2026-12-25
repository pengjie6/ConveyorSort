// Represents a pooled audio effect and returns it to its pool after playback.

using System.Linq;
using UnityEngine;

namespace ConveyorSort
{
    public class SoundFx : MonoBehaviour
    {
        private AudioSource[] _audioSources;
        private SoundType _soundType;
        private Coroutine _hideCoroutine;
        
        private float _hideDelay;
        
        public void Init(SoundType soundType) => _soundType = soundType;
        
        private void Awake()
        {
            _audioSources = GetComponentsInChildren<AudioSource>();
            if (_audioSources is { Length: > 0 })
            {
                _hideDelay = _audioSources.Max(a => a.clip.length);
            }
        }

        private void OnEnable()
        {
            if (_audioSources is { Length: > 0 })
            {
                foreach (var source in _audioSources)
                {
                    source.Play();
                }
            }

            _hideCoroutine ??= TweenRunner.DoAfterDelay(this, _hideDelay, () =>
            {
                Factory.HideSound(_soundType, this);
                _hideCoroutine = null;
            });
        }
        
        private void OnDisable()
        {
            StopCoroutine(_hideCoroutine);
        }
    }
}
