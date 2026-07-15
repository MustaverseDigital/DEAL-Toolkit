using System;
using UnityEngine;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>Returns the highest single-card score in the set (0 if empty).</summary>
    [CreateAssetMenu(fileName = "MaxCounter", menuName = "DEAL/Scoring/Counter/Max")]
    public class MaxCounterSO : ScoreCounterSO
    {
        public override int Count(BaseCard[] cards, int[] counterParams)
        {
            if (cards.Length == 0) return 0;
            var score = int.MinValue;
            foreach (var card in cards)
            {
                var (_, newScore) = card.Score;
                if (score < newScore) score = newScore;
            }
            return score;
        }
    }
}
