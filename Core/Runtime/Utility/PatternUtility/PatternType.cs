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
        /// <summary>Longest consecutive number run (former straight). Stack = distinct number count in the chain.</summary>
        NumberChain = 2,
    }
}
