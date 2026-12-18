namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Shared comparison helper for <see cref="ComparisonOp"/>, so pattern status
    /// conditions don't each re-implement the switch (mirrors BattleCounterStatusCondition's logic).
    /// </summary>
    public static class ComparisonOpExtensions
    {
        public static bool Compare(ComparisonOp op, int value, int target)
        {
            switch (op)
            {
                case ComparisonOp.Equal:               return value == target;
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
