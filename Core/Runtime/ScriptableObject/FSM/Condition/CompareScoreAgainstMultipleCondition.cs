using System;
using System.Linq;
using Mustaverse.DEAL.Scoring;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Compare Score Against Multiple", fileName = "CompareScoreAgainstMultiple_Condition")]
    public class CompareScoreAgainstMultipleCondition : CompareScoreCondition
    {
        public static readonly ActionActor[] SupportedControlActors = new ActionActor[]
        {
            ActionActor.AllPlayer,
        };

        public override bool Verify(DealFSM smc)
        {
            if (!SupportedControlActors.Contains(controlActorParams.type))
            {
                throw new NotImplementedException();
            }

            BaseCard[] subjectCards;
            BaseCard[][] controlCards;
            var subjectDeck = smc.GetActorDeck(subjectActorParams)[0];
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
                throw new NotImplementedException();
                // TODO: Move card choice buffer from smc to card holder so that every holder can have their own buffer
            }
            else
            {
                var allCards = new CardChoice()
                {
                    count = 0,
                    isRevealedToPicker = false,
                    rule = CardChoiceRule.All
                };
                var decks = smc.GetActorDeck(controlActorParams);
                controlCards = new BaseCard[decks.Length][];
                for (var i = 0; i < decks.Length; i++)
                {
                    controlCards[i] = decks[i].PickCards(allCards);
                }
            }

            var subjectScore = ScoreCounterSO.Evaluate(subjectCounter, subjectCards, subjectCounterParams);
            var controlScores = new int[controlCards.Length];
            for (var i = 0; i < controlCards.Length; i++)
            {
                controlScores[i] = ScoreCounterSO.Evaluate(controlCounter, controlCards[i], controlCounterParams);
                if (!compareType.HasFlag(ComparePatternType.PointLarger) && subjectScore > controlScores[i])
                {
                    return false;
                }
                if (!compareType.HasFlag(ComparePatternType.PointSmaller) && subjectScore < controlScores[i])
                {
                    return false;
                }
                if (!compareType.HasFlag(ComparePatternType.PointEqual) && subjectScore == controlScores[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}