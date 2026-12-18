using Mustaverse.DEAL.Blocks;
using System;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 戰鬥計數條件 —— 狀態系統的 <see cref="BattleCounterStatusCondition"/> 的特性版。
    /// 讀 <see cref="StatusManager.BattleCounter"/>(例:<c>rounds_played</c>、
    /// <c>cards_discarded</c>、<c>flush_count</c>),給「開場前 2 回合」「棄過 3 張以上」
    /// 這類節奏型詞條用。
    ///
    /// <see cref="modulo"/> &gt; 1 時先取餘數再比較,「每第 3 回合」=
    /// rounds_played % 3 == 0。沒有 StatusManager(單元測試)時以 0 計算。
    /// </summary>
    [CreateAssetMenu(fileName = "BattleCounterCondition", menuName = "DEAL/Modifier/Condition/Battle Counter")]
    [Serializable]
    [DealBlock(DealBlockIntent.Status,
        "For a card trait: true when a named battle counter (rounds played, cards discarded and so on) compares as chosen with a threshold; can check every Nth.",
        "卡片特性用：指定的戰鬥計數（已打回合數、棄牌數等）與門檻比較成立時成立，也可設成每第 N 次。")]
    public class BattleCounterCondition : ModifierCondition
    {
        public override string Describe() => modulo > 1
            ? DealText.Pick($"counter {counterKey} mod {modulo} ", $"計數 {counterKey} 除以 {modulo} 的餘數 ") + DealText.Compare(comparison, threshold)
            : DealText.Pick($"counter {counterKey} ", $"計數 {counterKey} ") + DealText.Compare(comparison, threshold);

        [SerializeField] private string counterKey = "rounds_played";
        [Tooltip("> 1 時先對計數取餘數再比較(週期性觸發)。")]
        [SerializeField] private int modulo = 0;
        [SerializeField] private ComparisonOp comparison = ComparisonOp.LessThan;
        [SerializeField] private int threshold = 2;

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            int value = ReadCounter(counterKey);
            if (modulo > 1) value %= modulo;
            bool pass = ComparisonOpExtensions.Compare(comparison, value, threshold);
            if (!pass) checkCards?.Clear();
            return pass;
        }

        public static int ReadCounter(string key)
        {
            var manager = StatusManager.Instance;
            return manager != null ? manager.BattleCounter.Get(key) : 0;
        }

#if UNITY_EDITOR
        public void EditorSetup(string key, ComparisonOp op, int value, int mod = 0)
        {
            counterKey = key;
            comparison = op;
            threshold = value;
            modulo = mod;
        }
#endif
    }
}
