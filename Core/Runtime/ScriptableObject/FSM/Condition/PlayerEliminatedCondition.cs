using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Player Eliminated", fileName = "PlayerEliminated_Condition")]
    [DealBlock(DealBlockIntent.WinLose,
        "True when the chosen player has been knocked out by EliminatePlayerAction; it does not look at health or at enemies.",
        "指定玩家已被 EliminatePlayerAction 淘汰時成立；不看血量，也不看敵人。")]
    public class PlayerEliminatedCondition : ScriptableCondition
    {
        [SerializeField] private ActionActorParams subjectActorParams;

        public override bool Verify(DealFSM smc)
        {
            var checkAvatar = smc.GetActorAvatar(subjectActorParams);
            DealLogger.Log(LogCategory.FSM, "===PlayerEliminatedCondition===" + checkAvatar.SeatId);
            if (checkAvatar.IsEliminated)
            {
                return true;
            }
            return false;
        }
    }
}