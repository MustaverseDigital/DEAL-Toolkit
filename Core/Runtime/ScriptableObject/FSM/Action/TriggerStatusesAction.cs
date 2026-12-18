using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// FSM action that triggers all active statuses matching a given phase.
    /// Place in FSM states at the appropriate lifecycle point.
    /// </summary>
    [CreateAssetMenu(fileName = "TriggerStatusesAction", menuName = "DEAL/FSM/Action/Status/Trigger Statuses")]
    [DealBlock(DealBlockIntent.Status,
        "Fires every active status that reacts at the chosen moment, such as before scoring or at the start of a round; durations do not go down.",
        "觸發所有在指定時機（例如計分前、回合開始）生效的狀態；不會扣減剩餘回合數。")]
    public class TriggerStatusesAction : ScriptableAction
    {
        [StatusPhase]
        [SerializeField] private string triggerPhase = StatusPhases.OnBeforeScore;

        public override void Execute(DealFSM smc)
        {
            var manager = StatusManager.Require(nameof(TriggerStatusesAction));
            if (manager == null) return;

            manager.TriggerStatuses(triggerPhase);
        }
    }
}
