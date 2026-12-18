using Mustaverse.DEAL.Blocks;
using System;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 檢查卡張數條件 (card count). 比較「目前檢查清單有幾張」與門檻 ——
    /// 放在其他篩選條件之後,就是「同花色至少 4 張」;單獨使用並以出牌區為
    /// ConditionCheckTarget,就是「出牌 ≤ 3 張時」這類精簡出牌詞條。
    ///
    /// 只讀不改:成立時清單原封不動交給效果,不成立時清空(與其他篩選條件一致)。
    /// </summary>
    [CreateAssetMenu(fileName = "CheckCardCountCondition", menuName = "DEAL/Modifier/Condition/Card Count")]
    [Serializable]
    [DealBlock(DealBlockIntent.Evaluate,
        "True when the number of checked cards compares as chosen with a threshold, for example at most 3 cards played.",
        "檢查的牌張數與門檻的比較成立時成立，例如出牌不超過 3 張。")]
    public class CheckCardCountCondition : ModifierCondition
    {
        public override string Describe() =>
            DealText.Pick("card count ", "牌數 ") + DealText.Compare(comparison, count);

        [SerializeField] private ComparisonOp comparison = ComparisonOp.LessThanOrEqual;
        [SerializeField] private int count = 3;

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            int n = checkCards != null ? checkCards.Count : 0;
            bool pass = ComparisonOpExtensions.Compare(comparison, n, count);
            if (!pass) checkCards?.Clear();
            return pass;
        }

#if UNITY_EDITOR
        public void EditorSetup(ComparisonOp op, int threshold)
        {
            comparison = op;
            count = threshold;
        }
#endif
    }
}
