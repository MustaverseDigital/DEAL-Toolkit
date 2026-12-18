using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Abstract base for conditions that gate when a status triggers.
    /// Assigned to StatusSO.triggerConditions — all must pass for OnTrigger to fire.
    /// </summary>
    public abstract class StatusTriggerCondition : ScriptableObject, IDealBlock
    {
        /// <summary>What this asset does as configured, in plain language. Override to read better than the generic sentence.</summary>
        public virtual string Describe() => DealBlockDescriber.Generic(this);

        /// <summary>
        /// Return true if the condition is met and the status should trigger.
        /// </summary>
        public abstract bool Evaluate(StatusContext ctx);
    }
}
