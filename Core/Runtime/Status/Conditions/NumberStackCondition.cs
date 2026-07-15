using Mustaverse.DEAL.Pattern;
using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// 數字堆疊狀態條件。Reads the "myPatterns" CustomProperty and gates on the
    /// NumberMatch stack count for a chosen / best number.
    /// </summary>
    [CreateAssetMenu(fileName = "NumberStackCondition",
                     menuName = "DEAL/Status/Condition/Number Stack")]
    public class NumberStackCondition : StatusTriggerCondition
    {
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
                    "NumberStackCondition: myPatterns property missing or not a string.");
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
