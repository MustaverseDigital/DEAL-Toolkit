using Mustaverse.DEAL.Blocks;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    public abstract partial class ModifierCondition : ScriptableObject, IDealBlock
    {
        /// <summary>What this asset does as configured, in plain language. Override to read better than the generic sentence.</summary>
        public virtual string Describe() => DealBlockDescriber.Generic(this);

        public virtual bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            // Implement the verification logic here
            return true;
        }

    }
}