using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Mustaverse.DEAL.UI
{
    public class DialogMask : MonoBehaviour
    {
        [SerializeField]
        private Image maskImage;
        [SerializeField]
        private Color maskColor = new Color(0, 0, 0, 0.5f);
        [SerializeField]
        private float fadeDuration = 0.5f;
        
        private Coroutine _currentFadeCoroutine;

        /// <summary> The colour the screen fades to behind a dialog (its alpha is how dark). </summary>
        public Color MaskColor { get => maskColor; set => maskColor = value; }
        
        public void ShowMask()
        {
            if (_currentFadeCoroutine != null)
            {
                DealLogger.Log(LogCategory.UI, "stopping current fade coroutine");
                StopCoroutine(_currentFadeCoroutine);
            }
            DealLogger.Log(LogCategory.UI, $"game object is active: {gameObject.activeSelf}");
            if (!gameObject.activeSelf)
            {
                maskImage.color = new Color(maskColor.r, maskColor.g, maskColor.b, 0);
                gameObject.SetActive(true);
            }
            _currentFadeCoroutine = StartCoroutine(FadeMask(true, fadeDuration));
        }
        
        public void HideMask()
        {
            if (_currentFadeCoroutine != null)
            {
                DealLogger.Log(LogCategory.UI, "stopping current fade coroutine");
                StopCoroutine(_currentFadeCoroutine);
            }
            _currentFadeCoroutine = StartCoroutine(FadeMask(false, fadeDuration));
        }
        
        private IEnumerator FadeMask(bool fadeIn, float duration)
        {
            var startColor = maskImage.color;
            var endColor = fadeIn ? maskColor : new Color(maskColor.r, maskColor.g, maskColor.b, 0);
            var startTime = Time.time;
            var endTime = startTime + duration;
            while (Time.time < endTime)
            {
                var t = (Time.time - startTime) / duration;
                maskImage.color = Color.Lerp(startColor, endColor, t);
                yield return null;
            }
            maskImage.color = endColor;
            if (!fadeIn)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
