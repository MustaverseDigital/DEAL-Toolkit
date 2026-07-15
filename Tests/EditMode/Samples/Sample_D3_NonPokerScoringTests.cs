using NUnit.Framework;
using UnityEngine;
using Mustaverse.DEAL.Scoring;

namespace Mustaverse.DEAL.Tests.Samples
{
    /// <summary>
    /// SAMPLE D3 — Non-poker scoring. A game scores by a rule that has nothing to do with poker,
    /// proving cards aren't poker-locked and scoring is pluggable:
    ///   • A3 (IScoreCounter) — scoring is a game-authored <see cref="ScoreCounterSO"/> strategy, not a
    ///     closed enum-switch; this counter scores by quantity ("more cards played = more points") and
    ///     never touches a suit or rank.
    ///   • A4 (de-pokerized CardSO) — the base card model is trait-only; the poker accessors
    ///     (<c>Suit()</c>/<c>Number()</c>) live in the separate <c>Mustaverse.DEAL.Poker</c> module, so a
    ///     non-poker game (like this one) compiles and scores without ever importing poker.
    /// Headless proof that a third party plugs in a non-poker scoring mode without forking the engine.
    /// </summary>
    public class Sample_D3_NonPokerScoringTests
    {
        [Test]
        public void CustomNonPokerCounter_ScoresWithoutAnyPokerConcept()
        {
            var counter = ScriptableObject.CreateInstance<QuantityCounterSO>();
            counter.PerCard = 10;

            // 3 cards × 10 = 30. The counter reads only the count — no suit, no rank, no poker module.
            Assert.AreEqual(30, counter.Count(new BaseCard[3], null));

            // Routed through the engine's null-safe Evaluate helper, an empty play scores 0.
            Assert.AreEqual(0, ScoreCounterSO.Evaluate(counter, null, null));

            Object.DestroyImmediate(counter);
        }

        [Test]
        public void CustomCounter_CanUseGameDefinedParams()
        {
            // A counter can also score off game-defined params (here: a flat bonus), still no poker.
            var counter = ScriptableObject.CreateInstance<QuantityCounterSO>();
            counter.PerCard = 0;
            counter.FlatBonus = 7;
            Assert.AreEqual(7, counter.Count(new BaseCard[2], new[] { 99 }));
            Object.DestroyImmediate(counter);
        }
    }

    /// <summary>Sample non-poker counter: score = cards × PerCard + FlatBonus. (Top-level so Unity can CreateInstance it.)</summary>
    internal sealed class QuantityCounterSO : ScoreCounterSO
    {
        public int PerCard = 10;
        public int FlatBonus = 0;
        public override int Count(BaseCard[] cards, int[] counterParams) => cards.Length * PerCard + FlatBonus;
    }
}
