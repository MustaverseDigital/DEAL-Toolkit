using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Player Input Done", fileName = "PlayerInputDone_Condition")]
    [DealBlock(DealBlockIntent.TurnAndFlow,
        "True when nobody is still picking cards and no dialog is waiting for an answer; it does not mean the turn has passed to the next player.",
        "沒有人還在選牌、也沒有對話框在等回答時成立；不代表回合已經換到下一位玩家。")]
    public class PlayerInputDoneCondition : ScriptableCondition
    {
        // Turn: End of "wait for player/system performing some sort of action"

        public override bool Verify(DealFSM smc)
        {
            // TODO: separate player and system
            return !smc.WaitTurnLock && !smc.WaitDialogLock;
        }
    }
}