using UnityEngine;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>Sums each card's score contribution. The generic default counter.</summary>
    [CreateAssetMenu(fileName = "SumNumberCounter", menuName = "DEAL/Scoring/Counter/Sum Number")]
    public class SumNumberCounterSO : ScoreCounterSO
    {
        public override int Count(BaseCard[] cards, int[] counterParams)
        {
            var score = 0;
            foreach (var card in cards)
            {
                card.AddToScore(ref score);
            }
            return score;
        }
    }
}
