using System;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    [Serializable]
    public abstract class CheckHandCondition : ModifierCondition
    {
        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            var result = CheckCards(checkCards);
            if (!result)
            {
                checkCards.Clear();
            }
            return result;
        }

        protected virtual bool CheckCards(IList<BaseCard> cards)
        {
            return true;
        }
    }
}