using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Event/Update BlackBoard", fileName = "UpdateBlackBoardAction")]
    public class UpdateBlackBoardAction : ScriptableAction
    {
        [SerializeField] private bool[] actorParams;

        public override void Execute(DealFSM smc)
        {
            smc.WaitSystemLock = actorParams[0];
            DealLogger.Log(LogCategory.FSM, "UpdateBlackBoardAction");
        }
    }
}