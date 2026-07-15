using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    public abstract class ModifierCondition : ScriptableObject
    {
        public virtual bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            // Implement the verification logic here
            return true;
        }
    }
}