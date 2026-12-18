using System;
using System.Collections.Generic;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 持有者屬性門檻條件:某個整數數值與固定數字比較(「能量 ≥ 2」)。
    /// <see cref="HolderPropertyRatioCondition"/> 比的是佔上限的百分比,這個比的是數值本身。
    ///
    /// 唯讀遊戲狀態,不動檢查清單;預覽與結算讀到的是同一個值。
    /// </summary>
    [CreateAssetMenu(fileName = "HolderPropertyCondition", menuName = "DEAL/Modifier/Condition/Holder Property")]
    [Serializable]
    [DealBlock(DealBlockIntent.Data,
        "True when a whole-number value on the chosen player or pile, such as energy, compares as chosen with a fixed number.",
        "指定對象身上的某個整數數值（例如能量）與設定的數字比較成立時成立。",
        Notes = "It gates the card's effects, not whether the card may be played; to block the play itself, put CompareValueCondition on the flow. A value that was never set counts as 0.",
        NotesZh = "它決定的是卡片效果會不會發動，不是這張牌能不能打出；要擋住出牌，請在流程上用 CompareValueCondition。從沒設定過的數值視為 0。")]
    public class HolderPropertyCondition : ModifierCondition
    {
        public override string Describe() =>
            DealText.Pick($"{DealText.Actor(holder)}'s {valueKey} {DealText.Symbol(comparison)} {threshold}",
                          $"{DealText.Actor(holder)}的 {valueKey} {DealText.Symbol(comparison)} {threshold}");

        [SerializeField] private ActionActorParams holder = new ActionActorParams { type = ActionActor.LocalPlayer };
        [Tooltip("First: only the first chosen holder. Any: one passing holder is enough. All: every holder must pass.")]
        [SerializeField] private HolderPropertyRatioCondition.HolderMatch match = HolderPropertyRatioCondition.HolderMatch.First;
        [Tooltip("Name of the whole-number value to read, e.g. Energy.")]
        [SerializeField] private string valueKey = "Energy";
        [SerializeField] private ComparisonOp comparison = ComparisonOp.GreaterThanOrEqual;
        [SerializeField] private int threshold = 1;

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
                if (!TryRead(h, out int value)) continue;
                bool ok = ComparisonOpExtensions.Compare(comparison, value, threshold);
                if (match == HolderPropertyRatioCondition.HolderMatch.First) return ok;
                if (ok) any = true;
                else if (match == HolderPropertyRatioCondition.HolderMatch.All) return false;
            }
            return any;
        }

        /// <summary>沒設定過的數值讀成 0;設定了但不是整數則讀不到。</summary>
        private bool TryRead(CardHolder h, out int value)
        {
            value = 0;
            var property = h.GetCustomProperty(valueKey);
            if (property == null) return true;
            if (property.type != GlobalEnum.PropertyType.Int) return false;
            value = (int)property.value;
            return true;
        }

#if UNITY_EDITOR
        public void EditorSetup(ActionActor actor, HolderPropertyRatioCondition.HolderMatch holderMatch,
                                string value, ComparisonOp op, int number)
        {
            holder = new ActionActorParams { type = actor };
            match = holderMatch;
            valueKey = value;
            comparison = op;
            threshold = number;
        }
#endif
    }
}
