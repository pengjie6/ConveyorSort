// Controls the win and fail UI and forwards level navigation button actions.

using UnityEngine;

namespace ConveyorSort
{
    public class UISystem : MonoBehaviour
    {
        [SerializeField] private GameObject _winCanvas;
        [SerializeField] private GameObject _failCanvas;
        
        private void OnEnable()
        {
            GameEvents.LevelWin += ShowWinCanvas;
            GameEvents.LevelFail += ShowFailCanvas;
            GameEvents.LevelCleared += ResetUI;
        }

        private void OnDisable()
        {
            GameEvents.LevelWin -= ShowWinCanvas;
            GameEvents.LevelFail -= ShowFailCanvas;
            GameEvents.LevelCleared -= ResetUI;
        }

        private void ShowWinCanvas()
        {
            _winCanvas.SetActive(true);
        }
        
        private void ShowFailCanvas()
        {
            _failCanvas.SetActive(true);
        }

        private void ResetUI()
        {
            _winCanvas.SetActive(false);
            _failCanvas.SetActive(false);
        }

        public void OnRetryClicked()
        {
            GameEvents.RaiseRetryButtonClicked();
        }
        
        public void OnNextLevelClicked()
        {
            GameEvents.RaiseNextLevelButtonClicked();
        }
    }
}
