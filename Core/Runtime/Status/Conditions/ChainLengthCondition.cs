using Mustaverse.DEAL.Pattern;
using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// 數字連續長度狀態條件。Reads the "myPatterns" CustomProperty and gates on the
    /// longest NumberChain length (distinct consecutive numbers).
    /// </summary>
    [CreateAssetMenu(fileName = "ChainLengthCondition",
                     menuName = "DEAL/Status/Condition/Chain Length")]
    public class ChainLengthCondition : StatusTriggerCondition
    {
        [Tooltip("Chain-length threshold compared against the longest number chain.")]
        [SerializeField] private int minLength = 3;

        [SerializeField] private ComparisonOp comparison = ComparisonOp.GreaterThanOrEqual;

        public override bool Evaluate(StatusContext ctx)
        {
            var holder = ctx.OwnerAsCardHolder;
            if (holder == null) return false;

            var prop = holder.GetLocalCustomProperty("myPatterns");
            if (prop?.value is not string serialized)
            {
                DealLogger.LogWarning(LogCategory.GameLogic,
                    "ChainLengthCondition: myPatterns property missing or not a string.");
                return false;
            }

            var result = PatternResult.Deserialize(serialized);

            int length = 0;
            if (result.TryGetBest(PatternType.NumberChain, out var chain))
                length = chain.StackCount;

            return ComparisonOpExtensions.Compare(comparison, length, minLength);
        }
    }
}
