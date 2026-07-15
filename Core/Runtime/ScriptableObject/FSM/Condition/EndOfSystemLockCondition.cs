using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/End Of System Lock", fileName = "EndOfSystemLock_Condition")]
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