using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Mustaverse.DEAL;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Pattern;
using Suit = Mustaverse.DEAL.GlobalEnum.PokerSuit;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Gameplay-v2 evaluator semantics (additive group scoring):
    /// one PatternMatch per GROUP — chain multiplicity via run peeling, per-number pair
    /// groups (trips = one group at stack 3), and the two new axes ExactMatch
    /// (identical cards) and SuitChain (run within one suit).
    ///
    /// Canonical example from the design doc: ♥7 ♠7 ♥8 ♠8 ♠9 ♦9 must yield exactly
    /// 7 scoring-relevant groups: 3 pairs + 2×(7-8-9 chain) + 1 spade suit-stack(3)
    /// + 1 spade 7-8-9 suit-chain.
    /// </summary>
    public class PatternEvaluatorV2Tests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();

        private CardSO NewCard(Suit suit, int number)
        {
            var card = ScriptableObject.CreateInstance<CardSO>();
            _assets.Add(card);

            var suitInfo = ScriptableObject.CreateInstance<SuitTraitInfo>();
            SetTrait(suitInfo, new SuitTrait(suit));
            _assets.Add(suitInfo);

            var numberInfo = ScriptableObject.CreateInstance<NumberTraitInfo>();
            SetTrait(numberInfo, new NumberTrait(number));
            _assets.Add(numberInfo);

            card.Traits = new TraitInfoArray
            {
                props = new List<TraitInfoEntry>
                {
                    new TraitInfoEntry { name = "PokerSuit", traitInfo = suitInfo },
                    new TraitInfoEntry { name = "PokerNumber", traitInfo = numberInfo },
                }
            };
            return card;
        }

        private static void SetTrait(TraitInfo info, object trait)
        {
            var field = info.GetType().BaseType.GetField(
                "trait", BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(info, trait);
        }

        private IList<CardSO> Hand(params (Suit suit, int number)[] cards)
        {
            var list = new List<CardSO>(cards.Length);
            foreach (var (suit, number) in cards)
                list.Add(NewCard(suit, number));
            return list;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _assets)
                if (a != null) Object.DestroyImmediate(a);
            _assets.Clear();
        }

        private static List<PatternMatch> Of(PatternResult r, PatternType t)
            => r.Matches.Where(m => m.Type == t).ToList();

        // ─── The canonical 7-group example ───────────────────────────────

        [Test]
        public void CanonicalExample_SevenScoringGroups()
        {
            // ♥7 ♠7 ♥8 ♠8 ♠9 ♦9
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Heart, 7), (Suit.Spade, 7),
                (Suit.Heart, 8), (Suit.Spade, 8),
                (Suit.Spade, 9), (Suit.Diamond, 9)));

            // 3 pair groups (7, 8, 9 each at stack 2).
            var pairs = Of(r, PatternType.NumberMatch).Where(m => m.StackCount >= 2).ToList();
            Assert.AreEqual(3, pairs.Count);
            CollectionAssert.AreEquivalent(new[] { 7, 8, 9 }, pairs.Select(m => m.Key));
            Assert.IsTrue(pairs.All(m => m.StackCount == 2));

            // 7-8-9 chain ×2 (multiplicity from duplicated numbers).
            var chains = Of(r, PatternType.NumberChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(2, chains.Count);
            Assert.IsTrue(chains.All(m => m.Key == 7 && m.StackCount == 3));

            // Spade suit-stack at 3 (the flush group).
            var spade = Of(r, PatternType.SuitMatch).Single(m => m.Key == (int)Suit.Spade);
            Assert.AreEqual(3, spade.StackCount);

            // Spade 7-8-9 suit-chain ×1.
            var suitChains = Of(r, PatternType.SuitChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(1, suitChains.Count);
            Assert.AreEqual(PatternMatch.ComposeKey(7, (int)Suit.Spade), suitChains[0].Key);

            // No identical cards → no ExactMatch groups.
            Assert.AreEqual(0, Of(r, PatternType.ExactMatch).Count);

            // Total scoring-relevant groups (pair>=2, chain>=3, suit>=3, suitChain>=3) == 7.
            int total = pairs.Count + chains.Count + suitChains.Count
                        + Of(r, PatternType.SuitMatch).Count(m => m.StackCount >= 3);
            Assert.AreEqual(7, total);
        }

        // ─── Pair-group semantics ────────────────────────────────────────

        [Test]
        public void Trips_IsOnePairGroupAtStackThree_NeverMultiplePairs()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Heart, 7), (Suit.Spade, 7), (Suit.Diamond, 7)));

            var sevens = Of(r, PatternType.NumberMatch).Where(m => m.Key == 7).ToList();
            Assert.AreEqual(1, sevens.Count);
            Assert.AreEqual(3, sevens[0].StackCount);
        }

        // ─── Chain multiplicity / peeling ────────────────────────────────

        [Test]
        public void Chain_MultiplicityIsMinCountAcrossRun()
        {
            // 7,7,8,8,9 → one 7-8-9 chain (only one 9), leftover 7,8 too short to score.
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Heart, 7), (Suit.Spade, 7),
                (Suit.Heart, 8), (Suit.Spade, 8),
                (Suit.Spade, 9)));

            var scoring = Of(r, PatternType.NumberChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(1, scoring.Count);
            Assert.AreEqual(7, scoring[0].Key);
            Assert.AreEqual(3, scoring[0].StackCount);
        }

        [Test]
        public void Chain_PeelingEmitsLongestRunThenLeftoverRun()
        {
            // 7,7,8,8,9,9,10 → pass 1: 7-8-9-10 (len 4, ×1); pass 2: leftover 7-8-9 (len 3, ×1).
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Heart, 7), (Suit.Spade, 7),
                (Suit.Heart, 8), (Suit.Spade, 8),
                (Suit.Heart, 9), (Suit.Spade, 9),
                (Suit.Club, 10)));

            var scoring = Of(r, PatternType.NumberChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(2, scoring.Count);
            // Ordered Key asc then StackCount desc → len-4 first (same key 7).
            Assert.AreEqual(4, scoring[0].StackCount);
            Assert.AreEqual(3, scoring[1].StackCount);
            Assert.IsTrue(scoring.All(m => m.Key == 7));
        }

        [Test]
        public void Chain_DisjointRuns_EachEmitOwnGroup()
        {
            // 1,2,3 and 7,8,9 → two separate chain groups (pre-v2 kept only the longest/first).
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Heart, 1), (Suit.Spade, 2), (Suit.Club, 3),
                (Suit.Heart, 7), (Suit.Spade, 8), (Suit.Club, 9)));

            var scoring = Of(r, PatternType.NumberChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(2, scoring.Count);
            CollectionAssert.AreEquivalent(new[] { 1, 7 }, scoring.Select(m => m.Key));
        }

        // ─── ExactMatch (identical cards) ────────────────────────────────

        [Test]
        public void ExactMatch_TwoIdenticalCards_OneGroup()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 7), (Suit.Spade, 7), (Suit.Heart, 3)));

            var exact = Of(r, PatternType.ExactMatch);
            Assert.AreEqual(1, exact.Count);
            Assert.AreEqual(PatternMatch.ComposeKey(7, (int)Suit.Spade), exact[0].Key);
            Assert.AreEqual(2, exact[0].StackCount);
        }

        [Test]
        public void ExactMatch_ThreeIdentical_OneGroupAtStackThree()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 7), (Suit.Spade, 7), (Suit.Spade, 7)));

            var exact = Of(r, PatternType.ExactMatch);
            Assert.AreEqual(1, exact.Count);
            Assert.AreEqual(3, exact[0].StackCount);
        }

        [Test]
        public void ExactMatch_SingleCards_EmitNothing()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 7), (Suit.Heart, 7), (Suit.Spade, 8)));
            Assert.AreEqual(0, Of(r, PatternType.ExactMatch).Count);
        }

        // ─── SuitChain (run within one suit) ─────────────────────────────

        [Test]
        public void SuitChain_RunWithinOneSuit_Emitted()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 7), (Suit.Spade, 8), (Suit.Spade, 9), (Suit.Heart, 5)));

            var sc = Of(r, PatternType.SuitChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(1, sc.Count);
            Assert.AreEqual(PatternMatch.ComposeKey(7, (int)Suit.Spade), sc[0].Key);
            Assert.AreEqual(3, sc[0].StackCount);
        }

        [Test]
        public void SuitChain_MixedSuitRun_NotEmitted()
        {
            // 7♠ 8♥ 9♠ — chain exists, but no single suit holds a run.
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 7), (Suit.Heart, 8), (Suit.Spade, 9)));

            Assert.AreEqual(0, Of(r, PatternType.SuitChain).Count(m => m.StackCount >= 3));
            Assert.AreEqual(1, Of(r, PatternType.NumberChain).Count(m => m.StackCount >= 3));
        }

        [Test]
        public void SuitChain_DuplicatedSuitedRun_PeelsMultiplicity()
        {
            // ♠7♠7♠8♠8♠9♠9 → suit-chain 7-8-9 ×2, exact ×3, spade stack 6, pairs ×3, chain ×2.
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 7), (Suit.Spade, 7),
                (Suit.Spade, 8), (Suit.Spade, 8),
                (Suit.Spade, 9), (Suit.Spade, 9)));

            Assert.AreEqual(2, Of(r, PatternType.SuitChain).Count(m => m.StackCount >= 3));
            Assert.AreEqual(3, Of(r, PatternType.ExactMatch).Count);
            Assert.AreEqual(6, Of(r, PatternType.SuitMatch).Single(m => m.Key == (int)Suit.Spade).StackCount);
            Assert.AreEqual(2, Of(r, PatternType.NumberChain).Count(m => m.StackCount >= 3));
        }

        // ─── Ace-high chains (design decision: Ace plays low OR high, shared budget,
        //     allocation prefers longer run then higher start) ─────────────

        [Test]
        public void AceHigh_QKA_IsAChain()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 12), (Suit.Heart, 13), (Suit.Club, 1)));
            var chains = Of(r, PatternType.NumberChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(1, chains.Count);
            Assert.AreEqual(12, chains[0].Key);
            Assert.AreEqual(3, chains[0].StackCount);
        }

        [Test]
        public void AceLow_A23_StillAChain()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 1), (Suit.Heart, 2), (Suit.Club, 3)));
            var chains = Of(r, PatternType.NumberChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(1, chains.Count);
            Assert.AreEqual(1, chains[0].Key);
        }

        [Test]
        public void AceBudget_OneAce_HigherRunWins()
        {
            // A,2,3,Q,K — one Ace, two candidate len-3 runs; Q-K-A wins (higher start),
            // leftover 2,3 is too short to score.
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 1), (Suit.Heart, 2), (Suit.Club, 3),
                (Suit.Spade, 12), (Suit.Heart, 13)));
            var scoring = Of(r, PatternType.NumberChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(1, scoring.Count);
            Assert.AreEqual(12, scoring[0].Key);
        }

        [Test]
        public void AceBudget_TwoAces_BothRunsScore()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 1), (Suit.Diamond, 1), (Suit.Heart, 2), (Suit.Club, 3),
                (Suit.Spade, 12), (Suit.Heart, 13)));
            var scoring = Of(r, PatternType.NumberChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(2, scoring.Count);
            CollectionAssert.AreEquivalent(new[] { 1, 12 }, scoring.Select(m => m.Key));
        }

        [Test]
        public void AceHigh_SuitedQKA_IsAPerfectChain()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 12), (Suit.Spade, 13), (Suit.Spade, 1)));
            var sc = Of(r, PatternType.SuitChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(1, sc.Count);
            Assert.AreEqual(PatternMatch.ComposeKey(12, (int)Suit.Spade), sc[0].Key);
        }

        [Test]
        public void AceHigh_LongerRunBeatsHigherStart()
        {
            // A,2,3,4 vs K,A: the len-4 low run should claim the Ace over the len-2 high run.
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 1), (Suit.Heart, 2), (Suit.Club, 3), (Suit.Diamond, 4),
                (Suit.Spade, 13)));
            var scoring = Of(r, PatternType.NumberChain).Where(m => m.StackCount >= 3).ToList();
            Assert.AreEqual(1, scoring.Count);
            Assert.AreEqual(1, scoring[0].Key);
            Assert.AreEqual(4, scoring[0].StackCount);
        }

        // ─── Serialization v2 ────────────────────────────────────────────

        [Test]
        public void Serialize_RoundTrips_AllFiveTypes_IncludingDuplicateGroups()
        {
            var r = PatternEvaluator.Evaluate(Hand(
                (Suit.Spade, 7), (Suit.Spade, 7),
                (Suit.Spade, 8), (Suit.Spade, 8),
                (Suit.Spade, 9), (Suit.Spade, 9)));

            var round = PatternResult.Deserialize(r.Serialize());
            Assert.AreEqual(r.Matches.Count, round.Matches.Count);
            for (int i = 0; i < r.Matches.Count; i++)
            {
                Assert.AreEqual(r.Matches[i].Type, round.Matches[i].Type, $"entry {i} Type");
                Assert.AreEqual(r.Matches[i].Key, round.Matches[i].Key, $"entry {i} Key");
                Assert.AreEqual(r.Matches[i].StackCount, round.Matches[i].StackCount, $"entry {i} Stack");
            }
        }

        [Test]
        public void Deserialize_UnknownToken_IgnoredNotThrown()
        {
            var r = PatternResult.Deserialize("S:0:3|ZZ:1:2|N:7:2");
            Assert.AreEqual(2, r.Matches.Count);
        }

        [Test]
        public void ComposeDecomposeKey_RoundTrips()
        {
            int key = PatternMatch.ComposeKey(13, (int)Suit.Club);
            PatternMatch.DecomposeKey(key, out int number, out int suit);
            Assert.AreEqual(13, number);
            Assert.AreEqual((int)Suit.Club, suit);
        }
    }
}
