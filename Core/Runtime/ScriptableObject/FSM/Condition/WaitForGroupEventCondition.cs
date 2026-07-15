using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Wait For Group Event", fileName = "WaitForGroupEvent_Condition")]
    public class WaitForGroupEventCondition : WaitEventCondition
    {
        [SerializeField] protected ActionActorParams targetActorParams;

        public override bool Verify(DealFSM smc)
        {
            var targetActors = smc.GetActorAvatars(targetActorParams);
            foreach (var actor in targetActors)
            {
                var targetEventKey = $"{eventName}_{actor.ViewId}";
                if (!smc.eventDictionary.ContainsKey(targetEventKey) || !smc.eventDictionary[targetEventKey])
                {
                    // Debug.Log($"WaitForGroupEventCondition: {targetEventKey}; Result: False");
                    return false;
                }
            }

            foreach (var actor in targetActors)
            {
                var targetEventKey = $"{eventName}_{actor.ViewId}";
                smc.eventDictionary[targetEventKey] = false;
            }
            DealLogger.Log(LogCategory.Event, $"WaitForGroupEventCondition: {eventName}; Result: True");
            return true;
        }
    }
}