using Mustaverse.DEAL.Blocks;
using System;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 持有者屬性比例條件:<c>value / max</c> 的百分比與門檻比較。
    ///
    /// 預設讀 LocalPlayer 的 <c>Health / MaxHealth</c> ——「血量 ≤ 50% 時」的背水詞條、
    /// 「滿血時」的穩定詞條。指向 SystemDeck 就是敵人(legacy 鏡像的 Health 屬性),
    /// <see cref="match"/> 決定多個持有者時是看第一個、任一個還是全部(「任一敵人殘血 ≤ 30%」)。
    ///
    /// 唯讀遊戲狀態,不動檢查清單;預覽與結算讀到的是同一個值。
    /// </summary>
    [CreateAssetMenu(fileName = "HolderPropertyRatioCondition", menuName = "DEAL/Modifier/Condition/Holder Property Ratio")]
    [Serializable]
    [DealBlock(DealBlockIntent.Data,
        "True when a value as a percentage of its maximum on the chosen player or pile (health by default) compares as chosen with a threshold.",
        "指定對象的某個數值佔上限的百分比（預設是血量）與門檻的比較成立時成立。")]
    public class HolderPropertyRatioCondition : ModifierCondition
    {
        public override string Describe() =>
            DealText.Pick($"{DealText.Actor(holder)}'s {valueKey} {DealText.Symbol(comparison)} {percent}% of {maxKey}",
                          $"{DealText.Actor(holder)}的 {valueKey} {DealText.Symbol(comparison)} {maxKey} 的 {percent}%");

        public enum HolderMatch { First, Any, All }

        [SerializeField] private ActionActorParams holder = new ActionActorParams { type = ActionActor.LocalPlayer };
        [SerializeField] private HolderMatch match = HolderMatch.First;
        [SerializeField] private string valueKey = "Health";
        [SerializeField] private string maxKey = "MaxHealth";
        [SerializeField] private ComparisonOp comparison = ComparisonOp.LessThanOrEqual;
        [Range(0, 100)]
        [SerializeField] private int percent = 50;

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            bool pass = Evaluate();
            if (!pass) checkCards?.Clear();
            return pass;
        }

        private bool Evaluate()
        {
            var fsm = ModifierEvaluationScope.Fsm != null
                ? ModifierEvaluationScope.Fsm
                : DealEngine.Instance != null ? DealEngine.Instance.StateMachineComponent : null;
            if (fsm == null) return false;

            var holders = fsm.GetActorDeck(holder);
            if (holders == null || holders.Length == 0) return false;

            bool any = false;
            foreach (var h in holders)
            {
                if (h == null) continue;
                if (!TryReadPercent(h, out int pct)) continue;
                bool ok = ComparisonOpExtensions.Compare(comparison, pct, percent);
                if (match == HolderMatch.First) return ok;
                if (ok) any = true;
                else if (match == HolderMatch.All) return false;
            }
            return any;
        }

        /// <summary>value / max × 100,無條件捨去。max ≤ 0 視為讀不到。</summary>
        private bool TryReadPercent(CardHolder h, out int pct)
        {
            pct = 0;
            var v = h.GetCustomProperty(valueKey);
            var m = h.GetCustomProperty(maxKey);
            if (v == null || m == null || v.type != GlobalEnum.PropertyType.Int || m.type != GlobalEnum.PropertyType.Int)
                return false;
            int max = (int)m.value;
            if (max <= 0) return false;
            pct = RatioPercent((int)v.value, max);
            return true;
        }

        public static int RatioPercent(int value, int max) =>
            max <= 0 ? 0 : (int)((long)Mathf.Max(0, value) * 100 / max);

#if UNITY_EDITOR
        public void EditorSetup(ActionActor actor, HolderMatch holderMatch, ComparisonOp op, int pct,
                                string value = "Health", string max = "MaxHealth")
        {
            holder = new ActionActorParams { type = actor };
            match = holderMatch;
            comparison = op;
            percent = pct;
            valueKey = value;
            maxKey = max;
        }
#endif
    }
}
