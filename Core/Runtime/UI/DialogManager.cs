using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using UnityEngine;
using UnityEngine.Serialization;

namespace Mustaverse.DEAL.UI
{
    [Serializable]
    public class DialogPair
    {
        [FormerlySerializedAs("key")] public DialogType type;
        public string stringKey;
        public DialogBase value;
    }
    
    /// <summary>
    /// Represents the UI for a card player.
    /// </summary>
    public class DialogManager : MonoBehaviour
    {
        private bool _transitionLock = false;
        private Stack<DialogBase> _dialogStack = new Stack<DialogBase>();
        private Dictionary<DialogType, DialogBase> _typeCachedDialogs = new Dictionary<DialogType, DialogBase>();
        private Dictionary<string, DialogBase> _keyCachedDialogs = new Dictionary<string, DialogBase>();
        
        [SerializeField]
        private List<DialogPair> dialogMap = new List<DialogPair>();
        [SerializeField]
        private DialogMask mask;

        /// <summary>目前有沒有對話框真的在畫面上(給卡住偵測用:鎖著但沒有對話框 = 不是在等玩家讀)。</summary>
        public bool HasOpenDialog => _dialogStack.Count > 0 && _dialogStack.Peek() != null && _dialogStack.Peek().IsShown;

        public void OpenDialog(Avatar avatar, PopDialogData data)
        {
            var properties = avatar.deck[0].CustomProperties;
            for (var index = 0; index < data.DisplayText.Length; index++)
            {
                var text = data.DisplayText[index];
                data.DisplayText[index] = properties.Keys.Aggregate(text, (current, key) => current.Replace($"{{{key}}}", properties[key].ToString()));
            }
            var dialog = string.IsNullOrEmpty(data.DialogKey) ? 
                LoadDialog(data.DialogType) : 
                LoadDialog(data.DialogKey);
            var pacing = Pacing;
            if (pacing == null)
            {
                dialog.InitDialog(avatar, data);
                StartCoroutine(OpenDialogCoroutine(dialog));
                return;
            }
            // The flow already waits for the answer, so opening a little later changes nothing in the rules
            dialog.PrepareShowDialog();
            StartCoroutine(PacedOpen(pacing, dialog, avatar, data));
        }

        private DialogPacing _pacing;
        private bool _pacingLooked;

        /// <summary> The optional <see cref="DialogPacing"/> on this object (null: dialogs open at once, as before). </summary>
        public DialogPacing Pacing
        {
            get
            {
                if (!_pacingLooked) { _pacing = GetComponent<DialogPacing>(); _pacingLooked = true; }
                return _pacing;
            }
        }

        private IEnumerator PacedOpen(DialogPacing pacing, DialogBase dialog, Avatar avatar, PopDialogData data)
        {
            if (pacing.WaitForCards)
            {
                // Cards dealt in the same step are laid out a frame or two later; let them start moving first
                yield return null;
                yield return null;
                // A card that never arrives (hidden mid-glide) must not hold the dialog back for ever
                float giveUpAt = Time.realtimeSinceStartup + 3f;
                while (CardGlide.AnyMoving && Time.realtimeSinceStartup < giveUpAt) yield return null;
            }
            if (pacing.PauseBeforeDialog > 0f) yield return new WaitForSecondsRealtime(pacing.PauseBeforeDialog);
            dialog.InitDialog(avatar, data);
            yield return OpenDialogCoroutine(dialog);
        }
        
        public IEnumerator OpenDialogCoroutine(DialogBase dialog)
        {
            dialog.PrepareShowDialog();
            yield return new WaitUntil(() => !_transitionLock);
            if (_dialogStack.Count > 0)
            {
                _dialogStack.Peek().HideDialog();
            }
            _dialogStack.Push(dialog);
            dialog.ShowDialog();
        }
        
