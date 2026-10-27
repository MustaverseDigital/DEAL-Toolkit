using TMPro;
using UnityEngine;

namespace Mustaverse.DEAL
{
    public class PlayerChipHolder : ChipHolder
    {
        [SerializeField]
        private TMP_Text valueText;
        [SerializeField]
        private TMP_Text bufferValueText;
        
        public override void UpdateValueDisplay()
        {
            base.UpdateValueDisplay();
            valueText.SetText(Value.ToString());
        }

        public override void UpdateBufferDisplay()
        {
            base.UpdateBufferDisplay();
            bufferValueText.gameObject.SetActive(bufferValue > 0);
            bufferValueText.SetText(bufferValue.ToString());
        }
    }
}