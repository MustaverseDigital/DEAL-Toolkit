using Mustaverse.DEAL.Blocks;
using System;
using UnityEngine;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>Returns the lowest single-card score in the set (0 if empty).</summary>
    [CreateAssetMenu(fileName = "MinCounter", menuName = "DEAL/Scoring/Counter/Min")]
    [DealBlock(DealBlockIntent.Score,
        "Takes the lowest single card's score value.",
        "取單張最低的分數。")]
    public class MinCounterSO : ScoreCounterSO
    {
        public override int Count(BaseCard[] cards, int[] counterParams)
        {
            if (cards.Length == 0) return 0;
            var score = int.MaxValue;
            foreach (var card in cards)
            {
                var (_, newScore) = card.Score;
                if (score > newScore) score = newScore;
            }
            return score;
        }
    }
}
