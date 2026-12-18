using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Eliminated Count", fileName = "EliminatedCount_Condition")]
    [DealBlock(DealBlockIntent.WinLose,
        "True when at least the chosen number of players have been knocked out, for example 1 to end the game at the first elimination.",
        "被淘汰的玩家數達到設定值時成立，例如填 1 表示一有人被淘汰就結束遊戲。")]
    public class EliminatedCountCondition : ScriptableCondition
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