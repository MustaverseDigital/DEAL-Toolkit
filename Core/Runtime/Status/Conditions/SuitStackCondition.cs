using Mustaverse.DEAL.Pattern;
using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// 花色堆疊狀態條件。Reads the "myPatterns" CustomProperty (set each scoring pass
    /// by CombineEvalScoreAction via <see cref="PatternResult.Serialize"/>) and gates on
    /// the SuitMatch stack count for a chosen / best suit.
    ///
    /// 鏡像 HandRankCondition 的 holder-property 讀取方式。
    /// </summary>
    [CreateAssetMenu(fileName = "SuitStackCondition",
                     menuName = "DEAL/Status/Condition/Suit Stack")]
    public class SuitStackCondition : StatusTriggerCondition
    {
        [Tooltip("Suit to inspect. None = use the best (most-stacked) suit.")]
        [SerializeField] private GlobalEnum.PokerSuit requiredSuit = GlobalEnum.PokerSuit.None;

        [Tooltip("Stack threshold compared against the suit's card count.")]
        [SerializeField] private int minStack = 1;

        [SerializeField] private ComparisonOp comparison = ComparisonOp.GreaterThanOrEqual;

        public override bool Evaluate(StatusContext ctx)
        {
            // myPatterns is a player-scoring property on the LocalPlayer CardHolder.
            // CombatantEntity owners (enemies) never have patterns → fail-fast.
            var holder = ctx.OwnerAsCardHolder;
            if (holder == null) return false;

            var prop = holder.GetLocalCustomProperty("myPatterns");
            if (prop?.value is not string serialized)
            {
                DealLogger.LogWarning(LogCategory.GameLogic,
                    "SuitStackCondition: myPatterns property missing or not a string.");
                return false;
            }

            var result = PatternResult.Deserialize(serialized);

            int stack = 0;
            if (requiredSuit == GlobalEnum.PokerSuit.None)
            {
                if (result.TryGetBest(PatternType.SuitMatch, out var best))
                    stack = best.StackCount;
            }
            else if (result.TryGet(PatternType.SuitMatch, (int)requiredSuit, out var match))
            {
                stack = match.StackCount;
            }

            return ComparisonOpExtensions.Compare(comparison, stack, minStack);
        }
    }
}
