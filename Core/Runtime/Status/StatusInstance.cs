using System.Collections.Generic;
using Mustaverse.DEAL.Combatant;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Runtime instance of a status on a specific target.
    /// Created by StatusManager when a StatusSO is applied.
    ///
    /// Keyed by (CardSO, ICombatant) or CardSO-only depending on persistence mode.
    /// Scaling effects survive card recycling.
    ///
    /// Owner is <see cref="ICombatant"/> so the same code path supports
    /// player-side statuses (Owner = LocalPlayer deck, which implements
    /// ICombatant via shim), enemy-side statuses (Owner = CombatantEntity),
    /// and future PVP opponents.
    /// </summary>
    public class StatusInstance
    {
        /// <summary>The status definition (immutable SO).</summary>
        public StatusSO Effect { get; }

        /// <summary>The CardSO that created this status (for persistence key).</summary>
        public CardSO SourceCardSO { get; }

        /// <summary>The runtime card that last applied/refreshed this status (may be recycled).</summary>
        public BaseCard SourceCard { get; set; }

        /// <summary>Who has this status. Use pattern match to access type-specific data (e.g. CardHolder CustomProperty).</summary>
        public ICombatant Owner { get; }

        /// <summary>
        /// Convenience accessor that returns Owner as a CardHolder if it is one,
        /// otherwise null. Use this in status conditions/effects that need the
        /// CustomProperty bag (myFlushSuit, myRankCategory). Conditions that
        /// require a CardHolder Owner should fail-fast when this returns null
        /// (e.g. status applied to a CombatantEntity, not a card-holding actor).
        /// </summary>
        public CardHolder OwnerAsCardHolder => Owner as CardHolder;

        /// <summary>Rounds remaining. -1 = permanent. Decremented by TickAll().</summary>
        public int RemainingDuration { get; set; }

        /// <summary>Current number of stacks.</summary>
        public int CurrentStacks { get; set; }

        /// <summary>Arbitrary per-instance data for scaling values, accumulated bonuses, etc.</summary>
        public Dictionary<string, object> CustomData { get; } = new Dictionary<string, object>();

        public StatusInstance(StatusSO effect, CardSO sourceCardSO, BaseCard sourceCard, ICombatant owner)
        {
            Effect = effect;
            SourceCardSO = sourceCardSO;
            SourceCard = sourceCard;
            Owner = owner;
            RemainingDuration = effect.Duration;
            CurrentStacks = 1;
        }

        /// <summary>
        /// Decrement duration. Returns true if the status has expired (duration reached 0).
        /// Permanent statuses (duration == -1) never expire.
        /// Instant statuses (duration == 0) expire immediately after first trigger.
        /// </summary>
        public bool Tick()
        {
            if (RemainingDuration < 0) return false; // Permanent
            if (RemainingDuration == 0) return true;  // Instant, already fired
            RemainingDuration--;
            return RemainingDuration == 0;
        }

        /// <summary>Helper to get/set int values in CustomData.</summary>
        public int GetInt(string key, int defaultValue = 0)
        {
            return CustomData.TryGetValue(key, out var val) && val is int i ? i : defaultValue;
        }

        public void SetInt(string key, int value)
        {
            CustomData[key] = value;
        }

        public override string ToString()
        {
            return $"{Effect?.name ?? "null"} stacks={CurrentStacks} dur={RemainingDuration} owner={Owner?.RuntimeId ?? "null"}";
        }
    }
}
