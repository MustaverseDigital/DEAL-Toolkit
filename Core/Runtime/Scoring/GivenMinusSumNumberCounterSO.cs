using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>
    /// Subtracts the summed card score from a given base value (<c>counterParams[0]</c>), clamping
    /// the running sum at 0 first. Used e.g. for "99"-style countdown scoring.
    /// </summary>
    [CreateAssetMenu(fileName = "GivenMinusSumNumberCounter", menuName = "DEAL/Scoring/Counter/Given Minus Sum Number")]
    [DealBlock(DealBlockIntent.Score,
        "Subtracts the cards' total from a starting number, taken from the first counter parameter of the block that uses it, for countdown-style scoring.",
        "從起始數字減去牌的總和，用於倒數式計分；起始數字取自使用它的積木的第一個計分參數。")]
    public class GivenMinusSumNumberCounterSO : ScoreCounterSO
    {
        public override int Count(BaseCard[] cards, int[] counterParams)
        {
            var score = 0;
            foreach (var card in cards)
            {
                card.AddToScore(ref score);
                if (score < 0) score = 0; // avoid deducting below 0 (e.g. for 99)
            }
            return counterParams[0] - score;
        }
    }
}
