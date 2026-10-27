using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// StatusTriggerCondition that passes when the owner's current-round hand is a
    /// Flush (or Straight/Royal Flush) of a specific suit. Reads the "myFlushSuit"
    /// string CustomProperty set by CombineEvalScoreAction each scoring pass; that
    /// property is empty when the hand isn't a flush-family.
    ///
    /// Typical use: statuses that only tick while the played hand is a flush
    /// of one specific suit (per-suit flush gates).
    /// </summary>
    [CreateAssetMenu(fileName = "SuitFlushCondition",
                     menuName = "DEAL/Status/Condition/Suit Flush")]
    public class SuitFlushCondition : StatusTriggerCondition
    {
        [Tooltip("Required flush suit. Compared against the owner's myFlushSuit " +
                 "property (empty when the round's hand isn't a flush).")]
        [SerializeField] private GlobalEnum.PokerSuit requiredSuit = GlobalEnum.PokerSuit.Heart;

        [Tooltip("If true, trigger when the suit does NOT match (invert).")]
        [SerializeField] private bool invert = false;

        public override bool Evaluate(StatusContext ctx)
        {
            // myFlushSuit is a player-scoring property written to a CardHolder's
            // CustomProperty bag — only meaningful when the status owner is a
            // card-holding actor (LocalPlayer deck). CombatantEntity owners
            // (enemies) never have a flush, so fail-fast.
            var holder = ctx.OwnerAsCardHolder;
            if (holder == null) return false;

            var prop = holder.GetCustomProperty("myFlushSuit");
            var current = prop?.value as string;

            bool matches = !string.IsNullOrEmpty(current) &&
                           string.Equals(current, requiredSuit.ToString(),
                                         System.StringComparison.OrdinalIgnoreCase);
            return invert ? !matches : matches;
        }
    }
}
