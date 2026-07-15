using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Start Countdown Property", fileName = "StartCountDownPlayerPropertyAction")]
    public class StartCountDownPlayerPropertyAction : ScriptableAction
    {
        // Instead of using given value, get both maxTime and duration from player property
        // and use them to start the countdown
        [SerializeField] protected bool hasMaxTime;
        [SerializeField] private ActionActorParams propertyOwnerParams;
        [SerializeField] private string maxTimePropertyName;
        [SerializeField] private string durationPropertyName;
        
        public override void Execute(DealFSM smc)
        {
            var propertyOwner = smc.GetActorDeck(propertyOwnerParams)[0];

            var maxTime = 0f;
            if (hasMaxTime)
            {
                var maxTimeProp = propertyOwner.GetCustomProperty(maxTimePropertyName);
                if (maxTimeProp.type == GlobalEnum.PropertyType.Float)
                {
                    maxTime = (float)maxTimeProp.value;
                }
                else
                {
                    DealLogger.LogError(LogCategory.FSM, $"Property {maxTimePropertyName} is not a Number type.");
                    return;
                }
            }
            var duration = 0f;
            var durationProp = propertyOwner.GetCustomProperty(durationPropertyName);
            if (durationProp.type == GlobalEnum.PropertyType.Float)
            {
                duration = (float)durationProp.value;
            }
            else
            {
                DealLogger.LogError(LogCategory.FSM, $"Property {durationPropertyName} is not a Number type.");
                return;
            }
            
            var payload = new BasePayload()
            {
                data = new CountdownData()
                {
                    maxTime = maxTime,
                    duration = duration,
                    callbackEventKey = "StartCountDown",
                }
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }
        
        
    }
}