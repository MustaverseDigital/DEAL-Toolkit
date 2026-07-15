using System;
using Mustaverse.DEAL.Poker;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 花色相同條件 (SuitMatch). 通過條件：手牌中某花色 (suit) 的卡片數 &gt;= minStack。
    /// 成功時將 checkCards 過濾為該花色的卡片，讓下游效果可依張數計算堆疊。
    ///
    /// Evaluates the card list handed in (selected/played cards), not engine state,
    /// so it stays usable in editor tests.
    /// </summary>
    [CreateAssetMenu(fileName = "SuitMatchCondition",
                     menuName = "DEAL/Modifier/Condition/Suit Match")]
    [Serializable]
    public class SuitMatchCondition : ModifierCondition
    {
        [Tooltip("Required suit. None = any suit — picks the most-stacked.")]
        [SerializeField] private GlobalEnum.PokerSuit requiredSuit = GlobalEnum.PokerSuit.None;

        [Tooltip("Minimum number of cards sharing the suit for the condition to pass.")]
        [SerializeField] private int minStack = 1;

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            if (checkCards == null || checkCards.Count == 0) return false;

            // Count cards per suit (Joker/None excluded as a matchable suit).
            var counts = new Dictionary<GlobalEnum.PokerSuit, int>();
            foreach (var card in checkCards)
            {
                var so = card?.CardSO;
                if (so == null) continue;
                var suit = so.Suit();
                if (suit == GlobalEnum.PokerSuit.Joker || suit == GlobalEnum.PokerSuit.None) continue;
                counts[suit] = counts.TryGetValue(suit, out var c) ? c + 1 : 1;
            }

            GlobalEnum.PokerSuit target;
            int bestCount;
            if (requiredSuit == GlobalEnum.PokerSuit.None)
            {
                // Pick the most-stacked suit; ties broken by lowest enum value.
                target = GlobalEnum.PokerSuit.None;
                bestCount = 0;
                foreach (var kv in counts)
                {
                    if (kv.Value > bestCount ||
                        (kv.Value == bestCount && (int)kv.Key < (int)target))
                    {
                        bestCount = kv.Value;
                        target = kv.Key;
                    }
                }
            }
            else
            {
                target = requiredSuit;
                bestCount = counts.TryGetValue(target, out var c) ? c : 0;
            }

            if (bestCount < minStack || target == GlobalEnum.PokerSuit.None)
            {
                checkCards.Clear();
                return false;
            }

            // Filter the buffer to the matching cards.
            checkCards.RemoveAll(card => card?.CardSO == null || card.CardSO.Suit() != target);
            return true;
        }
    }
}
