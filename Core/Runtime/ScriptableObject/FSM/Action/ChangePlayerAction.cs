using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Change Player", fileName = "ChangePlayerAction")]
    public class ChangePlayerAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams actor;

        public override void Execute(DealFSM smc)
        {
            if (smc.CurrentAvatar.IsMine)
            {
                var payload = new StateEventPayload()
                {
                    eventKey = "ChangePlayer",
                    data = new TargetActorData()
                    {
                        actor = actor
                    }
                };
                NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, payload);
                DealLogger.Log(LogCategory.FSM, "2-ChangePlayerAction");
            }
        }
    }
}