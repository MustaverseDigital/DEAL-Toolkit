using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Stop Countdown", fileName = "StopCountDownAction")]
    public class StopCountDownAction : ScriptableAction
    {
        public override void Execute(DealFSM smc)
        {
            // smc.RequestTimedLock(countDown);
            var payload = new BasePayload()
            {
                eventKey = "StopCountDown"
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }
    }
}