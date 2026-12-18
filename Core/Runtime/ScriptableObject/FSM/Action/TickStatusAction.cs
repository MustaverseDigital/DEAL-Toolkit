using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// FSM action that ticks all active statuses at round boundaries.
    /// Decrements durations, fires OnTick, removes expired statuses.
    /// Place at round end in the FSM.
    /// </summary>
    [CreateAssetMenu(fileName = "TickStatusAction", menuName = "DEAL/FSM/Action/Status/Tick Status")]
    [DealBlock(DealBlockIntent.Status,
        "Moves every active status forward one round: runs per-round effects, lowers remaining durations and removes the expired ones.",
        "讓所有狀態經過一回合：執行每回合的效果、扣減剩餘回合數並移除到期的狀態。",
        Notes = "Place it at the end of a round.",
        NotesZh = "放在回合結束時。")]
    public class TickStatusAction : ScriptableAction
    {
        public override void Execute(DealFSM smc)
        {
            var manager = StatusManager.Require(nameof(TickStatusAction));
            if (manager == null) return;

            manager.TickAll();
        }
    }
}
