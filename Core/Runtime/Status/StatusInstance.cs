using System.Collections.Generic;
using Mustaverse.DEAL.Combatant;
using Mustaverse.DEAL.FSM;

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

        /// <summary>
        /// When true, the next <see cref="Tick"/> is consumed without decrementing.
        ///
        /// Set by <see cref="StatusManager"/> for statuses applied after the player's
        /// turn has ended (i.e. during the enemy's turn). The round-end tick fires
        /// moments later, and without this flag a "2 round" debuff applied by an
        /// enemy would lose its first round before the player ever saw it act —
        /// and a "1 round" one would never act at all.
        /// </summary>
        public bool SkipNextTick { get; set; }

        /// <summary>
        /// True while the status is live in the manager but its UI announcement is held
        /// back — <see cref="StatusManager.OnStatusApplied"/> has not fired yet. Used when
        /// a card applies a status: the logic must land before scoring (so the status acts
        /// this round), but the icon should pop in step with the card's own feedback, which
        /// the view queue plays later. Buff bars skip pending instances until revealed.
        /// </summary>
        public bool UiPending { get; set; }
        /// <summary>Stack/duration UI waits for a queued card's impact; logic is already updated.</summary>
        public bool UiRefreshPending { get; set; }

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
            if (SkipNextTick)
            {
                // Applied after this round's player turn: the round is not "one of ours" yet.
                SkipNextTick = false;
                return false;
            }
            RemainingDuration--;
            return RemainingDuration == 0;
        }

        /// <summary>
        /// 這個實例的數值倍率(千分比,1000 = 不變),由施加它的詞條決定:
        /// Slot 2 引擎放大 Slot 1 的狀態、Slot 3 共鳴放大 Slot 3 的狀態。
        /// 有數值的狀態用 <see cref="Boosted"/> 讀。
        /// </summary>
        public int ValueBoostPermille { get; private set; } = 1000;

        /// <summary>重複施加時保留較高的倍率。</summary>
        public void RaiseValueBoost(int permille)
        {
            if (permille > ValueBoostPermille) ValueBoostPermille = permille;
        }

        public int Boosted(int value) =>
            ValueBoostPermille == 1000 ? value : NumberModifyMath.ScalePermille(value, ValueBoostPermille);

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
