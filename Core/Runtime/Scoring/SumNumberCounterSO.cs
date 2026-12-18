using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>Sums each card's score contribution. The generic default counter.</summary>
    [CreateAssetMenu(fileName = "SumNumberCounter", menuName = "DEAL/Scoring/Counter/Sum Number")]
    [DealBlock(DealBlockIntent.Score,
        "Adds up each card's score value. The usual counter.",
        "把每張牌的分數加總。最常用的計分方式。")]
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
