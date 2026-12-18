using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM
{
    public abstract class ScriptableCondition : ScriptableObject, IDealBlock
    {
        /// <summary>What this asset does as configured, in plain language. Override to read better than the generic sentence.</summary>
        public virtual string Describe() => DealBlockDescriber.Generic(this);

        public abstract bool Verify(DealFSM smc);
    }
}