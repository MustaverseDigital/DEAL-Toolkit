using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Check Game Over", fileName = "CheckGameOver_Condition")]
    public class CheckGameOverCondition : ScriptableCondition
    {
        [SerializeField] private int maxEliminatedPlayerCount = 1;

        public override bool Verify(DealFSM smc)
        {
            var checkAvatars = smc.GetActorAvatars(new ActionActorParams() { type = ActionActor.AllPlayer });
            var counter = 0;
            foreach (var avatar in checkAvatars)
            {
                if (avatar.IsEliminated)
                {
                    counter++;
                }
            }

            return counter >= maxEliminatedPlayerCount;
        }
    }
}