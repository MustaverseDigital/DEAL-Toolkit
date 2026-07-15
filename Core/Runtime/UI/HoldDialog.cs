using System;
using Mustaverse.DEAL.Event;
using UnityEngine;
using TMPro;

namespace Mustaverse.DEAL.UI
{
    /// <summary>
    /// Represents a dialog box that holds until the user releases a mouse button or touch.
    /// </summary>
    public class HoldDialog : DealEngineDialog
    {
        [SerializeField]
        private TextMeshProUGUI titleText;

        private event Action OnRelease;
        private bool _startListeningForRelease = false;

        public override void InitDialog(Avatar avatar, PopDialogData data)
        {
            if (titleText is not null)
                titleText.text = data.DisplayText[0];
            OnRelease += () =>
            {
                _startListeningForRelease = false;
                CloseDialog();
                avatar.OnDialogVoid(data);
            };
        }

        public void Update()
        {
            if (_startListeningForRelease)
            {
                if (Input.GetMouseButtonUp(0) || Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Ended)
                {
                    OnRelease?.Invoke();
                }
            }
        }

        public override void OnDialogInComplete()
        {
            // Register callback to wait for mouse or touch release
            _startListeningForRelease = true;
            OnOpenDialogComplete?.Invoke();
        }

        /// <summary>
        /// Closes the confirm dialog.
        /// </summary>
        public override void CloseDialog()
        {
            OnRelease = null;
            base.CloseDialog();
        }
    }
}