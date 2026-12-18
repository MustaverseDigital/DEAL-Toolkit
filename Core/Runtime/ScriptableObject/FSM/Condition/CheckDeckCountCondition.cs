using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Check Deck Count", fileName = "CheckDeckCount_Condition")]
    [DealBlock(DealBlockIntent.Evaluate,
        "True when every chosen pile holds exactly the chosen number of cards.",
        "所有指定牌堆的張數都剛好等於設定值時成立。")]
    public class CheckDeckCountCondition : ScriptableCondition
    {
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private int count;
        public override bool Verify(DealFSM smc)
        {
            var checkDecks = smc.GetActorDeck(subjectActorParams);
            foreach (var deck in checkDecks)
            {
                if (deck.GetSize() != count)
                {
                    return false;
                }
            }
            return true;
        }
    }
}