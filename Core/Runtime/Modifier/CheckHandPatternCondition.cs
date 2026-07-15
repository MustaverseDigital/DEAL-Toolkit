using System;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using UnityEngine;
using PHEval;

namespace Mustaverse.DEAL.Modifier
{
    [CreateAssetMenu(fileName = "CheckHandPatternCondition", menuName = "DEAL/Modifier/Condition/Check Hand Pattern")]
    [Serializable]
    public class CheckHandPatternCondition : CheckHandCondition
    {
        [SerializeField]
        protected Rank.Category targetRankCategory;

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            // Prefer reading the canonical rank category written by
            // CombineEvalScoreAction on LocalPlayer.myRankCategory. That string
            // is computed once per round from the correct middle-deck cards
            // (the 5 poker cards dealt to the scoring slot each round), so we
            // don't have to re-evaluate from a card list whose actor/scale
            // wiring on the trait may not point at the right 5 cards.
            string currentRank = ReadCurrentRankCategory();
            if (!string.IsNullOrEmpty(currentRank))
            {
                bool match = RankContains(targetRankCategory, currentRank);
                if (!match && checkCards != null) checkCards.Clear();
                return match;
            }

            // Fallback: legacy card-list evaluation for callers that fire
            // before CombineEvalScoreAction has populated myRankCategory (e.g.
            // editor tooling, tests).
            return base.Verify(modifierTrait, ref checkCards);
        }

        protected override bool CheckCards(IList<BaseCard> cards)
        {
            var rankScore = HandEvaluator.Eval(cards);
            var rankCategory = Rank.GetCategory(rankScore);
            if (targetRankCategory == rankCategory) return true;
            return CategoryContains(targetRankCategory, rankCategory);
        }

        private static bool CategoryContains(Rank.Category required, Rank.Category actual)
        {
            if (required == actual) return true;
            return required switch
            {
                Rank.Category.Flush => actual == Rank.Category.StraightFlush,
                Rank.Category.Straight => actual == Rank.Category.StraightFlush,
                Rank.Category.StraightFlush => false,
                Rank.Category.FourOfAKind => false,
                Rank.Category.FullHouse => false,
                Rank.Category.HighCard => true,
                Rank.Category.OnePair => actual == Rank.Category.TwoPair ||
                                         actual == Rank.Category.ThreeOfAKind ||
                                         actual == Rank.Category.FourOfAKind ||
                                         actual == Rank.Category.FullHouse,
                Rank.Category.TwoPair => actual == Rank.Category.FourOfAKind ||
                                         actual == Rank.Category.FullHouse,
                Rank.Category.ThreeOfAKind => actual == Rank.Category.FourOfAKind ||
                                              actual == Rank.Category.FullHouse,
                _ => false
            };
        }

        private static string ReadCurrentRankCategory()
        {
            var engine = DealEngine.Instance;
            if (engine == null || engine.StateMachineComponent == null) return null;
            var decks = engine.StateMachineComponent.GetActorDeck(
                new ActionActorParams { type = ActionActor.LocalPlayer });
            if (decks == null) return null;
            for (int i = 0; i < decks.Length; i++)
            {
                var d = decks[i];
                if (d == null) continue;
                var prop = d.GetCustomProperty("myRankCategory");
                if (prop?.value is string s && !string.IsNullOrEmpty(s)) return s;
            }
            return null;
        }

        // Match the canonical Rank.Category against the string written by
        // HandEvaluator.DescribeRankCategory. Normalisation strips spaces /
        // hyphens / case so "Full House", "fullhouse", "FULL_HOUSE" all match
        // Rank.Category.FullHouse.
        private static bool RankContains(Rank.Category required, string actual)
        {
            var actNorm = Normalize(actual);
            // Exact match
            if (actNorm == CategoryToCanonical(required)) return true;
            // Hierarchy: a stronger hand contains a weaker pattern.
            switch (required)
            {
                case Rank.Category.HighCard:
                    return true;
                case Rank.Category.OnePair:
                    return actNorm == "twopair" || actNorm == "threeofakind" ||
                           actNorm == "fourofakind" || actNorm == "fullhouse";
                case Rank.Category.TwoPair:
                    return actNorm == "fourofakind" || actNorm == "fullhouse";
                case Rank.Category.ThreeOfAKind:
                    return actNorm == "fourofakind" || actNorm == "fullhouse";
                case Rank.Category.Straight:
                    return actNorm == "straightflush";
                case Rank.Category.Flush:
                    return actNorm == "straightflush";
                default:
                    return false;
            }
        }

        private static string CategoryToCanonical(Rank.Category c) => c switch
        {
            Rank.Category.HighCard => "highcard",
            Rank.Category.OnePair => "onepair",
            Rank.Category.TwoPair => "twopair",
            Rank.Category.ThreeOfAKind => "threeofakind",
            Rank.Category.Straight => "straight",
            Rank.Category.Flush => "flush",
            Rank.Category.FullHouse => "fullhouse",
            Rank.Category.FourOfAKind => "fourofakind",
            Rank.Category.StraightFlush => "straightflush",
            _ => string.Empty,
        };

        private static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Replace(" ", "").Replace("-", "").Replace("_", "").ToLowerInvariant();
        }
    }
}