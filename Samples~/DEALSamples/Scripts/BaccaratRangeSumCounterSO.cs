using Mustaverse.DEAL;
using Mustaverse.DEAL.Scoring;
using UnityEngine;

namespace Mustaverse.DEAL.Samples
{
    /// <summary>
    /// SAMPLE: a custom, non-poker scoring mode demonstrating that scoring is pluggable via the
    /// <see cref="ScoreCounterSO"/> seam — no engine edit required. Sums a contiguous range of cards
    /// (<c>counterParams[0]</c> = count, <c>counterParams[1]</c> = start index) modulo 10, the
    /// baccarat hand value. This used to be <c>ScoreCounterType.BaccarateRangeSum</c> baked into the
    /// core enum/switch; it now lives entirely in a sample.
    /// </summary>
    [CreateAssetMenu(fileName = "BaccaratRangeSumCounter", menuName = "DEAL/Samples/Baccarat Range Sum Counter")]
    public class BaccaratRangeSumCounterSO : ScoreCounterSO
    {
        public override int Count(BaseCard[] cards, int[] counterParams)
        {
            var count = counterParams[0];
            var startIndex = counterParams[1];
            var score = 0;
            for (var i = startIndex; i < startIndex + count && i < cards.Length; i++)
            {
                cards[i].AddToScore(ref score);
            }
            return score % 10;
        }
    }
}
