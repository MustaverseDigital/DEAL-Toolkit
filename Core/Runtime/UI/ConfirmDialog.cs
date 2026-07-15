using Mustaverse.DEAL.Event;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Mustaverse.DEAL.UI
{
    /// <summary>
    /// Represents a dialog box that prompts the user for confirmation.
    /// </summary>
    public class ConfirmDialog : DealEngineDialog
    {
        [SerializeField]
        private Button confirmButton;
        [SerializeField]
        private TextMeshProUGUI titleText;
        [SerializeField]
        private TextMeshProUGUI confirmDisplayText;
        [SerializeField]
        private TextMeshProUGUI confirmButtonText;

        public override void InitDialog(Avatar avatar, PopDialogData data)
        {
            if (titleText is not null)
                titleText.text = data.DisplayText[0];
            if (confirmDisplayText is not null)
                confirmDisplayText.text = data.DisplayText.Length > 1 ? data.DisplayText[1] : "";
            if (confirmButtonText is not null)
                confirmButtonText.text = data.DisplayText.Length > 2 ? data.DisplayText[2] : "OK";
            confirmButton?.onClick.AddListener(() =>
            {
                CloseDialog();
                avatar.OnDialogVoid(data);
            });
        }

        /// <summary>
        /// Closes the confirm dialog.
        /// </summary>
        public override void CloseDialog()
        {
            confirmButton?.onClick.RemoveAllListeners();
            base.CloseDialog();
        }

        /// <summary>
        /// Simulates clicking the confirm button to close the dialog.
        /// </summary>
        public virtual void DebugCloseDialog()
        {
            confirmButton?.onClick.Invoke();
        }
    }
}