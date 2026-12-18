using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Player/Reverse Player Order", fileName = "ReversePlayerOrderAction")]
    [DealBlock(DealBlockIntent.TurnAndFlow,
        "Reverses the direction turns pass around the table; next player and previous player swap meaning until it is reversed again.",
        "反轉出牌方向：「下一位」與「上一位」互換，直到再次反轉為止。",
        Notes = "With two players the turn still passes to the other player. A new round started with a restart returns to the original direction.",
        NotesZh = "只有兩位玩家時，回合仍然交給另一位。用重新開始啟動的新一局會回到原本的方向。")]
    public class ReversePlayerOrderAction : ScriptableAction
    {
        /// <summary>Name of the flow signal the built-in handler listens for.</summary>
        public const string EventKey = "ReversePlayerOrder";

        public override void Execute(DealFSM smc)
        {
            if (!smc.CurrentAvatar.IsMine) return;

            NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, new StateEventPayload
            {
                eventKey = EventKey
            });
        }
    }
}
