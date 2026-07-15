using System.Collections;
using Mustaverse.DEAL.Event;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Mustaverse.DEAL.UI
{
    /// <summary>
    /// Represents a dialog box that prompts the user for confirmation.
    /// </summary>
    public class TimedDialog : DealEngineDialog
    {
        [SerializeField]
        private Button confirmButton;
        [SerializeField]
        private TextMeshProUGUI titleText;
        [SerializeField]
        private TextMeshProUGUI confirmDisplayText;
        [SerializeField]
        private TextMeshProUGUI confirmButtonText;
        
        private Coroutine _confirmCoroutine;

        public override void InitDialog(Avatar avatar, PopDialogData data)
        {
            titleText.text = data.DisplayText[0];
            confirmDisplayText.text = data.DisplayText.Length > 1 ? data.DisplayText[1] : "";
            if (data.DisplayText.Length > 2)
            {
                confirmButtonText.text = data.DisplayText[2];
            }
            else
            {
                confirmButton.gameObject.SetActive(false);
            }
            confirmButton.onClick.AddListener(() =>
            {
                CloseDialog();
                avatar.OnDialogVoid(data);
            });
            var countDown = 5;
            if (data.DialogProperties.Length > 0 && data.DialogProperties[0].propertyType == GlobalEnum.PropertyType.Int)
            {
                countDown = (int) data.DialogProperties[0].property.BaseValue;
            }
            OnOpenDialogComplete += () => StartCountDown(countDown);
        }

        /// <summary>
        /// Closes the confirm dialog.
        /// </summary>
        public override void CloseDialog()
        {
            if (_confirmCoroutine != null)
            {
                StopCoroutine(_confirmCoroutine);
            }
            confirmButton.onClick.RemoveAllListeners();
            base.CloseDialog();
        }
        
        private void StartCountDown(int seconds)
        {
            _confirmCoroutine = StartCoroutine(ConfirmAfterDelay(seconds));
        }

        private IEnumerator ConfirmAfterDelay(int seconds)
        {
            yield return new WaitForSeconds(seconds);
            confirmButton.onClick.Invoke();
        }
    }
}