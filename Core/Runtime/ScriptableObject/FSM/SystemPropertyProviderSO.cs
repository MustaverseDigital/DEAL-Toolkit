using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM
{
    /// <summary>
    /// Strategy ScriptableObject that computes a "system-derived" property value (one read from
    /// engine/match state rather than authored directly) for an FSM action to write onto an actor.
    ///
    /// This is the open extension point that replaces the old closed <c>SystemProperty</c> enum +
    /// switch: a game adds a new system property by subclassing this and creating an asset — no
    /// engine edit. It is wired into <c>SetValueFromGameAction</c> as an object
    /// reference (consistent with how every other DEAL behaviour is authored as a Scriptable*
    /// strategy), rather than as a stringly-typed key.
    /// </summary>
    public abstract class SystemPropertyProviderSO : ScriptableObject, IDealBlock
    {
        /// <summary>What this asset does as configured, in plain language. Override to read better than the generic sentence.</summary>
        public virtual string Describe() => DealBlockDescriber.Generic(this);

        /// <summary>Compute the property value from current match/engine state.</summary>
        public abstract GenericProperty Resolve(DealFSM smc);
    }
}
