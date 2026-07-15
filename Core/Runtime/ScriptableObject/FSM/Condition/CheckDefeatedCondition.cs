using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Check Defeated", fileName = "CheckDefeated_Condition")]
    public class CheckDefeatedCondition : ScriptableCondition
    {
        [SerializeField] private ActionActorParams subjectActorParams;

        public override bool Verify(DealFSM smc)
        {
            var checkAvatar = smc.GetActorAvatar(subjectActorParams);
            DealLogger.Log(LogCategory.FSM, "===CheckDefeatedCondition===" + checkAvatar.SeatId);
            if (checkAvatar.IsEliminated)
            {
                return true;
            }
            return false;
        }
    }
}