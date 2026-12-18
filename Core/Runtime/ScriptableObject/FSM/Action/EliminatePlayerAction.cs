using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Eliminate Player", fileName = "EliminatePlayerAction")]
    [DealBlock(DealBlockIntent.WinLose,
        "Knocks a player out of the game; the actor field picks which player.",
        "淘汰一名玩家，由 actor 欄位指定是哪一位。")]
    public class EliminatePlayerAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams actor;

        public override void Execute(DealFSM smc)
        {
            if (smc.CurrentAvatar.IsMine)
            {
                // The network event is too slow for conditions checked in the same frame,
                // so mark the chosen player here as well; the event handler does the bookkeeping.
                var eliminated = smc.GetActorAvatar(actor);
                if (eliminated == null)
                {
                    DealLogger.LogError(LogCategory.FSM, $"EliminatePlayerAction '{name}': actor {actor.type} resolved to no player.");
                    return;
                }
                eliminated.IsEliminated = true;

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