using Mustaverse.DEAL.Blocks;
using System;
using UnityEngine;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>
    /// Strategy ScriptableObject that reduces a set of cards to a single integer score.
    ///
    /// Replaces the closed <c>ScoreCounterType</c> enum + duplicated switch statements: games add
    /// scoring modes by subclassing and creating an asset, referenced by scoring FSM
    /// actions/conditions — no engine edit, and game-specific modes (poker eval, baccarat) no longer
    /// live in core. This is authoring-time config wired in the inspector, so an SO reference (the
    /// DEAL idiom, consistent with SystemPropertyProviderSO); the runtime command/damage seams use
    /// registries instead because they carry runtime data, not designer choices.
    /// </summary>
    public abstract class ScoreCounterSO : ScriptableObject, IDealBlock
    {
        /// <summary>What this asset does as configured, in plain language. Override to read better than the generic sentence.</summary>
        public virtual string Describe() => DealBlockDescriber.Generic(this);

        /// <summary>Reduce the cards to a score.</summary>
        /// <param name="cards">The cards to score (never null when called via <see cref="Evaluate"/>).</param>
        /// <param name="counterParams">Optional integer parameters a counter may use (e.g. a base value to subtract from).</param>
        public abstract int Count(BaseCard[] cards, int[] counterParams);

        /// <summary>
        /// Null-safe evaluation used by FSM scoring actions/conditions: returns 0 if no counter is
        /// assigned, and never passes a null card array to <see cref="Count"/>.
        /// </summary>
        public static int Evaluate(ScoreCounterSO counter, BaseCard[] cards, int[] counterParams)
        {
            if (counter == null) return 0;
            return counter.Count(cards ?? Array.Empty<BaseCard>(), counterParams);
        }
    }
}
