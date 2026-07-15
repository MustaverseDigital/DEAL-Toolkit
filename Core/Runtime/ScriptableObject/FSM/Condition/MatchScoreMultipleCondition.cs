using System;
using Mustaverse.DEAL.Poker;
using Mustaverse.DEAL.Scoring;
using System.Linq;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [System.Serializable]
    public class MatchRuleSet
    {
        public MatchRule[] rules;
    }

    [System.Serializable]
    public class MatchRule
    {
        public ActionActorParams subjects;
        public CheckScale subjectCheckScale;
        public ScoreCounterSO subjectCounter;
        public int[] subjectCounterParams;

        public ComparePatternType compareType;

        public int matchScore;
    }

    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Match Score Multiple", fileName = "MatchScoreMultiple_Condition")]
    public class MatchScoreMultipleCondition : ScriptableCondition
    {
        public MatchRuleSet[] ruleSets;

        public override bool Verify(DealFSM smc)
        {
            // for loop verify all MatchRule
            // if all rule is false, return false
            // if any rule is true, return true
            foreach (var ruleSet in ruleSets)
            {
                var valid = true;
                foreach (var rule in ruleSet.rules)
                {
                    if (!VerifyMatchRule(rule, smc))
                    {
                        valid = false;
                    }
                }
                if (valid)
                {
                    return true;
                }
            }
            return false;
        }

        public bool VerifyMatchRule(MatchRule rule, DealFSM smc)
        {
            BaseCard[] subjectCards;
            if (rule.subjectCheckScale == CheckScale.CurrentBuffer)
            {
                subjectCards = smc.GetActorDeck(rule.subjects)[0].CardPickBuffer.ToArray();
            }
            else
            {
                var allCards = new CardChoice()
                {
                    count = 0,
                    isRevealedToPicker = false,
                    rule = CardChoiceRule.All
                };
                subjectCards = smc.GetActorDeck(rule.subjects)[0].PickCards(allCards);
            }

            var subjectScore = ScoreCounterSO.Evaluate(rule.subjectCounter, subjectCards, rule.subjectCounterParams);

            if (rule.compareType.HasFlag(ComparePatternType.PointLarger) && subjectScore > rule.matchScore)
            {
                return true;
            }

            if (rule.compareType.HasFlag(ComparePatternType.PointSmaller) && subjectScore < rule.matchScore)
            {
                return true;
            }

            return rule.compareType.HasFlag(ComparePatternType.PointEqual) && subjectScore == rule.matchScore;
        }

        public void AddCardToScore(BaseCard card, ref int originalScore) //TODO: consider card number order like validate pattern
        {
            var suit = card.CardSO.Suit();
            var number = card.CardSO.Number();
            var (type, score) = card.Score;
            switch (type)
            {
                case NumberModifyType.Minus:
                    originalScore -= score;
                    break;
                case NumberModifyType.Multiply:
                    originalScore *= score;
                    break;
                case NumberModifyType.Divide:
                    originalScore /= score;
                    break;
                case NumberModifyType.Set:
                    originalScore = score;
                    break;
                default:
                case NumberModifyType.Add:
                    originalScore += score;
                    break;
            }
        }
    }
}