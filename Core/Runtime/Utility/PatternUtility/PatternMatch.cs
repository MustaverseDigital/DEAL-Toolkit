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
        /// ExactMatch: number*100 + suit (see <see cref="ComposeKey"/>).
        /// SuitChain: startNumber*100 + suit.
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
        /// Equals StackCount for SuitMatch/NumberMatch/ExactMatch. For chains (V2,
        /// one match per group) each group uses one card per number, so CardCount
        /// equals StackCount per group; pre-v2 single-chain results may exceed it.
        /// </summary>
        public int CardCount;

        /// <summary>
        /// Key encoding for the two-axis types (ExactMatch / SuitChain):
        /// number*100 + suit. Readable in serialized logs (700 = number 7, Spade).
        /// </summary>
        public static int ComposeKey(int number, int suit) => number * 100 + suit;

        /// <summary>Inverse of <see cref="ComposeKey"/>.</summary>
        public static void DecomposeKey(int key, out int number, out int suit)
        {
            number = key / 100;
            suit = key % 100;
        }
    }
}
