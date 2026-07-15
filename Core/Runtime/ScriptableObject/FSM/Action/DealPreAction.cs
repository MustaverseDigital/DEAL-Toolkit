using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Deal Pre", fileName = "DealPreAction")]
    public class DealPreAction : ScriptableAction
    {
        // Subject give out card to target
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private CardChoice cardChoice;

        public override void Execute(DealFSM smc)
        {
            var actorAvatar = smc.GetActorAvatar(subjectActorParams);
            var actorDeck = smc.GetActorDeck(subjectActorParams)[0];
            smc.RequestCardPick(actorAvatar, actorDeck, cardChoice);
        }
    }
}