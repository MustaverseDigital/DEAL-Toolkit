using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Eliminate Player", fileName = "EliminatePlayerAction")]
    public class EliminatePlayerAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams actor;

        public override void Execute(DealFSM smc)
        {
            if (smc.CurrentAvatar.IsMine)
            {
                //photon event is too slow for FSM check
                smc.CurrentAvatar.IsEliminated = true;

                DealLogger.Log(LogCategory.FSM, "Raise EliminatePlayer");
                var payload = new StateEventPayload()
                {
                    eventKey = "EliminatePlayer",
                    data = new TargetActorData()
                    {
                        actor = actor,
                    }
                };
                NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, payload);
            }
        }
    }
}