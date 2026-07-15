using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Scoring/Compare Property", fileName = "ComparePropertyAction")]
    public class ComparePropertyAction : ScriptableAction
    {
        [SerializeField] protected ActionActorParams subjectActorParams;
        [SerializeField] private string subjectPropertyName;

        [SerializeField] protected ComparePatternType compareType;
        
        [SerializeField] protected ActionActorParams controlActorParams;
        [SerializeField] private string controlPropertyName;

        [SerializeField] private string outputPropertyName;

        public override void Execute(DealFSM smc)
        {
            var subjectDeck = smc.GetActorDeck(subjectActorParams)[0];
            var controlDeck = smc.GetActorDeck(controlActorParams)[0];
            
            if (!subjectDeck.CustomProperties
                .TryGetValue(subjectPropertyName, out var subjectProp))
            {
                DealLogger.LogError(LogCategory.FSM, $"actorPropertyName {subjectPropertyName} not found on actor {subjectActorParams.type.ToString()}.");
                subjectProp = new GenericProperty()
                {
                    type = GlobalEnum.PropertyType.Int,
                    value = 0
                };
            }
            if (!controlDeck.CustomProperties
                .TryGetValue(controlPropertyName, out var controlProp))
            {
                DealLogger.LogError(LogCategory.FSM, $"controlPropertyName {controlPropertyName} not found on control {controlActorParams.type.ToString()}.");
                controlProp = new GenericProperty()
                {
                    type = GlobalEnum.PropertyType.Int,
                    value = 0
                };
            }
            if (controlProp.type != GlobalEnum.PropertyType.Int || controlProp.type != GlobalEnum.PropertyType.Int)
            {
                DealLogger.LogError(LogCategory.FSM, "Only support int type comparison for now.");
                return;
            }
            var subjectValue = (int)subjectProp.value;
            var controlValue = (int)controlProp.value;
            
            if (!subjectDeck.CustomProperties
                .TryGetValue(outputPropertyName, out var subjectScoreProp))
            {
                DealLogger.LogError(LogCategory.FSM, $"outputPropertyName {outputPropertyName} not found on actor {subjectActorParams.type.ToString()}.");
                subjectScoreProp = new GenericProperty()
                {
                    type = GlobalEnum.PropertyType.Int,
                    value = 0
                };
            }
            if (!controlDeck.CustomProperties
                .TryGetValue(outputPropertyName, out var controlScoreProp))
            {
                DealLogger.LogError(LogCategory.FSM, $"outputPropertyName {outputPropertyName} not found on control {controlActorParams.type.ToString()}.");
                controlScoreProp = new GenericProperty()
                {
                    type = GlobalEnum.PropertyType.Int,
                    value = 0
                };
            }
            if (subjectScoreProp.type != GlobalEnum.PropertyType.Int || controlScoreProp.type != GlobalEnum.PropertyType.Int)
            {
                DealLogger.LogError(LogCategory.FSM, "Only support int type comparison for now.");
                return;
            }
            var subjectScore = (int)subjectScoreProp.value;
            var controlScore = (int)controlScoreProp.value;

            if (subjectValue > controlValue)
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
            else if (subjectValue < controlValue)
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
            
            subjectDeck.SetCustomProperties(outputPropertyName, subjectScore);
            controlDeck.SetCustomProperties(outputPropertyName, controlScore);
        }
    }
}