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
    ///
    /// V2 (gameplay-v2, additive group scoring): every match is ONE GROUP.
    ///  - SuitMatch: one group per present suit (stack = card count).
    ///  - NumberMatch: one group per present number (7,7,7 = ONE group at stack 3,
    ///    never multiple pairs).
    ///  - NumberChain: run peeling — repeatedly extract every maximal consecutive
    ///    distinct-number run (length >= 2), one group per multiplicity
    ///    (min count across the run), subtract, repeat. 7,7,8,8,9,9 → two 7-8-9
    ///    groups; 7,7,8,8,9,9,10 → one 7-10 group then one 7-9 group.
    ///  - ExactMatch: one group per (number, suit) with count >= 2 (identical cards).
    ///  - SuitChain: per suit, same run peeling over that suit's numbers.
    /// Groups of different types deliberately overlap (a ♠7♠8♠9 contributes to
    /// SuitMatch, NumberChain AND SuitChain); groups of the SAME type never share
    /// a card (peeling / per-key grouping guarantees it).
    /// </summary>
    public static class PatternEvaluator
    {
        /// <summary>Runs below this length are not emitted (config gates scoring higher).</summary>
        private const int MinRunLength = 2;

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
        /// Evaluate a list of <see cref="CardSO"/>. Produces one match per group
        /// (see class doc), ordered by Type asc, then Key asc, then StackCount desc.
        /// </summary>
        public static PatternResult Evaluate(IList<CardSO> cards)
        {
            var matches = new List<PatternMatch>();
            if (cards == null || cards.Count == 0)
                return new PatternResult(matches);

            // ── Counting pass ──────────────────────────────────────────────
            // Suit keyed by (int)PokerSuit; Joker/None excluded. Number 0 = invalid.
            var suitCounts = new Dictionary<int, int>();
            var numberCounts = new Dictionary<int, int>();
            var exactCounts = new Dictionary<int, int>();          // ComposeKey(number, suit)
            var perSuitNumberCounts = new Dictionary<int, Dictionary<int, int>>(); // suit → number → count

            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card == null) continue;

                var suit = card.Suit();
                bool suitValid = suit != GlobalEnum.PokerSuit.Joker && suit != GlobalEnum.PokerSuit.None;
                int number = card.Number();
                bool numberValid = number > 0;

                if (suitValid)
                {
                    int sKey = (int)suit;
                    suitCounts[sKey] = suitCounts.TryGetValue(sKey, out var sc) ? sc + 1 : 1;
                }

                if (numberValid)
                {
                    numberCounts[number] = numberCounts.TryGetValue(number, out var nc) ? nc + 1 : 1;
                }

                if (suitValid && numberValid)
                {
                    int eKey = PatternMatch.ComposeKey(number, (int)suit);
                    exactCounts[eKey] = exactCounts.TryGetValue(eKey, out var ec) ? ec + 1 : 1;

                    if (!perSuitNumberCounts.TryGetValue((int)suit, out var perNumber))
                    {
                        perNumber = new Dictionary<int, int>();
                        perSuitNumberCounts[(int)suit] = perNumber;
                    }
                    perNumber[number] = perNumber.TryGetValue(number, out var pc) ? pc + 1 : 1;
                }
            }

            // ── Assemble matches, ordered by Type asc then Key asc ──────────
            AppendSortedCounts(matches, suitCounts, PatternType.SuitMatch, minCount: 1);
            AppendSortedCounts(matches, numberCounts, PatternType.NumberMatch, minCount: 1);

            // NumberChain (Type 2): run peeling over the full number multiset.
            var chains = new List<PatternMatch>();
            PeelRuns(numberCounts, PatternType.NumberChain, keyOffsetSuit: -1, chains);
            SortGroups(chains);
            matches.AddRange(chains);

            // ExactMatch (Type 3): identical cards, count >= 2 only.
            AppendSortedCounts(matches, exactCounts, PatternType.ExactMatch, minCount: 2);

            // SuitChain (Type 4): peel runs per suit, then order across suits.
            var suitChains = new List<PatternMatch>();
            foreach (var kv in perSuitNumberCounts)
            {
                PeelRuns(kv.Value, PatternType.SuitChain, keyOffsetSuit: kv.Key, suitChains);
            }
            SortGroups(suitChains);
            matches.AddRange(suitChains);

            return new PatternResult(matches);
        }

        /// <summary>The number an Ace is stored as in card data.</summary>
        private const int AceLow = 1;
        /// <summary>The virtual high value an Ace may play as in chains (…Q,K,A).</summary>
        private const int AceHigh = 14;

        /// <summary>
        /// Run peeling over a number→count multiset (MUTATES a copy, not the input):
        /// each pass finds every maximal consecutive run (length >= MinRunLength) over
        /// the remaining distinct numbers, emits it once per multiplicity (min count
        /// across the run), subtracts, and repeats until no run remains.
        /// Key = startNumber (NumberChain) or ComposeKey(startNumber, suit) (SuitChain).
        ///
        /// Ace plays LOW or HIGH (A-2-3 and Q-K-A both count) with a SHARED budget —
        /// one physical Ace serves one run. When runs compete for aces within a pass,
        /// allocation is deterministic: longer run first, then higher start (design
        /// decision: with A,2,3,Q,K and one Ace, Q-K-A wins).
        /// </summary>
        private static void PeelRuns(
            Dictionary<int, int> numberCountsSource,
            PatternType type,
            int keyOffsetSuit,
            List<PatternMatch> output)
        {
            if (numberCountsSource.Count == 0) return;

            var counts = new Dictionary<int, int>(numberCountsSource);
            int aceBudget = counts.TryGetValue(AceLow, out var aces) ? aces : 0;

            int EffectiveCount(int n) =>
                (n == AceLow || n == AceHigh) ? aceBudget
                : counts.TryGetValue(n, out var c) ? c : 0;

            while (true)
            {
                // Distinct numbers still available; aces appear as BOTH 1 and 14.
                var distinct = new List<int>();
                foreach (var kv in counts)
                {
                    if (kv.Key != AceLow && kv.Value > 0) distinct.Add(kv.Key);
                }
                if (aceBudget > 0)
                {
                    distinct.Add(AceLow);
                    distinct.Add(AceHigh);
                }
                if (distinct.Count < MinRunLength) break;
                distinct.Sort();

                // Collect this pass's maximal runs, then allocate deterministically:
                // longer first, then higher start — so runs sharing the ace budget
                // resolve the same way every time.
                var runs = new List<(int start, int end)>();
                int runStartIdx = 0;
                for (int i = 1; i <= distinct.Count; i++)
                {
                    bool consecutive = i < distinct.Count && distinct[i] == distinct[i - 1] + 1;
                    if (consecutive) continue;
                    int runLength = i - runStartIdx;
                    if (runLength >= MinRunLength)
                    {
                        runs.Add((distinct[runStartIdx], distinct[i - 1]));
                    }
                    runStartIdx = i;
                }
                if (runs.Count == 0) break;

                runs.Sort((a, b) =>
                {
                    int byLen = (b.end - b.start).CompareTo(a.end - a.start);
                    return byLen != 0 ? byLen : b.start.CompareTo(a.start);
                });

                bool emittedAny = false;
                foreach (var (start, endRaw) in runs)
                {
                    int end = endRaw;
                    // A run can only touch the ace once — a full 1..14 wrap is not a
                    // thing. Prefer the HIGH end (design decision): trim the low ace off.
                    int runStart = start;
                    if (runStart == AceLow && end == AceHigh) runStart = AceLow + 1;
                    if (end - runStart + 1 < MinRunLength) continue;

                    // Multiplicity re-computed at allocation time so earlier runs in
                    // this pass have already consumed their share of the ace budget.
                    int multiplicity = int.MaxValue;
                    for (int n = runStart; n <= end; n++)
                    {
                        int c = EffectiveCount(n);
                        if (c < multiplicity) multiplicity = c;
                    }
                    if (multiplicity <= 0) continue;

                    int key = keyOffsetSuit < 0
                        ? runStart
                        : PatternMatch.ComposeKey(runStart, keyOffsetSuit);
                    int runLength = end - runStart + 1;

                    for (int m = 0; m < multiplicity; m++)
                    {
                        output.Add(new PatternMatch
                        {
                            Type = type,
                            Key = key,
                            StackCount = runLength,
                            CardCount = runLength, // one card per number per group
                        });
                    }

                    for (int n = runStart; n <= end; n++)
                    {
                        if (n == AceLow || n == AceHigh) aceBudget -= multiplicity;
                        else counts[n] -= multiplicity;
                    }
                    emittedAny = true;
                }

                if (!emittedAny) break; // remaining cards form no run — done
            }
        }

        /// <summary>
        /// Deterministic group ordering within one type: Key asc, then StackCount desc
        /// (longer group first for the same start), then CardCount desc. Comparison is
        /// total, so ordering never depends on sort stability.
        /// </summary>
        private static void SortGroups(List<PatternMatch> groups)
        {
            groups.Sort((a, b) =>
            {
                int byKey = a.Key.CompareTo(b.Key);
                if (byKey != 0) return byKey;
                int byStack = b.StackCount.CompareTo(a.StackCount);
                if (byStack != 0) return byStack;
                return b.CardCount.CompareTo(a.CardCount);
            });
        }

        /// <summary>
        /// Append one match per key with count >= minCount, sorted by key ascending,
        /// with StackCount == CardCount == count (true for the counting axes).
        /// </summary>
        private static void AppendSortedCounts(
            List<PatternMatch> matches,
            Dictionary<int, int> counts,
            PatternType type,
            int minCount)
        {
            if (counts.Count == 0) return;

            var keys = new List<int>(counts.Keys);
            keys.Sort();
            for (int i = 0; i < keys.Count; i++)
            {
                int key = keys[i];
                int count = counts[key];
                if (count < minCount) continue;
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
