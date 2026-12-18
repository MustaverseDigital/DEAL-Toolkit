using Mustaverse.DEAL.Blocks;
using System;
using Mustaverse.DEAL.Poker;
using Mustaverse.DEAL.Scoring;
using System.Linq;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    /// <summary> What the other side of a <see cref="CompareScoreCondition"/> is. </summary>
    public enum ScoreControlScope
    {
        /// <summary> The first pile of the chosen side. </summary>
        FirstPile = 0,
        /// <summary> Every pile of the chosen side; the comparison has to hold against each one. </summary>
        EveryChosenPile = 1,
    }

    /// <summary>
    /// Compares one side's card score with another's. Replaces the former Compare Score Against Multiple
    /// condition, which is now the Every Chosen Pile option.
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Compare Score", fileName = "CompareScore_Condition")]
    [DealBlock(DealBlockIntent.Evaluate,
        "True when one side's card score is greater than, less than or equal to another side's, or to every chosen pile's; each side has its own counter and card scope.",
        "一方的牌分與另一方（或每一個指定牌堆）的牌分比較（大於、小於、等於）成立時成立；雙方的計分方式與取牌範圍各自設定。",
        Notes = "With Every Chosen Pile, the first side's own pile is left out, so 'greater than every player' can pass.",
        NotesZh = "選「每一個指定牌堆」時不會和自己的牌堆比，所以「比每位玩家都大」才有可能成立。")]
    public class CompareScoreCondition : ScriptableCondition
    {
        [SerializeField] protected ActionActorParams subjectActorParams;
        [SerializeField] protected CheckScale subjectCheckScale;
        [SerializeField] protected ScoreCounterSO subjectCounter;
        [SerializeField] protected int[] subjectCounterParams;

        [SerializeField] protected ComparePatternType compareType;

        [Tooltip("First Pile: compare with the other side's first pile. Every Chosen Pile: the comparison has to hold against each pile of the other side (the first side's own pile is left out).")]
        [SerializeField] protected ScoreControlScope control = ScoreControlScope.FirstPile;
        [SerializeField] protected ActionActorParams controlActorParams;
        [SerializeField] protected CheckScale controlCheckScale;
        [SerializeField] protected ScoreCounterSO controlCounter;
        [SerializeField] protected int[] controlCounterParams;

        public override bool Verify(DealFSM smc)
        {
            var subjectDeck = smc.GetActorDeck(subjectActorParams)[0];
            var subjectScore = ScoreCounterSO.Evaluate(subjectCounter, CardsOf(subjectDeck, subjectCheckScale), subjectCounterParams);

            if (control == ScoreControlScope.EveryChosenPile)
            {
                foreach (var controlDeck in smc.GetActorDeck(controlActorParams))
                {
                    if (controlDeck == subjectDeck) continue;
                    var score = ScoreCounterSO.Evaluate(controlCounter, CardsOf(controlDeck, controlCheckScale), controlCounterParams);
                    if (!Holds(subjectScore, score)) return false;
                }
                return true;
            }

            var firstControlDeck = smc.GetActorDeck(controlActorParams)[0];
            var controlScore = ScoreCounterSO.Evaluate(controlCounter, CardsOf(firstControlDeck, controlCheckScale), controlCounterParams);
            DealLogger.Log(LogCategory.GameLogic, $"Score: subject {subjectScore}, control {controlScore}\ncompare type ({compareType.ToString()})");
            return Holds(subjectScore, controlScore);
        }

        private static BaseCard[] CardsOf(CardHolder deck, CheckScale scale)
        {
            if (scale == CheckScale.CurrentBuffer) return deck.CardPickBuffer.ToArray();
            return deck.PickCards(new CardChoice { count = 0, isRevealedToPicker = false, rule = CardChoiceRule.All });
        }

        private bool Holds(int subjectScore, int controlScore) =>
            (compareType.HasFlag(ComparePatternType.PointLarger) && subjectScore > controlScore) ||
            (compareType.HasFlag(ComparePatternType.PointSmaller) && subjectScore < controlScore) ||
            (compareType.HasFlag(ComparePatternType.PointEqual) && subjectScore == controlScore);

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