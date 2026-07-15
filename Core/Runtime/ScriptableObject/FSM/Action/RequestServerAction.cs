using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Event/Request Server", fileName = "RequestServerAction")]
    public class RequestServerAction : ScriptableAction
    {
        [SerializeField] private string eventName = "";
        [SerializeField] private string response = "";

        public override void Execute(DealFSM smc)
        {
            DealLogger.Log(LogCategory.Network, $"RequestServerAction: {eventName} {response}");
            var payload = new StateEventPayload()
            {
                eventKey = eventName,
                data = response
            };
            NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, payload);
        }
    }
}