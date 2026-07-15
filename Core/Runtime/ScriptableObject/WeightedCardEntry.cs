using UnityEngine;

namespace Mustaverse.DEAL
{
    [System.Serializable]
    public struct WeightedCardEntry
    {
        [Tooltip("The card to place in the pool.")]
        public CardSO card;

        [Tooltip("Relative draw weight. Must be \u2265 1. Higher values appear more often.")]
        public int weight;
    }
}
