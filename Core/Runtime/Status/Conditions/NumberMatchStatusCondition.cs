using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Pattern;
using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// 數字堆疊狀態條件。Reads the "myPatterns" CustomProperty and gates on the
    /// NumberMatch stack count for a chosen / best number.
    /// </summary>
    [CreateAssetMenu(fileName = "NumberMatchStatusCondition",
                     menuName = "DEAL/Status/Condition/Number Match")]
    [DealBlock(DealBlockIntent.Evaluate,
        "For a status: true when, in its owner's evaluated hand, the number of cards sharing a number (a chosen one, or the most common) compares as chosen with a threshold.",
        "狀態用：擁有者評估的那手牌裡，同一點數（指定的，或張數最多的）的張數與門檻比較成立時成立。")]
    public class NumberMatchStatusCondition : StatusTriggerCondition
    {
        public override string Describe() => (requiredNumber > 0
            ? DealText.Pick($"cards of number {requiredNumber} ", $"點數 {requiredNumber} 的張數 ")
            : DealText.Pick("cards of the most common number ", "張數最多的點數 ")) + DealText.Compare(comparison, minStack);

        [Tooltip("Number to inspect. 0 = use the best (most-stacked) number.")]
        [SerializeField] private int requiredNumber = 0;

        [Tooltip("Stack threshold compared against the number's card count.")]
        [SerializeField] private int minStack = 2;

        [SerializeField] private ComparisonOp comparison = ComparisonOp.GreaterThanOrEqual;

        public override bool Evaluate(StatusContext ctx)
        {
            var holder = ctx.OwnerAsCardHolder;
            if (holder == null) return false;

            var prop = holder.GetLocalCustomProperty("myPatterns");
            if (prop?.value is not string serialized)
            {
                DealLogger.LogWarning(LogCategory.GameLogic,
                    "NumberMatchStatusCondition: myPatterns property missing or not a string.");
                return false;
            }

            var result = PatternResult.Deserialize(serialized);

            int stack = 0;
            if (requiredNumber <= 0)
            {
                if (result.TryGetBest(PatternType.NumberMatch, out var best))
                    stack = best.StackCount;
            }
            else if (result.TryGet(PatternType.NumberMatch, requiredNumber, out var match))
            {
                stack = match.StackCount;
            }

            return ComparisonOpExtensions.Compare(comparison, stack, minStack);
        }
    }
}
