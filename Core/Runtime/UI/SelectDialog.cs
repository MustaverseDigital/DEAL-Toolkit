using System.Collections.Generic;
using Mustaverse.DEAL.Event;
using UnityEngine;
using TMPro;

namespace Mustaverse.DEAL.UI
{
    /// <summary>
    /// Represents a dialog that displays a list of selectable buttons.
    /// </summary>
    public class SelectDialog : DealEngineDialog
    {
        [SerializeField]
        private Transform selectButtonRoot;
        [SerializeField]
        private SelectButton selectButtonPrefab;
        private List<SelectButton> selectButtons = new List<SelectButton>();
        [SerializeField]
        private TextMeshProUGUI titleText;
        [SerializeField]
        private TextMeshProUGUI selectDisplayText;

        public override void InitDialog(Avatar avatar, PopDialogData data)
        {
            foreach (Transform child in selectButtonRoot)
            {
                Destroy(child.gameObject);
            }
            selectButtons.Clear();

            titleText.text = data.DisplayText[0];
            selectDisplayText.text = data.DisplayText.Length > 1 ? data.DisplayText[1] : "";
            for (var i = 0; i < data.DialogProperties.Length; i++)
            {
                var buttonIndex = i;
                var buttonText = data.DialogProperties[buttonIndex].property.name;
                var newButton = Instantiate(selectButtonPrefab, selectButtonRoot);
                newButton.buttonText.text = buttonText;
                selectButtons.Add(newButton);
                newButton.buttonComponent.onClick.AddListener(() =>
                {
                    CloseDialog();
                    avatar.OnDialogSingleProperty(data, data.DialogProperties[buttonIndex]);
                });
            }
        }

        /// <summary>
        /// Closes the select dialog.
        /// </summary>
        public override void CloseDialog()
        {
            foreach (var button in selectButtons)
            {
                button.buttonComponent.onClick.RemoveAllListeners();
            }
            base.CloseDialog();
        }

        /// <summary>
        /// Simulates selecting a button in the dialog by index for debugging purposes.
        /// </summary>
        /// <param name="i">The index of the button to select.</param>
        public void DebugSelectDialog(int i)
        {
            selectButtons[i].buttonComponent.onClick.Invoke();
        }
        
        /// <summary>
        /// Simulates selecting a button in the dialog by choice text for debugging purposes.
        /// </summary>
        /// <param name="choiceText">The text of the button to select.</param>
        /// <returns>True if a button with the specified text is found and selected, false otherwise.</returns>
        public bool DebugSelectDialog(string choiceText)
        {
            for (var i = 0; i < selectButtons.Count; i++)
            {
                if (selectButtons[i].buttonText.text == choiceText)
                {
                    selectButtons[i].buttonComponent.onClick.Invoke();
                    return true;
                }
            }
            return false;
        }
    }
}