using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Condition that checks a BattleCounter value against a threshold.
    /// Example: "only trigger if flush_count >= 1"
    /// </summary>
    [CreateAssetMenu(fileName = "BattleCounterStatusCondition", menuName = "DEAL/Status/Condition/Battle Counter")]
    [DealBlock(DealBlockIntent.Status,
        "For a status: true when a named battle counter compares as chosen with a threshold; BattleCounterCondition is the same test for a card trait.",
        "狀態用：指定的戰鬥計數與門檻比較成立時成立；卡片特性要用同樣的判斷請用 BattleCounterCondition。")]
    public class BattleCounterStatusCondition : StatusTriggerCondition
    {
        public override string Describe() =>
            DealText.Pick($"counter {counterKey} ", $"計數 {counterKey} ") + DealText.Compare(comparison, threshold);

        [SerializeField] private string counterKey = "flush_count";
        [SerializeField] private ComparisonOp comparison = ComparisonOp.GreaterThanOrEqual;
        [SerializeField] private int threshold = 1;

        public override bool Evaluate(StatusContext ctx)
        {
            int value = ctx.BattleCounter.Get(counterKey);
            return Compare(value, threshold);
        }

        private bool Compare(int value, int target)
        {
            switch (comparison)
            {
                case ComparisonOp.Equal:              return value == target;
                case ComparisonOp.NotEqual:            return value != target;
                case ComparisonOp.GreaterThan:         return value > target;
                case ComparisonOp.GreaterThanOrEqual:  return value >= target;
                case ComparisonOp.LessThan:            return value < target;
                case ComparisonOp.LessThanOrEqual:     return value <= target;
                default:                               return false;
            }
        }
    }
}
