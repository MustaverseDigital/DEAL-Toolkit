using System;
using Mustaverse.DEAL.Poker;
using Mustaverse.DEAL.Scoring;
using System.Linq;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Compare Score", fileName = "CompareScore_Condition")]
    public class CompareScoreCondition : ScriptableCondition
    {
        [SerializeField] protected ActionActorParams subjectActorParams;
        [SerializeField] protected CheckScale subjectCheckScale;
        [SerializeField] protected ScoreCounterSO subjectCounter;
        [SerializeField] protected int[] subjectCounterParams;

        [SerializeField] protected ComparePatternType compareType;
        
        [SerializeField] protected ActionActorParams controlActorParams;
        [SerializeField] protected CheckScale controlCheckScale;
        [SerializeField] protected ScoreCounterSO controlCounter;
        [SerializeField] protected int[] controlCounterParams;

        public override bool Verify(DealFSM smc)
        {
            BaseCard[] subjectCards;
            BaseCard[] controlCards;
            var subjectDeck = smc.GetActorDeck(subjectActorParams)[0];
            var controlDeck = smc.GetActorDeck(controlActorParams)[0];
            if (subjectCheckScale == CheckScale.CurrentBuffer)
            {
                subjectCards = subjectDeck.CardPickBuffer.ToArray();
            }
            else
            {
                var allCards = new CardChoice()
                {
                    count = 0,
                    isRevealedToPicker = false,
                    rule = CardChoiceRule.All
                };
                subjectCards = subjectDeck.PickCards(allCards);
            }
            if (controlCheckScale == CheckScale.CurrentBuffer)
            {
                controlCards = controlDeck.CardPickBuffer.ToArray();
            }
            else
            {
                var allCards = new CardChoice()
                {
                    count = 0,
                    isRevealedToPicker = false,
                    rule = CardChoiceRule.All
                };
                controlCards = controlDeck.PickCards(allCards);
            }

            var subjectScore = ScoreCounterSO.Evaluate(subjectCounter, subjectCards, subjectCounterParams);
            var controlScore = ScoreCounterSO.Evaluate(controlCounter, controlCards, controlCounterParams);
            DealLogger.Log(LogCategory.GameLogic, $"Score: subject {subjectScore}, control {controlScore}\ncompare type ({compareType.ToString()})");

            if (compareType.HasFlag(ComparePatternType.PointLarger) && subjectScore > controlScore)
            {
                return true;
            }

            if (compareType.HasFlag(ComparePatternType.PointSmaller) && subjectScore < controlScore)
            {
                return true;
            }

            return compareType.HasFlag(ComparePatternType.PointEqual) && subjectScore == controlScore;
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