using System.Collections.Generic;
using NUnit.Framework;
using Mustaverse.DEAL.Pattern;
using Mustaverse.DEAL.Modifier;
using Req = Mustaverse.DEAL.Modifier.CompositePatternCondition.PatternRequirement;
using Mode = Mustaverse.DEAL.Modifier.CompositePatternCondition.CombineMode;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Verifies the pure evaluation core of <see cref="CompositePatternCondition"/> — the
    /// poker-composite hands that a single SuitMatch/NumberMatch/NumberChain check can't express
    /// (Two Pair, Full House, Straight/Royal Flush) plus the inverted High Card gate. Uses
    /// <see cref="PatternResult.Deserialize"/> to build hands from the same serialized "myPatterns"
    /// string the runtime consumes, so the test exercises the real data path.
    /// </summary>
    public class CompositePatternConditionTests
    {
        // Serialized-pattern helpers mirror PatternResult.Serialize():
        //   N:{number}:{stack}   S:{suitInt}:{stack}   C:{startNumber}:{length}:{cardCount}
        private static PatternResult Hand(string s) => PatternResult.Deserialize(s);

        private static bool Eval(PatternResult r, Mode mode, bool invert, params Req[] reqs)
            => CompositePatternCondition.Matches(r, new List<Req>(reqs), mode, invert);

        // ---- recipe factories (the presets a designer would author) ----

        private static Req Group(PatternType t, int minStack, int minGroups = 1)
            => new Req { type = t, minStack = minStack, minGroups = minGroups };

        private static Req ChainFrom(int startKey, int len)
            => new Req { type = PatternType.NumberChain, minStack = len, minGroups = 1, matchKey = true, requiredKey = startKey };

        // Two Pair = 2 distinct NumberMatch groups, each >= 2.
        private static bool IsTwoPair(PatternResult r)
            => Eval(r, Mode.All, false, Group(PatternType.NumberMatch, 2, minGroups: 2));

        // Full House = one NumberMatch >= 3 AND >= 2 groups >= 2 (trips + a second pair).
        private static bool IsFullHouse(PatternResult r)
            => Eval(r, Mode.All, false,
                    Group(PatternType.NumberMatch, 3, minGroups: 1),
                    Group(PatternType.NumberMatch, 2, minGroups: 2));

        // Straight Flush = chain length >= 5 AND suit stack >= 5.
        private static bool IsStraightFlush(PatternResult r)
            => Eval(r, Mode.All, false,
                    Group(PatternType.NumberChain, 5),
                    Group(PatternType.SuitMatch, 5));

        // Royal Flush = Straight Flush whose chain starts at 10.
        private static bool IsRoyalFlush(PatternResult r)
            => Eval(r, Mode.All, false,
                    ChainFrom(10, 5),
                    Group(PatternType.SuitMatch, 5));

        // High Card = none of (pair, flush>=5, chain>=5).
        private static bool IsHighCard(PatternResult r)
            => Eval(r, Mode.Any, true,
                    Group(PatternType.NumberMatch, 2),
                    Group(PatternType.SuitMatch, 5),
                    Group(PatternType.NumberChain, 5));

        // ---------------------------------------------------------------- Two Pair

        [Test]
        public void TwoPair_TwoDistinctPairs_Passes()
            => Assert.IsTrue(IsTwoPair(Hand("N:5:2|N:9:2")));

        [Test]
        public void TwoPair_SinglePair_Fails()
            => Assert.IsFalse(IsTwoPair(Hand("N:5:2")));

        [Test]
        public void TwoPair_TripsOnly_Fails() // trips is one group, not two
            => Assert.IsFalse(IsTwoPair(Hand("N:5:3")));

        // ---------------------------------------------------------------- Full House

        [Test]
        public void FullHouse_TripsPlusPair_Passes()
            => Assert.IsTrue(IsFullHouse(Hand("N:5:3|N:9:2")));

        [Test]
        public void FullHouse_TwoPair_Fails() // no trips
            => Assert.IsFalse(IsFullHouse(Hand("N:5:2|N:9:2")));

        [Test]
        public void FullHouse_QuadsAlone_Fails() // one group only
            => Assert.IsFalse(IsFullHouse(Hand("N:5:4")));

        [Test]
        public void FullHouse_QuadsPlusPair_Passes() // 4 satisfies >=3 and both >=2
            => Assert.IsTrue(IsFullHouse(Hand("N:5:4|N:9:2")));

        // ---------------------------------------------------------------- Straight / Royal Flush

        [Test]
        public void StraightFlush_ChainAndFlush_Passes()
            => Assert.IsTrue(IsStraightFlush(Hand("C:3:5:5|S:0:5")));

        [Test]
        public void StraightFlush_FlushWithoutChain_Fails()
            => Assert.IsFalse(IsStraightFlush(Hand("S:0:5")));

        [Test]
        public void StraightFlush_ChainWithoutFlush_Fails()
            => Assert.IsFalse(IsStraightFlush(Hand("C:3:5:5")));

        [Test]
        public void RoyalFlush_ChainStartsAt10_Passes()
            => Assert.IsTrue(IsRoyalFlush(Hand("C:10:5:5|S:0:5")));

        [Test]
        public void RoyalFlush_ChainStartsAt9_Fails() // right shape, wrong key
            => Assert.IsFalse(IsRoyalFlush(Hand("C:9:5:5|S:0:5")));

        // ---------------------------------------------------------------- High Card (inverted)

        [Test]
        public void HighCard_NothingMeaningful_Passes()
            => Assert.IsTrue(IsHighCard(Hand("")));

        [Test]
        public void HighCard_HasAPair_Fails()
            => Assert.IsFalse(IsHighCard(Hand("N:5:2")));

        // ---------------------------------------------------------------- core semantics

        [Test]
        public void EmptyRequirements_All_IsVacuousTrue()
            => Assert.IsTrue(CompositePatternCondition.Matches(PatternResult.Empty, new List<Req>(), Mode.All, false));

        [Test]
        public void EmptyRequirements_Any_IsFalse()
            => Assert.IsFalse(CompositePatternCondition.Matches(PatternResult.Empty, new List<Req>(), Mode.Any, false));

        [Test]
        public void NullResult_DoesNotThrow_AndFailsHand()
            => Assert.IsFalse(IsFullHouse(null));
    }
}
