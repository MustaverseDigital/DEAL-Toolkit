using System.Collections;
using UnityEngine;

namespace Mustaverse.DEAL.UI
{
    public abstract class DealEngineDialog : DialogBase
    {
        [SerializeField]
        protected Animator animator;
        
        [SerializeField]
        [Tooltip("Fallback timeout in seconds if animation callback doesn't fire. Set to 0 to disable.")]
        protected float animationTimeout = 5f;

        protected static readonly int In = Animator.StringToHash("In");
        protected static readonly int Out = Animator.StringToHash("Out");
        
        private Coroutine _animationTimeoutCoroutine;
        private bool _dialogInCompleted;
        private bool _dialogOutCompleted;

        public override void ShowDialog()
        {
            OnOpenDialog?.Invoke();
            gameObject.SetActive(true);
            _dialogInCompleted = false;
            if (animator != null)
            {
                animator.SetTrigger(In);
                // Start timeout fallback for WebGL where animation events may not fire
                if (animationTimeout > 0)
                {
                    if (_animationTimeoutCoroutine != null) StopCoroutine(_animationTimeoutCoroutine);
                    _animationTimeoutCoroutine = StartCoroutine(AnimationTimeoutCoroutine(true));
                }
            }
            else
            {
                OnDialogInComplete();
            }
        }
        
        public override void CloseDialog()
        {
            OnCloseDialog?.Invoke();
            _dialogOutCompleted = false;
            if (gameObject.activeSelf)
            {
                if (animator != null)
                {
                    animator.SetTrigger(Out);
                    // Start timeout fallback for WebGL where animation events may not fire
                    if (animationTimeout > 0)
                    {
                        if (_animationTimeoutCoroutine != null) StopCoroutine(_animationTimeoutCoroutine);
                        _animationTimeoutCoroutine = StartCoroutine(AnimationTimeoutCoroutine(false));
                    }
                }
                else
                {
                    OnDialogOutComplete();
                }
            }
            else
            {
                OnDialogOutComplete();
            }
        }
        
        private IEnumerator AnimationTimeoutCoroutine(bool isOpenAnimation)
        {
            yield return new WaitForSeconds(animationTimeout);
            
            if (isOpenAnimation && !_dialogInCompleted)
            {
                DealLogger.LogWarning(LogCategory.Animation, $"Dialog '{name}' animation 'In' timed out after {animationTimeout}s, forcing completion");
                OnDialogInComplete();
            }
            else if (!isOpenAnimation && !_dialogOutCompleted)
            {
                DealLogger.LogWarning(LogCategory.Animation, $"Dialog '{name}' animation 'Out' timed out after {animationTimeout}s, forcing completion");
                OnDialogOutComplete();
            }
        }
        
        public virtual void OnDialogInComplete()
        {
            if (_dialogInCompleted) return; // Prevent double invocation
            _dialogInCompleted = true;
            if (_animationTimeoutCoroutine != null)
            {
                StopCoroutine(_animationTimeoutCoroutine);
                _animationTimeoutCoroutine = null;
            }
            OnOpenDialogComplete?.Invoke();
        }
        
        public virtual void OnDialogOutComplete()
        {
            if (_dialogOutCompleted) return; // Prevent double invocation
            _dialogOutCompleted = true;
            if (_animationTimeoutCoroutine != null)
            {
                StopCoroutine(_animationTimeoutCoroutine);
                _animationTimeoutCoroutine = null;
            }
            gameObject.SetActive(false);
            OnCloseDialogComplete?.Invoke();
        }

        public override void HideDialog()
        {
            gameObject.SetActive(false);
        }
    }
}