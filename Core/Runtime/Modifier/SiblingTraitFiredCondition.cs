using Mustaverse.DEAL.Blocks;
using System;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 詞條連動條件:看「同一張卡上、這次結算中排在前面的特性」有沒有觸發。
    ///
    /// - <see cref="Mode.PrimaryFired"/>:主詞條(卡片資產本身的特性)有觸發 —— 「共鳴」詞條。
    /// - <see cref="Mode.PrimaryNotFired"/>:主詞條沒觸發 —— 「保底」詞條,條件沒湊到時補一點。
    /// - <see cref="Mode.AnyOtherFired"/>:前面任一特性有觸發(至少 <see cref="minCount"/> 個)。
    ///
    /// 走訪順序是主詞條 → 第二 → 第三,所以第二詞條看得到主詞條,第三詞條看得到
    /// 主詞條與第二詞條;同 phase 才看得到(ApplyBeforeEndOfTurn 與 ApplyOnEndOfTurn 各自一輪)。
    /// 在 <see cref="ModifierEvaluationScope"/> 之外(沒有卡片在結算)一律不成立。
    /// </summary>
    [CreateAssetMenu(fileName = "SiblingTraitFiredCondition", menuName = "DEAL/Modifier/Condition/Sibling Trait Fired")]
    [Serializable]
    [DealBlock(DealBlockIntent.Evaluate,
        "True depending on whether earlier traits on the same card fired in this scoring: the main trait fired, did not fire, or any other fired.",
        "看同一張卡上排在前面的特性這次有沒有觸發：主特性有觸發、沒觸發，或任一其他特性有觸發。")]
    public class SiblingTraitFiredCondition : ModifierCondition
    {
        public override string Describe()
        {
            switch (mode)
            {
                case Mode.PrimaryFired: return DealText.Pick("the main trait fired", "主特性有觸發");
                case Mode.PrimaryNotFired: return DealText.Pick("the main trait did not fire", "主特性沒有觸發");
                default: return DealText.Pick($"at least {minCount} earlier trait(s) fired", $"前面至少 {minCount} 個特性有觸發");
            }
        }

        public enum Mode
        {
            PrimaryFired,
            PrimaryNotFired,
            AnyOtherFired,
        }

        [SerializeField] private Mode mode = Mode.PrimaryFired;
        [Tooltip("AnyOtherFired:至少要有幾個其他特性觸發。")]
        [SerializeField] private int minCount = 1;

        public Mode CheckMode => mode;

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            bool pass = Evaluate(modifierTrait);
            if (!pass) checkCards?.Clear();
            return pass;
        }

        private bool Evaluate(ModifierTrait self)
        {
            if (!ModifierEvaluationScope.IsOpen) return false;
            var fired = ModifierEvaluationScope.FiredOnCurrentCard;

            int primary = 0, others = 0;
            for (int i = 0; i < fired.Count; i++)
            {
                if (ReferenceEquals(fired[i].Trait, self)) continue;
                others++;
                if (fired[i].IsBaseTrait) primary++;
            }

            switch (mode)
            {
                case Mode.PrimaryFired: return primary > 0;
                case Mode.PrimaryNotFired: return primary == 0;
                case Mode.AnyOtherFired: return others >= Mathf.Max(1, minCount);
                default: return false;
            }
        }

#if UNITY_EDITOR
        public void EditorSetup(Mode checkMode, int min = 1)
        {
            mode = checkMode;
            minCount = min;
        }
#endif
    }
}
