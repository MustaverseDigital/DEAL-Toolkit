using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Change Player", fileName = "ChangePlayerAction")]
    [DealBlock(DealBlockIntent.TurnAndFlow,
        "Hands the turn to another player; the actor field picks who becomes the current player (next, previous, a specific seat and so on).",
        "把回合交給另一位玩家，由 actor 欄位指定誰成為當前玩家（下一位、上一位、指定座位等）。")]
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