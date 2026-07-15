using System;

namespace Mustaverse.DEAL.Pattern
{
    /// <summary>
    /// 單一圖案命中結果 (one matched pattern).
    /// Pure value type — no engine references, safe for CommandLog replay.
    /// </summary>
    [Serializable]
    public struct PatternMatch
    {
        /// <summary>Which axis this match belongs to.</summary>
        public PatternType Type;

        /// <summary>
        /// SuitMatch: (int)GlobalEnum.PokerSuit.
        /// NumberMatch: the number value.
        /// NumberChain: the chain start number (lowest number in the run).
        /// Keys are ints so suit/number renames never break saves/logs.
        /// </summary>
        public int Key;

        /// <summary>
        /// 堆疊數 (stack count). SuitMatch/NumberMatch: card count.
        /// NumberChain: number of distinct numbers in the chain (length).
        /// </summary>
        public int StackCount;

        /// <summary>
        /// 參與卡片數含重複 (cards participating, including duplicates).
        /// Equals StackCount for SuitMatch/NumberMatch; for NumberChain it may
        /// exceed StackCount when duplicate numbers fall inside the chain.
        /// </summary>
        public int CardCount;
    }
}
