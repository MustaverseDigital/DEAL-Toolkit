using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Event/Raise View Event", fileName = "RaiseViewEventAction")]
    public class RaiseViewEventAction : ScriptableAction
    {
        [SerializeField] private string eventName = "";

        public override void Execute(DealFSM smc)
        {
            var payload = new BasePayload()
            {
                eventKey = eventName,
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }
    }
}