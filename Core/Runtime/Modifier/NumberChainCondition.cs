using Mustaverse.DEAL.Blocks;
using System;
using Mustaverse.DEAL.Poker;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Pattern;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 數字連續條件 (NumberChain). 通過條件：手牌中最長連續數字串 (consecutive distinct numbers)
    /// 的長度 &gt;= minLength。取代傳統 straight，任意長度 &gt;= 2。
    /// 成功時將 checkCards 過濾為落在該連續串內的卡片 (含重複數字)。
    ///
    /// Uses <see cref="PatternEvaluator"/> on the card list handed in, not engine state.
    /// </summary>
    [CreateAssetMenu(fileName = "NumberChainCondition",
                     menuName = "DEAL/Modifier/Condition/Number Chain")]
    [Serializable]
    [DealBlock(DealBlockIntent.Evaluate,
        "Looks only at the cards handed to this trait: true when they hold a run of consecutive numbers of the chosen length, and narrows the effect's targets to that run.",
        "只看交給這個特性的牌：裡面有達到指定長度的連號時成立，並把效果的目標縮小成連號裡的牌。")]
    public partial class NumberChainCondition : ModifierCondition
    {
        public override string Describe() =>
            DealText.Pick($"a run of at least {minLength} consecutive numbers", $"連號至少 {minLength} 張");

        [Tooltip("Minimum chain length (distinct consecutive numbers) for the condition to pass.")]
        [SerializeField] private int minLength = 3;

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            if (checkCards == null || checkCards.Count == 0) return false;

            var result = PatternEvaluator.Evaluate(checkCards);
            if (!result.TryGetBest(PatternType.NumberChain, out var chain) ||
                chain.StackCount < minLength)
            {
                checkCards.Clear();
                return false;
            }

            // Filter to cards whose number falls inside the winning chain
            // [Key, Key + StackCount - 1] — duplicates included.
            int chainStart = chain.Key;
            int chainEnd = chain.Key + chain.StackCount - 1;
            checkCards.RemoveAll(card =>
            {
                var so = card?.CardSO;
                if (so == null) return true;
                int number = so.Number();
                return number < chainStart || number > chainEnd;
            });
            return true;
        }
    }
}
