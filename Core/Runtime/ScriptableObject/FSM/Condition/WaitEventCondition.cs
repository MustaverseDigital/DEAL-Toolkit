using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Wait Event", fileName = "WaitEvent_Condition")]
    public class WaitEventCondition : ScriptableCondition
    {
        [SerializeField] protected string eventName = "";

        public override bool Verify(DealFSM smc)
        {
            if (smc.eventDictionary.ContainsKey(eventName) && smc.eventDictionary[eventName])
            {
                smc.eventDictionary[eventName] = false;
                return true;
            }

            return false;
        }

    }
}