using System.Collections.Generic;
using Mustaverse.DEAL.Poker;

namespace Mustaverse.DEAL.Pattern
{
    /// <summary>
    /// DEAL-native, pure-function pattern evaluator. Replaces the PHEval-based
    /// <see cref="HandEvaluator"/> poker path (kept during the dual-write transition).
    ///
    /// 規則 (rules):
    ///  - 無撲克牌限制：重複卡為一等公民，手牌數 1~N 不限，number 範圍由資料決定。
    ///  - 純函式、決定性 (deterministic)：無 RNG、無引擎狀態讀取，空輸入回傳空結果不丟例外。
    ///    Anti-cheat replay via CommandLog depends on this purity.
    /// </summary>
    public static class PatternEvaluator
    {
        /// <summary>Evaluate a list of <see cref="BaseCard"/> by unwrapping each card's CardSO.</summary>
        public static PatternResult Evaluate(IList<BaseCard> cards)
        {
            if (cards == null || cards.Count == 0) return PatternResult.Empty;

            var so = new List<CardSO>(cards.Count);
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] == null) continue;
                var data = cards[i].CardSO;
                if (data == null) continue;
                so.Add(data);
            }
            return Evaluate(so);
        }

        /// <summary>
        /// Evaluate a list of <see cref="CardSO"/>.
        /// Produces one SuitMatch per present suit, one NumberMatch per present number,
        /// and (at most) one NumberChain for the longest consecutive distinct-number run.
        /// </summary>
        public static PatternResult Evaluate(IList<CardSO> cards)
        {
            var matches = new List<PatternMatch>();
            if (cards == null || cards.Count == 0)
                return new PatternResult(matches);

            // ── SuitMatch / NumberMatch counting ───────────────────────────
            // Suit keyed by (int)PokerSuit; Joker/None excluded. Number 0 = invalid.
            var suitCounts = new Dictionary<int, int>();
            var numberCounts = new Dictionary<int, int>();

            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card == null) continue;

                var suit = card.Suit();
                if (suit != GlobalEnum.PokerSuit.Joker && suit != GlobalEnum.PokerSuit.None)
                {
                    int sKey = (int)suit;
                    suitCounts[sKey] = suitCounts.TryGetValue(sKey, out var sc) ? sc + 1 : 1;
                }

                int number = card.Number();
                if (number > 0)
                {
                    numberCounts[number] = numberCounts.TryGetValue(number, out var nc) ? nc + 1 : 1;
                }
            }

            // ── NumberChain: longest run of consecutive DISTINCT numbers (length >= 2) ──
            // Lowest start number wins ties (deterministic). No wrap-around.
            var distinctNumbers = new List<int>(numberCounts.Keys);
            distinctNumbers.Sort();

            int bestStart = 0, bestLength = 0;
            if (distinctNumbers.Count >= 2)
            {
                int runStartIdx = 0;
                for (int i = 1; i <= distinctNumbers.Count; i++)
                {
                    bool consecutive = i < distinctNumbers.Count &&
                                       distinctNumbers[i] == distinctNumbers[i - 1] + 1;
                    if (!consecutive)
                    {
                        int runLength = i - runStartIdx;
                        // Strictly-greater keeps the earliest (lowest-start) run on ties.
                        if (runLength > bestLength)
                        {
                            bestLength = runLength;
                            bestStart = distinctNumbers[runStartIdx];
                        }
                        runStartIdx = i;
                    }
                }
            }

            // ── Assemble matches, ordered by Type asc then Key asc ──────────
            // SuitMatch (Type 0) first.
            AppendSortedCounts(matches, suitCounts, PatternType.SuitMatch);
            // NumberMatch (Type 1) next.
            AppendSortedCounts(matches, numberCounts, PatternType.NumberMatch);

            // NumberChain (Type 2) last; only the single longest chain (length >= 2).
            if (bestLength >= 2)
            {
                int cardCount = 0;
                int chainEnd = bestStart + bestLength - 1;
                foreach (var kv in numberCounts)
                {
                    if (kv.Key >= bestStart && kv.Key <= chainEnd)
                        cardCount += kv.Value;
                }

                matches.Add(new PatternMatch
                {
                    Type = PatternType.NumberChain,
                    Key = bestStart,
                    StackCount = bestLength,
                    CardCount = cardCount,
                });
            }

            return new PatternResult(matches);
        }

        /// <summary>
        /// Append one match per key, sorted by key ascending, with
        /// StackCount == CardCount == count (true for suit/number axes).
        /// </summary>
        private static void AppendSortedCounts(
            List<PatternMatch> matches,
            Dictionary<int, int> counts,
            PatternType type)
        {
            if (counts.Count == 0) return;

            var keys = new List<int>(counts.Keys);
            keys.Sort();
            for (int i = 0; i < keys.Count; i++)
            {
                int key = keys[i];
                int count = counts[key];
                matches.Add(new PatternMatch
                {
                    Type = type,
                    Key = key,
                    StackCount = count,
                    CardCount = count,
                });
            }
        }
    }
}
