using Mustaverse.DEAL.Blocks;
using System;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Utility;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 機率條件 (chance). 以 <see cref="RNGProvider"/> 的種子亂數擲骰,
    /// <see cref="percent"/>% 機率成立 —— 同一個種子、同樣的出牌順序必得同結果,
    /// 後端可以重放驗證。「20% 機率 MULT ×2」這類爆擊詞條用。
    ///
    /// 預覽(傷害預覽／寶石讀數)絕不擲骰:擲了會吃掉正式結算的亂數、讓重放對不上。
    /// 預覽時回 false 並標記「無法預知」,預覽因此把這個特性的效果算進
    /// UnknownEffects(顯示為下限),而不是假裝它不會發生。
    /// </summary>
    [CreateAssetMenu(fileName = "ChanceCondition", menuName = "DEAL/Modifier/Condition/Chance")]
    [Serializable]
    [DealBlock(DealBlockIntent.Evaluate,
        "True a chosen percentage of the time, rolled with the game's seeded dice so a replay gives the same result.",
        "以指定的百分比機率成立；用遊戲的種子亂數擲骰，重播時結果相同。",
        Notes = "Never rolls during a preview; the preview reports the effect as not knowable in advance.",
        NotesZh = "預覽時不會擲骰，預覽會把這個效果標成事先無法得知。")]
    public class ChanceCondition : ModifierCondition
    {
        public override string Describe() => DealText.Pick($"{percent}% chance", $"{percent}% 機率");

        [Range(0, 100)]
        [SerializeField] private int percent = 25;

        public int Percent => percent;

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            if (percent >= 100) return true;
            if (percent <= 0) return false;

            if (ModifierEvaluationScope.IsPreview)
            {
                ModifierEvaluationScope.MarkUncertain();
                return false;
            }

            var rng = RNGProvider.Instance;
            if (rng == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic,
                    $"ChanceCondition '{name}': RNGProvider not initialized — treating as not triggered.");
                return false;
            }
            return rng.Next(100) < percent;
        }

#if UNITY_EDITOR
        public void EditorSetup(int chancePercent) => percent = Mathf.Clamp(chancePercent, 0, 100);
#endif
    }
}
