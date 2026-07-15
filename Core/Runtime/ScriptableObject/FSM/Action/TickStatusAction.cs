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
    public class TickStatusAction : ScriptableAction
    {
        public override void Execute(DealFSM smc)
        {
            if (StatusManager.Instance == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "TickStatusAction: StatusManager not found.");
                return;
            }

            StatusManager.Instance.TickAll();
        }
    }
}
