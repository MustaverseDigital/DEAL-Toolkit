using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/End Of System Lock", fileName = "EndOfSystemLock_Condition")]
    [DealBlock(DealBlockIntent.TurnAndFlow,
        "True when the system lock, which starts on, is off: a timed pause ran out, moved cards finished laying out, or an action or signal unlocked it.",
        "系統等待鎖（一開始是鎖上的）已解除時成立：計時結束、移動的牌排好了，或有動作、訊號把它解開。")]
    public class EndOfSystemLockCondition : ScriptableCondition
    {
        // Turn: End of "wait for player/system performing some sort of action"

        public override bool Verify(DealFSM smc)
        {
            // TODO: separate player and system
            return !smc.WaitSystemLock;
        }
    }
}