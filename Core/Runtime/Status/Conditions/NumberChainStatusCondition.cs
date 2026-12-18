using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Pattern;
using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// 數字連續長度狀態條件。Reads the "myPatterns" CustomProperty and gates on the
    /// longest NumberChain length (distinct consecutive numbers).
    /// </summary>
    [CreateAssetMenu(fileName = "NumberChainStatusCondition",
                     menuName = "DEAL/Status/Condition/Number Chain")]
    [DealBlock(DealBlockIntent.Evaluate,
        "For a status: true when the longest run of consecutive numbers in its owner's evaluated hand compares as chosen with a length.",
        "狀態用：擁有者評估的那手牌裡最長的連號長度與門檻比較成立時成立。")]
    public class NumberChainStatusCondition : StatusTriggerCondition
    {
        public override string Describe() =>
            DealText.Pick("longest run ", "最長連號 ") + DealText.Compare(comparison, minLength);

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
                    "NumberChainStatusCondition: myPatterns property missing or not a string.");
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