        private DialogBase LoadDialog(DialogType key)
        {
            if (_typeCachedDialogs.TryGetValue(key, out var loadDialog))
            {
                return loadDialog;
            }

            foreach (var dialogPair in dialogMap)
            {
                if (dialogPair.type == key)
                {
                    var dialog = InstantiateDialog(dialogPair.value, transform);
                    _typeCachedDialogs.Add(key, dialog);
                    return dialog;
                }
            }

            throw new Exception($"Dialog type {key} not found.");
        }
        
        private DialogBase LoadDialog(string key)
        {
            if (_keyCachedDialogs.TryGetValue(key, out var loadDialog))
            {
                return loadDialog;
            }

            foreach (var dialogPair in dialogMap)
            {
                if (dialogPair.stringKey == key)
                {
                    var dialog = InstantiateDialog(dialogPair.value, transform);
                    _keyCachedDialogs.Add(key, dialog);
                    return dialog;
                }
            }

            throw new Exception($"Dialog key {key} not found.");
        }

        private DialogBase InstantiateDialog(DialogBase dialogPrefab, Transform parent)
        {
            if (dialogPrefab is null)
            {
                throw new ArgumentNullException(nameof(dialogPrefab), "Dialog prefab cannot be null.");
            }
            // Check if the dialogPrefab is prefab or an instance, only instantiate if it's a prefab
            var dialog = dialogPrefab.gameObject.scene.IsValid() ? dialogPrefab : Instantiate(dialogPrefab, parent);
            dialog.gameObject.SetActive(false);
            var pacing = Pacing;
            if (pacing != null)
            {
                pacing.Place(dialog);
                if (mask != null) mask.MaskColor = new Color(mask.MaskColor.r, mask.MaskColor.g, mask.MaskColor.b, pacing.Dim);
            }
            dialog.OnOpenDialog += () =>
            {
                DealLogger.Log(LogCategory.UI, $"Dialog '{dialog.name}' opening, transition lock acquired");
                _transitionLock = true;
                if (dialog.ShowMask)
                    mask.ShowMask();
            };
            dialog.OnOpenDialogComplete += () =>
            {
                _transitionLock = false;
                DealLogger.Log(LogCategory.UI, $"Dialog '{dialog.name}' opened, transition lock released");
            };
            dialog.OnCloseDialog += () =>
            {
                _transitionLock = true;
                DealLogger.Log(LogCategory.UI, $"Dialog '{dialog.name}' closing, transition lock acquired");
            };
            dialog.OnCloseDialogComplete += () =>
            {
                _dialogStack.Pop();
                _transitionLock = false; // Always release the transition lock first
                if (_dialogStack.Count > 0)
                {
                    DealLogger.Log(LogCategory.UI, $"Dialog '{dialog.name}' closed, showing previous dialog");
                    _dialogStack.Peek().ShowDialog();
                }
                else
                {
                    DealEngine.Instance.StateMachineComponent.WaitDialogLock = false;
                    DealLogger.Log(LogCategory.UI, $"Dialog '{dialog.name}' closed, all dialogs dismissed, FSM lock released");
                    if (dialog.ShowMask)
                        mask.HideMask();
                }
            };
            return dialog;
        }

        /// <summary>
        /// Closes all open dialogs.
        /// </summary>
        public void CloseAllDialogs()
        {
            while (_dialogStack.Count > 0)
            {
                _dialogStack.Peek().CloseDialog();
            }
        }

        /// <summary>
        /// Simulates selecting a button in the select dialog by index.
        /// </summary>
        /// <param name="choice">The index of the button to select.</param>
        public void DebugSelect(int choice)
        {
            var dialog = _typeCachedDialogs[DialogType.SingleSelect];
            if (dialog != null && dialog.IsShown && dialog is SelectDialog choiceDialog) choiceDialog.DebugSelectDialog(choice);
        }

        /// <summary>
        /// Simulates selecting a button in the select dialog by text.
        /// </summary>
        /// <param name="choiceText">The text of the button to select.</param>
        public void DebugSelect(string choiceText)
        {
            var dialog = _typeCachedDialogs[DialogType.SingleSelect];
            if (dialog != null && dialog.IsShown && dialog is SelectDialog choiceDialog) choiceDialog.DebugSelectDialog(choiceText);
        }
    }
}