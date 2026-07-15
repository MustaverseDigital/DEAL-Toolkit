using NUnit.Framework;
using Mustaverse.DEAL.Scoring;
namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Phase 5 verification: ScoreContext ATK x MULT calculation.
    /// "Pipeline output commands match manual score calculation."
    /// </summary>
    public class ScorePipelineTests
    {
        [Test]
        public void ScoreContext_FinalScore_IsBaseTimesMult()
        {
            var ctx = new ScoreContext
            {
                BaseScore = 30,
                Multiplier = 4
            };
            Assert.AreEqual(120, ctx.FinalScore);
        }
        [Test]
        public void ScoreContext_FinalScore_ZeroMultiplier()
        {
            var ctx = new ScoreContext
            {
                BaseScore = 100,
                Multiplier = 0
            };
            Assert.AreEqual(0, ctx.FinalScore);
        }
        [Test]
        public void ScoreContext_FinalScore_ZeroBase()
        {
            var ctx = new ScoreContext
            {
                BaseScore = 0,
                Multiplier = 5
            };
            Assert.AreEqual(0, ctx.FinalScore);
        }
        [Test]
        public void ScoreContext_FinalScore_UpdatesWhenFieldsChange()
        {
            var ctx = new ScoreContext
            {
                BaseScore = 10,
                Multiplier = 2
            };
            Assert.AreEqual(20, ctx.FinalScore);
            ctx.BaseScore = 50;
            Assert.AreEqual(100, ctx.FinalScore);
            ctx.Multiplier = 3;
            Assert.AreEqual(150, ctx.FinalScore);
        }
        [Test]
        public void ScoreContext_DefaultValues()
        {
            var ctx = new ScoreContext();
            Assert.AreEqual(0, ctx.BaseScore);
            Assert.AreEqual(0, ctx.Multiplier);
            Assert.AreEqual(0, ctx.RoundNumber);
            Assert.IsNull(ctx.RankCategory);
            Assert.IsNull(ctx.Owner);
            Assert.IsNull(ctx.FSM);
            Assert.IsNull(ctx.HandCards);
        }
        [Test]
        public void ScoreContext_LargeValues()
        {
            var ctx = new ScoreContext
            {
                BaseScore = 9999,
                Multiplier = 100
            };
            Assert.AreEqual(999900, ctx.FinalScore);
        }
        [Test]
        public void ScoreContext_NegativeValues()
        {
            var ctx = new ScoreContext
            {
                BaseScore = -10,
                Multiplier = 5
            };
            Assert.AreEqual(-50, ctx.FinalScore);
        }
    }
}