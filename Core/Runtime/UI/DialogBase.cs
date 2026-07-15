using System;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.UI
{
    /// <summary>
    /// Base class for dialog UI components.
    /// </summary>
    public abstract class DialogBase : MonoBehaviour
    {
        [SerializeField]
        protected bool showMask = true;
        public bool ShowMask => showMask;
        
        public Action OnOpenDialog;
        public Action OnOpenDialogComplete;
        public Action OnCloseDialog;
        public Action OnCloseDialogComplete;
        
        /// <summary>
        /// Gets a value indicating whether the dialog is currently shown.
        /// </summary>
        public bool IsShown => this.gameObject.activeSelf;

        public abstract void InitDialog(Avatar avatar, PopDialogData data);

        public virtual void PrepareShowDialog()
        {
            DealEngine.Instance.StateMachineComponent.WaitDialogLock = true;
        }
        
        /// <summary>
        /// Shows the dialog.
        /// </summary>
        public virtual void ShowDialog()
        {
            OnOpenDialog?.Invoke();
            gameObject.SetActive(true);
            OnOpenDialogComplete?.Invoke();
        }

        /// <summary>
        /// Closes the dialog.
        /// </summary>
        public virtual void CloseDialog()
        {
            OnCloseDialog?.Invoke();
            gameObject.SetActive(false);
            OnCloseDialogComplete?.Invoke();
        }
        
        public virtual void HideDialog()
        {
            gameObject.SetActive(false);
        }
    }
}