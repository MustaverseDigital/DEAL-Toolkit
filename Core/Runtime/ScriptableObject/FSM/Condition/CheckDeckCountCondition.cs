using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Check Deck Count", fileName = "CheckDeckCount_Condition")]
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