using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Condition that checks a BattleCounter value against a threshold.
    /// Example: "only trigger if flush_count >= 1"
    /// </summary>
    [CreateAssetMenu(fileName = "CounterCondition", menuName = "DEAL/Status/Condition/Counter")]
    public class CounterCondition : StatusTriggerCondition
    {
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
