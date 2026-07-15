using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Compare Player Property",
        fileName = "ComparePlayerProperty_Condition")]
    public class ComparePlayerPropertyCondition : ScriptableCondition
    {
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private string actorPropertyName;
        
        [SerializeField] private ComparePatternType compareType;
        
        [SerializeField] private ActionActorParams controlActorParams;
        [SerializeField] private string controlPropertyName;


        public override bool Verify(DealFSM smc)
        {
            var actorDeck = smc.GetActorDeck(subjectActorParams)[0];
            var controlDeck = smc.GetActorDeck(controlActorParams)[0];
            
            if (!actorDeck.CustomProperties
                .TryGetValue(actorPropertyName, out var actorProp))
            {
                DealLogger.LogError(LogCategory.FSM, $"actorPropertyName {actorPropertyName} not found on actor {subjectActorParams.type.ToString()}.");
                actorProp = new GenericProperty()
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
                return false;
            }
            var actorValue = (int)actorProp.value;
            var controlValue = (int)controlProp.value;
            
            return (compareType.HasFlag(ComparePatternType.PointLarger) && actorValue > controlValue) ||
                   (compareType.HasFlag(ComparePatternType.PointSmaller) && actorValue < controlValue) ||
                   (compareType.HasFlag(ComparePatternType.PointEqual) && actorValue == controlValue);
        }
    }
}