using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Event/Update State Event", fileName = "UpdateStateEventAction")]
    public class UpdateStateEventAction : ScriptableAction
    {
        [SerializeField] private string eventName = "";

        public override void Execute(DealFSM smc)
        {
            var payload = new StateEventPayload()
            {
                eventKey = eventName,
            };
            NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, payload);
        }
    }
}