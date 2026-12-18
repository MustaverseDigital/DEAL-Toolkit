using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Scoring;
using UnityEngine;

namespace Mustaverse.DEAL.Poker
{
    /// <summary>
    /// Scores a hand by poker rank via <see cref="HandEvaluator"/>. Lives in the poker module rather
    /// than generic core scoring — a non-poker game omits it; a poker game references this counter
    /// from its scoring FSM action. (Was <c>ScoreCounterType.PokerEval</c> baked into the core switch.)
    /// </summary>
    [CreateAssetMenu(fileName = "PokerEvalCounter", menuName = "DEAL/Poker/Poker Eval Counter")]
    [DealBlock(DealBlockIntent.Score,
        "Rates a hand by classic poker rank, as a number where smaller is stronger.",
        "以傳統撲克牌型為一手牌評分，數字越小牌越大。")]
    public class PokerEvalCounterSO : ScoreCounterSO
    {
        public override int Count(BaseCard[] cards, int[] counterParams)
        {
            return HandEvaluator.Eval(cards);
        }
    }
}
