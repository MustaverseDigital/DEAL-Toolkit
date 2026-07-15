using System;
using TMPro;
using UnityEngine;

namespace Mustaverse.DEAL
{
    public class CommunityChipHolder : ChipHolder
    {
        [SerializeField]
        private TMP_Text valueText;

        public override void TransferChip(ChipHolder newOwner)
        {
            if (newOwner == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "Invalid target holder");
                return;
            }
            DealLogger.Log(LogCategory.GameLogic, $"Transfer chip amount {bufferValue} from {this.name} to {newOwner.name}");
            
            newOwner.value += value;
            value = 0;
            
            TweenHelper.Instance.BufferChipToHolder(virtualChip, newOwner, new Action(() =>
            {
                UpdateValueDisplay();
                newOwner.UpdateValueDisplay();
            }));
        }
        
        public override void UpdateValueDisplay()
        {
            base.UpdateValueDisplay();
            virtualChip.gameObject.SetActive(value > 0);
            virtualChip.transform.localPosition = Vector3.zero;
            valueText.SetText(Value.ToString());
        }

        public override void UpdateBufferDisplay()
        {
        }
    }
}