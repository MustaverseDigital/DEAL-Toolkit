using System.Collections.Generic;
using Mustaverse.DEAL.Poker;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Pattern;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Verification for the DEAL-native pattern evaluation system
    /// (<see cref="PatternEvaluator"/> / <see cref="PatternResult"/>).
    ///
    /// Covers per-axis counting with duplicates, chain tiebreak, chains with
    /// duplicate numbers, no-chain hands, 1-card and 9+-card hands, number ranges
    /// 1–9 and 1–13, serialize→deserialize round-trip, ordering stability, and
    /// empty input.
    /// </summary>
    public class PatternEvaluatorTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();

        // Reflection handle for the protected TraitInfo<T>.trait backing field.
        private static readonly FieldInfo TraitField =
            typeof(TraitInfo<>).GetField("trait", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>
        /// Build a real CardSO whose Suit/Number resolve through the genuine trait
        /// pipeline (SuitTraitInfo "PokerSuit" + NumberTraitInfo "PokerNumber"),
        /// exactly as CardSO.Suit / CardSO.Number read them.
        /// </summary>
        private CardSO NewCard(GlobalEnum.PokerSuit suit, int number)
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
            // TraitField is declared on the open generic TraitInfo<T>; resolve against
            // the concrete instance's base type so SetValue targets the right field.
            var field = info.GetType().BaseType.GetField(
                "trait", BindingFlags.NonPublic | BindingFlags.Instance);
            field.SetValue(info, trait);
        }

        private IList<CardSO> Hand(params (GlobalEnum.PokerSuit suit, int number)[] cards)
        {
            var list = new List<CardSO>(cards.Length);
            foreach (var (suit, number) in cards)
                list.Add(NewCard(suit, number));
            return list;
        }

        [SetUp]
        public void SetUp()
        {
            // Sanity: the reflection handle on the open generic must resolve.
            Assert.IsNotNull(TraitField, "TraitInfo<T>.trait field not found via reflection.");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var a in _assets)
                if (a != null) Object.DestroyImmediate(a);
            _assets.Clear();
        }

        // ─── Card construction sanity ────────────────────────────────

        [Test]
        public void CardSO_SuitAndNumber_ResolveThroughTraits()
        {
            var card = NewCard(GlobalEnum.PokerSuit.Heart, 7);
            Assert.AreEqual(GlobalEnum.PokerSuit.Heart, card.Suit());
            Assert.AreEqual(7, card.Number());
        }

        // ─── SuitMatch ───────────────────────────────────────────────

        [Test]
        public void SuitMatch_CountsPerSuit_WithDuplicates()
        {
            // 3 Spades (one duplicate card), 2 Hearts.
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 1),
                (GlobalEnum.PokerSuit.Spade, 1),
                (GlobalEnum.PokerSuit.Spade, 5),
                (GlobalEnum.PokerSuit.Heart, 2),
                (GlobalEnum.PokerSuit.Heart, 9));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsTrue(result.TryGet(PatternType.SuitMatch, (int)GlobalEnum.PokerSuit.Spade, out var spade));
            Assert.AreEqual(3, spade.StackCount);
            Assert.AreEqual(3, spade.CardCount);

            Assert.IsTrue(result.TryGet(PatternType.SuitMatch, (int)GlobalEnum.PokerSuit.Heart, out var heart));
            Assert.AreEqual(2, heart.StackCount);

            Assert.IsTrue(result.TryGetBest(PatternType.SuitMatch, out var best));
            Assert.AreEqual((int)GlobalEnum.PokerSuit.Spade, best.Key);
        }

        [Test]
        public void SuitMatch_ExcludesJokerAndNone()
        {
            var hand = Hand(
                (GlobalEnum.PokerSuit.Joker, 1),
                (GlobalEnum.PokerSuit.None, 2),
                (GlobalEnum.PokerSuit.Club, 3));

            var result = PatternEvaluator.Evaluate(hand);

            // Only Club is a matchable suit.
            int suitMatches = 0;
            foreach (var m in result.Matches)
                if (m.Type == PatternType.SuitMatch) suitMatches++;
            Assert.AreEqual(1, suitMatches);
            Assert.IsTrue(result.TryGet(PatternType.SuitMatch, (int)GlobalEnum.PokerSuit.Club, out _));
        }

        // ─── NumberMatch ─────────────────────────────────────────────

        [Test]
        public void NumberMatch_CountsPerNumber_Unbounded()
        {
            // Five 7s — far beyond poker's four-of-a-kind cap.
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 7),
                (GlobalEnum.PokerSuit.Heart, 7),
                (GlobalEnum.PokerSuit.Diamond, 7),
                (GlobalEnum.PokerSuit.Club, 7),
                (GlobalEnum.PokerSuit.Spade, 7));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsTrue(result.TryGet(PatternType.NumberMatch, 7, out var number));
            Assert.AreEqual(5, number.StackCount);
            Assert.AreEqual(5, number.CardCount);
        }

        [Test]
        public void NumberMatch_ExcludesNumberZero()
        {
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 0),
                (GlobalEnum.PokerSuit.Heart, 4));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsFalse(result.TryGet(PatternType.NumberMatch, 0, out _));
            Assert.IsTrue(result.TryGet(PatternType.NumberMatch, 4, out _));
        }

        // ─── NumberChain ─────────────────────────────────────────────

        [Test]
        public void NumberChain_BasicConsecutive()
        {
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 3),
                (GlobalEnum.PokerSuit.Heart, 4),
                (GlobalEnum.PokerSuit.Diamond, 5),
                (GlobalEnum.PokerSuit.Club, 6));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsTrue(result.TryGetBest(PatternType.NumberChain, out var chain));
            Assert.AreEqual(3, chain.Key);        // start = lowest number
            Assert.AreEqual(4, chain.StackCount);  // distinct length
            Assert.AreEqual(4, chain.CardCount);   // no duplicates
        }

        [Test]
        public void NumberChain_TieBreak_LowestStart()
        {
            // Two runs of length 3: {1,2,3} and {6,7,8}.
            // V2 (one match per group): BOTH runs are reported; TryGetBest still
            // returns the lowest-start one on equal stacks (list ordering).
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 1),
                (GlobalEnum.PokerSuit.Heart, 2),
                (GlobalEnum.PokerSuit.Diamond, 3),
                (GlobalEnum.PokerSuit.Spade, 6),
                (GlobalEnum.PokerSuit.Heart, 7),
                (GlobalEnum.PokerSuit.Diamond, 8));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsTrue(result.TryGetBest(PatternType.NumberChain, out var chain));
            Assert.AreEqual(1, chain.Key);
            Assert.AreEqual(3, chain.StackCount);

            // V2: every disjoint run is its own group.
            int chainCount = 0;
            foreach (var m in result.Matches)
                if (m.Type == PatternType.NumberChain) chainCount++;
            Assert.AreEqual(2, chainCount);
        }

        [Test]
        public void NumberChain_LongestWinsOverEarlier()
        {
            // Run {1,2} length 2 vs {5,6,7} length 3 → the longer (3) wins despite higher start.
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 1),
                (GlobalEnum.PokerSuit.Heart, 2),
                (GlobalEnum.PokerSuit.Diamond, 5),
                (GlobalEnum.PokerSuit.Club, 6),
                (GlobalEnum.PokerSuit.Spade, 7));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsTrue(result.TryGetBest(PatternType.NumberChain, out var chain));
            Assert.AreEqual(5, chain.Key);
            Assert.AreEqual(3, chain.StackCount);
        }

        [Test]
        public void NumberChain_DuplicateNumbers_OneGroupUsesOneCardPerNumber()
        {
            // Distinct chain 3-4-5, number 4 appears twice. V2 (one match per group):
            // multiplicity = min count across the run = 1, so ONE group using one card
            // per number (CardCount == StackCount == 3); the spare 4 joins no chain group.
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 3),
                (GlobalEnum.PokerSuit.Heart, 4),
                (GlobalEnum.PokerSuit.Diamond, 4),
                (GlobalEnum.PokerSuit.Club, 5));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsTrue(result.TryGetBest(PatternType.NumberChain, out var chain));
            Assert.AreEqual(3, chain.Key);
            Assert.AreEqual(3, chain.StackCount);
            Assert.AreEqual(3, chain.CardCount);

            int chainGroups = 0;
            foreach (var m in result.Matches)
                if (m.Type == PatternType.NumberChain && m.StackCount >= 3) chainGroups++;
            Assert.AreEqual(1, chainGroups);
        }

        [Test]
        public void NumberChain_NoChain_WhenGap()
        {
            // 2 and 5 are not consecutive → no chain.
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 2),
                (GlobalEnum.PokerSuit.Heart, 5));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsFalse(result.TryGetBest(PatternType.NumberChain, out _));
        }

        [Test]
        public void NumberChain_NoWrapAround()
        {
            // 9 → 1 must NOT chain (no wrap-around in a 1–9 range).
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 9),
                (GlobalEnum.PokerSuit.Heart, 1));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsFalse(result.TryGetBest(PatternType.NumberChain, out _));
        }

        [Test]
        public void NumberChain_SingleNumber_NoChain()
        {
            var hand = Hand((GlobalEnum.PokerSuit.Spade, 5));
            var result = PatternEvaluator.Evaluate(hand);
            Assert.IsFalse(result.TryGetBest(PatternType.NumberChain, out _));
        }

        // ─── Hand size: 1 card and 9+ cards ──────────────────────────

        [Test]
        public void SingleCard_ProducesSuitAndNumberOnly()
        {
            var hand = Hand((GlobalEnum.PokerSuit.Heart, 8));
            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsTrue(result.TryGet(PatternType.SuitMatch, (int)GlobalEnum.PokerSuit.Heart, out var s));
            Assert.AreEqual(1, s.StackCount);
            Assert.IsTrue(result.TryGet(PatternType.NumberMatch, 8, out var n));
            Assert.AreEqual(1, n.StackCount);
            Assert.IsFalse(result.TryGetBest(PatternType.NumberChain, out _));
        }

        [Test]
        public void NineCards_FullChainAndSuits()
        {
            // 9 cards: numbers 1..9 all distinct → a single chain of length 9.
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 1),
                (GlobalEnum.PokerSuit.Heart, 2),
                (GlobalEnum.PokerSuit.Diamond, 3),
                (GlobalEnum.PokerSuit.Club, 4),
                (GlobalEnum.PokerSuit.Spade, 5),
                (GlobalEnum.PokerSuit.Heart, 6),
                (GlobalEnum.PokerSuit.Diamond, 7),
                (GlobalEnum.PokerSuit.Club, 8),
                (GlobalEnum.PokerSuit.Spade, 9));

            var result = PatternEvaluator.Evaluate(hand);

            Assert.IsTrue(result.TryGetBest(PatternType.NumberChain, out var chain));
            Assert.AreEqual(1, chain.Key);
            Assert.AreEqual(9, chain.StackCount);
            Assert.AreEqual(9, chain.CardCount);
        }

        // ─── Number ranges 1–9 and 1–13 ──────────────────────────────

        [Test]
        public void NumberRange_1To9_ChainSpansFullRange()
        {
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 7),
                (GlobalEnum.PokerSuit.Heart, 8),
                (GlobalEnum.PokerSuit.Diamond, 9));
            var result = PatternEvaluator.Evaluate(hand);
            Assert.IsTrue(result.TryGetBest(PatternType.NumberChain, out var chain));
            Assert.AreEqual(7, chain.Key);
            Assert.AreEqual(3, chain.StackCount);
        }

        [Test]
        public void NumberRange_1To13_ChainSpansHighNumbers()
        {
            // Poker-range numbers 10..13 chain fine (range is data-driven, not capped at 9).
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 10),
                (GlobalEnum.PokerSuit.Heart, 11),
                (GlobalEnum.PokerSuit.Diamond, 12),
                (GlobalEnum.PokerSuit.Club, 13));
            var result = PatternEvaluator.Evaluate(hand);
            Assert.IsTrue(result.TryGetBest(PatternType.NumberChain, out var chain));
            Assert.AreEqual(10, chain.Key);
            Assert.AreEqual(4, chain.StackCount);
        }

        // ─── Serialize / Deserialize round-trip ──────────────────────

        [Test]
        public void Serialize_FormatMatchesSpec()
        {
            // S:1:4|N:7:3|C:3:5:6 style — build explicitly to assert the format.
            var matches = new List<PatternMatch>
            {
                new PatternMatch { Type = PatternType.SuitMatch,   Key = 1, StackCount = 4, CardCount = 4 },
                new PatternMatch { Type = PatternType.NumberMatch, Key = 7, StackCount = 3, CardCount = 3 },
                new PatternMatch { Type = PatternType.NumberChain, Key = 3, StackCount = 5, CardCount = 6 },
            };
            var result = new PatternResult(matches);
            Assert.AreEqual("S:1:4|N:7:3|C:3:5:6", result.Serialize());
        }

        [Test]
        public void SerializeDeserialize_RoundTrip()
        {
            var hand = Hand(
                (GlobalEnum.PokerSuit.Spade, 3),
                (GlobalEnum.PokerSuit.Spade, 4),
                (GlobalEnum.PokerSuit.Spade, 4),
                (GlobalEnum.PokerSuit.Heart, 5),
                (GlobalEnum.PokerSuit.Diamond, 9));

            var original = PatternEvaluator.Evaluate(hand);
            var s = original.Serialize();
            var round = PatternResult.Deserialize(s);

            Assert.AreEqual(s, round.Serialize(), "Serialization is not stable across a round-trip.");
            Assert.AreEqual(original.Matches.Count, round.Matches.Count);

            for (int i = 0; i < original.Matches.Count; i++)
            {
                Assert.AreEqual(original.Matches[i].Type, round.Matches[i].Type);
                Assert.AreEqual(original.Matches[i].Key, round.Matches[i].Key);
                Assert.AreEqual(original.Matches[i].StackCount, round.Matches[i].StackCount);
                Assert.AreEqual(original.Matches[i].CardCount, round.Matches[i].CardCount);
            }
        }

        [Test]
        public void Deserialize_MalformedInput_ReturnsEmpty_NoThrow()
        {
            Assert.DoesNotThrow(() =>
            {
                var r = PatternResult.Deserialize("garbage:nonsense|S:notanint:3|");
                // The only well-formed entry was filtered; malformed ones skipped.
                Assert.AreEqual(0, r.Matches.Count);
            });
        }

        [Test]
        public void Deserialize_NullAndEmpty_ReturnEmpty()
        {
            Assert.AreEqual(0, PatternResult.Deserialize(null).Matches.Count);
            Assert.AreEqual(0, PatternResult.Deserialize(string.Empty).Matches.Count);
        }

        // ─── Ordering stability ──────────────────────────────────────

        [Test]
        public void Matches_OrderedByTypeThenKey()
        {
            // Intentionally interleaved input; output must be Type asc, then Key asc.
            var hand = Hand(
                (GlobalEnum.PokerSuit.Club, 6),    // suit Club=3, number 6
                (GlobalEnum.PokerSuit.Spade, 2),   // suit Spade=0, number 2
                (GlobalEnum.PokerSuit.Heart, 3),   // suit Heart=1, number 3
                (GlobalEnum.PokerSuit.Spade, 4));  // suit Spade=0, number 4 → chain 2-3-4

            var result = PatternEvaluator.Evaluate(hand);
            var matches = result.Matches;

            for (int i = 1; i < matches.Count; i++)
            {
                bool ordered = matches[i].Type > matches[i - 1].Type ||
                               (matches[i].Type == matches[i - 1].Type &&
                                matches[i].Key >= matches[i - 1].Key);
                Assert.IsTrue(ordered,
                    $"Match at {i} ({matches[i].Type}:{matches[i].Key}) is out of order " +
                    $"after ({matches[i - 1].Type}:{matches[i - 1].Key}).");
            }
        }

        // ─── Empty / null input ──────────────────────────────────────

        [Test]
        public void EmptyInput_ReturnsEmptyResult_NeverNull()
        {
            var fromEmpty = PatternEvaluator.Evaluate(new List<CardSO>());
            Assert.IsNotNull(fromEmpty);
            Assert.IsNotNull(fromEmpty.Matches);
            Assert.AreEqual(0, fromEmpty.Matches.Count);
        }

        [Test]
        public void NullInput_ReturnsEmptyResult_NeverThrows()
        {
            Assert.DoesNotThrow(() =>
            {
                var r = PatternEvaluator.Evaluate((IList<CardSO>)null);
                Assert.IsNotNull(r);
                Assert.AreEqual(0, r.Matches.Count);
            });
            Assert.DoesNotThrow(() =>
            {
                var r = PatternEvaluator.Evaluate((IList<BaseCard>)null);
                Assert.IsNotNull(r);
                Assert.AreEqual(0, r.Matches.Count);
            });
        }
    }
}
