using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Built-in lifecycle phase keys at which status effects can trigger, matched between
    /// <c>TriggerStatusesAction</c> (which fires a phase) and a <c>StatusSO</c> (which declares the
    /// phase it triggers on). This is an open string-keyed preset, not a closed enum: a game with a
    /// different turn structure (e.g. a TCG/MtG-like) can declare and fire its own phase keys without
    /// editing the engine. The phase is just an identifier (a point in the lifecycle), so a string
    /// key — rather than an SO strategy — is the right model.
    ///
    /// Built-in execution order within a round:
    ///   OnRoundStart → OnCardPlayed → OnHandEvaluated → OnBeforeScore → (scoring) → OnAfterScore →
    ///   OnPlayerTurnEnd → (enemy turn) → OnEnemyTurnEnd → OnDiscard → OnRoundEnd
    ///   Passive is checked during scoring regardless of phase.
    /// </summary>
    public static class StatusPhases
    {
        /// <summary>Beginning of a new round, before any cards are drawn or played.</summary>
        public const string OnRoundStart = "OnRoundStart";
        /// <summary>End of the current round, after all scoring and discards are resolved.</summary>
        public const string OnRoundEnd = "OnRoundEnd";
        /// <summary>Right before ATK × MULT damage calculation. Modify BaseScore or Multiplier here.</summary>
        public const string OnBeforeScore = "OnBeforeScore";
        /// <summary>Immediately after damage is dealt. React to the final score (e.g. heal, shield).</summary>
        public const string OnAfterScore = "OnAfterScore";
        /// <summary>When a card is moved from hand to the play area, before hand evaluation.</summary>
        public const string OnCardPlayed = "OnCardPlayed";
        /// <summary>After the poker hand pattern is determined, but before scoring.</summary>
        public const string OnHandEvaluated = "OnHandEvaluated";
        /// <summary>When one or more cards are discarded from hand (not played).</summary>
        public const string OnDiscard = "OnDiscard";
        /// <summary>Always active — checked every scoring phase; no specific trigger moment.</summary>
        public const string Passive = "Passive";
        /// <summary>After the player's attack resolves, before the enemy turn. Enemy-side DOT.</summary>
        public const string OnPlayerTurnEnd = "OnPlayerTurnEnd";
        /// <summary>After the enemy turn resolves, before the round closes. Player-side DOT.</summary>
        public const string OnEnemyTurnEnd = "OnEnemyTurnEnd";

        /// <summary>The built-in phase keys, in execution order — used to populate editor dropdowns.</summary>
        public static readonly string[] BuiltIn =
        {
            OnRoundStart, OnCardPlayed, OnHandEvaluated, OnBeforeScore, OnAfterScore,
            OnPlayerTurnEnd, OnEnemyTurnEnd, OnDiscard, OnRoundEnd, Passive,
        };
    }

    /// <summary>
    /// Marks a serialized <see cref="string"/> field as a status phase key, so the editor renders a
    /// dropdown of <see cref="StatusPhases.BuiltIn"/> (plus a custom-entry escape) instead of a raw
    /// text box. Purely an authoring-UX affordance; the stored value is still an open string.
    /// </summary>
    public sealed class StatusPhaseAttribute : PropertyAttribute { }

    /// <summary>
    /// How a status instance persists across card recycling.
    /// </summary>
    public enum StatusPersistenceMode
    {
        /// <summary>Keyed by (CardSO, CardHolder). Resets when a different player draws the card.</summary>
        PerOwner,

        /// <summary>Keyed by CardSO only. Scaling follows the card regardless of owner.
        /// Enables "steal opponent's powered-up card" PVP mechanic.</summary>
        Global,
    }
}
