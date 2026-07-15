using Mustaverse.DEAL.Combatant;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Context passed to StatusSO lifecycle methods.
    /// Provides access to the instance state, manager, counters, and game systems.
    /// </summary>
    public class StatusContext
    {
        /// <summary>The runtime status instance being processed.</summary>
        public StatusInstance Instance { get; set; }

        /// <summary>The StatusManager (for adding/removing other statuses).</summary>
        public StatusManager Manager { get; set; }

        /// <summary>Battle-wide counters (flush count, etc.).</summary>
        public BattleCounter BattleCounter { get; set; }

        /// <summary>Who has this status. Use <see cref="OwnerAsCardHolder"/> when CustomProperty access is required.</summary>
        public ICombatant Owner => Instance?.Owner;

        /// <summary>Owner downcast to CardHolder when the status is attached to a card-holding actor (player deck etc). Null for CombatantEntity-backed owners.</summary>
        public CardHolder OwnerAsCardHolder => Instance?.OwnerAsCardHolder;

        /// <summary>The card that created this status.</summary>
        public BaseCard SourceCard => Instance?.SourceCard;

        /// <summary>Access to the FSM for properties.</summary>
        public DealFSM FSM { get; set; }

        // Convenience accessors
        public int Stacks => Instance?.CurrentStacks ?? 0;
        public int RemainingDuration => Instance?.RemainingDuration ?? 0;
    }
}
