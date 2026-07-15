using Mustaverse.DEAL.Scoring;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Scoring/Compare Card Value", fileName = "CompareCardValueAction")]
    public class CompareCardValueAction : ScriptableAction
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
        
        [SerializeField] private string propertyName;

        public override void Execute(DealFSM smc)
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

            var subjectCardValue = ScoreCounterSO.Evaluate(subjectCounter, subjectCards, subjectCounterParams);
            var controlCardValue = ScoreCounterSO.Evaluate(controlCounter, controlCards, controlCounterParams);

            if (!subjectDeck.CustomProperties.ContainsKey(propertyName))
            {
                subjectDeck.SetCustomProperties(propertyName, 0);
            }
            if (!controlDeck.CustomProperties.ContainsKey(propertyName))
            {
                controlDeck.SetCustomProperties(propertyName, 0);
            }
            var subjectScoreProperty = subjectDeck.GetCustomProperty(propertyName);
            var controlScoreProperty = controlDeck.GetCustomProperty(propertyName);
            if (!(subjectScoreProperty.type == GlobalEnum.PropertyType.Int && controlScoreProperty.type == GlobalEnum.PropertyType.Int))
            {
                DealLogger.LogError(LogCategory.FSM, "Property type is not int");
                return;
            }
            var subjectScore = (int) subjectScoreProperty.value;
            var controlScore = (int) controlScoreProperty.value;
            
            if (subjectCardValue > controlCardValue)
            {
                if (compareType.HasFlag(ComparePatternType.PointLarger))
                {
                    subjectScore++;
                }
                else if (compareType.HasFlag(ComparePatternType.PointSmaller))
                {
                    controlScore++;
                }
            }
            else if (subjectCardValue < controlCardValue)
            {
                if (compareType.HasFlag(ComparePatternType.PointLarger))
                {
                    controlScore++;
                }
                else if (compareType.HasFlag(ComparePatternType.PointSmaller))
                {
                    subjectScore++;
                }
            }
            else
            {
                if (compareType.HasFlag(ComparePatternType.PointEqual))
                {
                    subjectScore++;
                    controlScore++;
                }
            }
            
            subjectDeck.SetCustomProperties(propertyName, subjectScore);
            controlDeck.SetCustomProperties(propertyName, controlScore);
        }
    }
}