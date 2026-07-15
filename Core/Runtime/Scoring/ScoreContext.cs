using System.Collections.Generic;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Scoring
{
    /// <summary>
    /// Context passed through the score pipeline stages.
    /// Holds current score state, hand info, and owner reference.
    /// </summary>
    public class ScoreContext
    {
        public CardHolder Owner { get; set; }
        public DealFSM FSM { get; set; }
        public IList<BaseCard> HandCards { get; set; }
        public string RankCategory { get; set; }
        public int BaseScore { get; set; }
        public int Multiplier { get; set; }
        public int RoundNumber { get; set; }

        /// <summary>Final computed score (BaseScore * Multiplier). Updated after pipeline runs.</summary>
        public int FinalScore => BaseScore * Multiplier;
    }
}
