using Mustaverse.DEAL.Blocks;
using System;
using Mustaverse.DEAL.Poker;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 數字相同條件 (NumberMatch). 通過條件：手牌中某數字 (number) 的卡片數 &gt;= minStack。
    /// 取代傳統 pair/trips/quads，無上限。成功時將 checkCards 過濾為該數字的卡片。
    ///
    /// Evaluates the card list handed in, not engine state — usable in editor tests.
    /// </summary>
    [CreateAssetMenu(fileName = "NumberMatchCondition",
                     menuName = "DEAL/Modifier/Condition/Number Match")]
    [Serializable]
    [DealBlock(DealBlockIntent.Evaluate,
        "Looks only at the cards handed to this trait: true when enough share a number (a chosen one, or the most common), and narrows the effect's targets to those cards.",
        "只看交給這個特性的牌：同一點數（指定的，或張數最多的）達到所需張數時成立，並把效果的目標縮小成這些牌。")]
    public partial class NumberMatchCondition : ModifierCondition
    {
        public override string Describe() => requiredNumber > 0
            ? DealText.Pick($"at least {minStack} cards of number {requiredNumber}", $"點數 {requiredNumber} 至少 {minStack} 張")
            : DealText.Pick($"at least {minStack} cards of the same number", $"同點數至少 {minStack} 張");

        [Tooltip("Required number. 0 = any number — picks the most frequent (ties → lowest number).")]
        [SerializeField] private int requiredNumber = 0;

        [Tooltip("Minimum number of cards sharing the number for the condition to pass.")]
        [SerializeField] private int minStack = 2;

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            if (checkCards == null || checkCards.Count == 0) return false;

            // Count cards per number (number 0 = invalid, excluded).
            var counts = new Dictionary<int, int>();
            foreach (var card in checkCards)
            {
                var so = card?.CardSO;
                if (so == null) continue;
                int number = so.Number();
                if (number <= 0) continue;
                counts[number] = counts.TryGetValue(number, out var c) ? c + 1 : 1;
            }

            int target;
            int bestCount;
            if (requiredNumber <= 0)
            {
                // Pick the most-frequent number; ties broken by lowest number.
                target = 0;
                bestCount = 0;
                foreach (var kv in counts)
                {
                    if (kv.Value > bestCount ||
                        (kv.Value == bestCount && (target == 0 || kv.Key < target)))
                    {
                        bestCount = kv.Value;
                        target = kv.Key;
                    }
                }
            }
            else
            {
                target = requiredNumber;
                bestCount = counts.TryGetValue(target, out var c) ? c : 0;
            }

            if (bestCount < minStack || target <= 0)
            {
                checkCards.Clear();
                return false;
            }

            // Filter the buffer to the matching cards.
            checkCards.RemoveAll(card => card?.CardSO == null || card.CardSO.Number() != target);
            return true;
        }
    }
}
