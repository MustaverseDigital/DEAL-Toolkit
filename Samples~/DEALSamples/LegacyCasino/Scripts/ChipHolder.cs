using System;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Base class for all chip holders in the game
    /// </summary>
    public abstract class ChipHolder : MonoBehaviour
    {
        public Chip virtualChip;

        [SerializeField]
        protected internal int value;
        public int Value => value;

        public int bufferValue;

        public virtual void TransferChip(ChipHolder newOwner)
        {
            if (newOwner == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "Invalid target holder");
                return;
            }
            DealLogger.Log(LogCategory.GameLogic, $"Transfer chip amount {bufferValue} from {this.name} to {newOwner.name}");

            newOwner.value += bufferValue;
            bufferValue = 0;

            TweenHelper.Instance.BufferChipToHolder(virtualChip, newOwner, new Action(() =>
            {
                UpdateBufferDisplay();
                newOwner.UpdateValueDisplay();
            }));
        }

        public virtual void PickChipToBuffer(int amount)
        {
            value -= amount;
            bufferValue += amount;
            UpdateBufferDisplay();
            UpdateValueDisplay();
        }

        public virtual void RetrieveChipFromBuffer(int amount)
        {
            bufferValue -= amount;
            value += amount;
            UpdateBufferDisplay();
            UpdateValueDisplay();
        }

        public virtual void RetrieveAllChipFromBuffer()
        {
            var amount = bufferValue;
            RetrieveChipFromBuffer(amount);
        }

        public virtual void PickAllChipToBuffer()
        {
            var amount = value;
            PickChipToBuffer(amount);
        }

        public virtual void UpdateBufferDisplay()
        {
            virtualChip.gameObject.SetActive(bufferValue > 0);
            virtualChip.transform.localPosition = Vector3.zero;
        }

        public virtual void UpdateValueDisplay()
        {

        }

        public virtual void Start()
        {
            UpdateValueDisplay();
            UpdateBufferDisplay();
        }
    }
}