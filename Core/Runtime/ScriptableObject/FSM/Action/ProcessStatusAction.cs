using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// FSM action that triggers all active statuses matching a given phase.
    /// Place in FSM states at the appropriate lifecycle point.
    /// </summary>
    [CreateAssetMenu(fileName = "ProcessStatusAction", menuName = "DEAL/FSM/Action/Status/Process Status")]
    public class ProcessStatusAction : ScriptableAction
    {
        [StatusPhase]
        [SerializeField] private string triggerPhase = StatusPhases.OnBeforeScore;

        public override void Execute(DealFSM smc)
        {
            if (StatusManager.Instance == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "ProcessStatusAction: StatusManager not found.");
                return;
            }

            StatusManager.Instance.TriggerStatuses(triggerPhase);
        }
    }
}
