using System;

namespace Mustaverse.DEAL.Pattern
{
    /// <summary>
    /// 三條圖案軸線 (pattern axes)，取代傳統撲克牌型。
    /// DEAL framework wording: suit (花色) / number (數字) only.
    /// </summary>
    public enum PatternType
    {
        /// <summary>Same suit (former flush). Stack = card count of that suit.</summary>
        SuitMatch = 0,
        /// <summary>Same number (former pair/trips/quads, unbounded). Stack = card count of that number.</summary>
        NumberMatch = 1,
        /// <summary>
        /// Consecutive number run (former straight). Stack = distinct number count in the chain.
        /// V2 (gameplay-v2): one match PER GROUP — duplicated numbers yield multiple chain
        /// matches via run peeling (7,7,8,8,9,9 → two 7-8-9 chains), and disjoint runs each
        /// emit their own match. Pre-v2 emitted only the single longest run.
        /// </summary>
        NumberChain = 2,

        /// <summary>
        /// 同數字同花色堆疊 (same number AND same suit — literally identical cards).
        /// Game-layer wording: Pair+Element (成對成花). Key = number*100 + (int)suit
        /// (see <see cref="PatternMatch.ComposeKey"/>). Only emitted at stack >= 2
        /// (a single card is trivially an exact match of itself).
        /// </summary>
        ExactMatch = 3,

        /// <summary>
        /// 同花色連續數字 (consecutive run within ONE suit — former straight flush).
        /// Game-layer wording: Chain+Element (成花成順). Key = startNumber*100 + (int)suit.
        /// One match per group with the same run-peeling rule as NumberChain.
        /// </summary>
        SuitChain = 4,
    }
}
