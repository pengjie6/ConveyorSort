// Tracks conveyor capacity and exposes item entry and exit positions.

using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ConveyorSort
{
    public class CountingMachine : MonoBehaviour
    {
        public static int AvailableAmount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            AvailableAmount = 0;
        }
        
        [SerializeField] private Transform _itemInputPoint;
        [SerializeField] private Image _progressImg;
        [SerializeField] private TextMeshPro _numberLabel;
        [SerializeField] private int _capacity = 20;

        private Coroutine _fillCoroutine;
        private int _currentAmount;
        
        public Vector3 ItemInputWorldPos { get; private set; }

        private void Start()
        {
            AvailableAmount = _capacity;
            ItemInputWorldPos =  _itemInputPoint.position;
        }

        public int AddAmount(int amount)
        {
            var value = _currentAmount + amount;
            _currentAmount = Mathf.Clamp(value, 0, _capacity);
            RefreshCounterProgress();
            AvailableAmount = _capacity - _currentAmount;
            return Mathf.Max(0, value - _capacity);
        }

        private void RefreshCounterProgress()
        {
            _numberLabel.text = $"{_currentAmount}/{_capacity}";
            var targetFill = _currentAmount / (float)_capacity;
            if (_fillCoroutine != null)
            {
                StopCoroutine(_fillCoroutine);
                _fillCoroutine = null;
            }

            _fillCoroutine = StartCoroutine(AnimateFill(targetFill));
        }

        private IEnumerator AnimateFill(float targetFill)
        {
            var startFill = _progressImg.fillAmount;
            var diff = Mathf.Abs(targetFill - startFill);
            if (diff <= Mathf.Epsilon)
            {
                _progressImg.fillAmount = targetFill;
                _fillCoroutine = null;
                yield break;
            }

            const float fullRangeDuration = 0.35f;
            var duration = Mathf.Max(0.05f, diff * fullRangeDuration);
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;

                var t = Mathf.Clamp01(time / duration);

                _progressImg.fillAmount = Mathf.Lerp(startFill, targetFill, t);

                yield return null;
            }

            _progressImg.fillAmount = targetFill;
            _fillCoroutine = null;
        }
    }
}