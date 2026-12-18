using System;
using System.Collections.Generic;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.CardTrait;
using UnityEngine;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>
    /// Scores cards through a table from card number to points, so a game can say "face cards are
    /// worth 10" without giving every card asset its own score.
    ///
    /// A table row may carry a second value. When the total goes over <see cref="limit"/>, rows with a
    /// second value switch to it — as few cards as possible, largest drop first — until the total fits
    /// or nothing is left to switch. That is the ace of twenty-one: 11, or 1 when 11 would bust.
    /// </summary>
    [CreateAssetMenu(fileName = "NumberTableCounter", menuName = "DEAL/Scoring/Counter/Number Table")]
    [DealBlock(DealBlockIntent.Score,
        "Adds up the cards through a table from card number to points; a number can have a second value used when the total would pass a limit, like an ace as 11 or 1.",
        "依「點數 → 分數」的對照表把牌加總；某個點數可以有第二個分數，總和會超過上限時改用它，例如 A 算 11 或 1。",
        Notes = "A number missing from the table counts as itself. With a limit of 0 the second value is never used.",
        NotesZh = "對照表裡沒有的點數，分數就是點數本身。上限填 0 時不會使用第二個分數。")]
    public class NumberTableCounterSO : ScoreCounterSO
    {
        [Serializable]
        public struct Entry
        {
            [Tooltip("The card number this row is for (ace 1 … king 13).")]
            public int number;
            [Tooltip("Points a card with this number is worth.")]
            public int value;
            [Tooltip("Tick when this number may count as a second value instead.")]
            public bool hasSecondValue;
            [Tooltip("The second value, used only when the total would pass the limit.")]
            public int secondValue;
        }

        [Tooltip("Name of the number trait on the cards. The standard deck uses PokerNumber.")]
        [SerializeField] private string numberTraitName = "PokerNumber";
        [Tooltip("One row per card number that is not simply worth its own number.")]
        [SerializeField] private Entry[] table = Array.Empty<Entry>();
        [Tooltip("The total the second values try to stay within (21 for twenty-one). 0 = never use second values.")]
        [SerializeField] private int limit;

        public override int Count(BaseCard[] cards, int[] counterParams)
        {
            var total = 0;
            List<int> drops = null;

            foreach (var card in cards)
            {
                if (card == null || card.CardSO == null) continue;
                var number = NumberOf(card.CardSO);
                if (!TryFind(number, out var entry))
                {
                    total += number;
                    continue;
                }

                total += entry.value;
                if (entry.hasSecondValue && entry.value > entry.secondValue)
                {
                    drops ??= new List<int>();
                    drops.Add(entry.value - entry.secondValue);
                }
            }

            if (limit > 0 && drops != null && total > limit)
            {
                drops.Sort((a, b) => b.CompareTo(a));
                foreach (var drop in drops)
                {
                    if (total <= limit) break;
                    total -= drop;
                }
            }

            return total;
        }

        private int NumberOf(CardSO card)
        {
            var info = card.Traits?.GetByName(numberTraitName) as TraitInfo<NumberTrait>;
            return info ? info.Trait.Number : 0;
        }

        private bool TryFind(int number, out Entry entry)
        {
            if (table != null)
            {
                foreach (var row in table)
                {
                    if (row.number != number) continue;
                    entry = row;
                    return true;
                }
            }
            entry = default;
            return false;
        }
    }
}
