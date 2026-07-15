using System;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    [Serializable]
    public abstract class CheckCardCondition : ModifierCondition
    {
        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            for (var i = checkCards.Count - 1; i >= 0; i--)
            {
                if (!CheckCard(checkCards[i]))
                {
                    checkCards.RemoveAt(i);
                }
            }
            return checkCards.Count > 0;
        }

        protected virtual bool CheckCard(BaseCard card)
        {
            // Default implementation can be overridden by derived classes
            // This method should contain the logic to check if the card meets the condition
            return true;
        }
    }
}