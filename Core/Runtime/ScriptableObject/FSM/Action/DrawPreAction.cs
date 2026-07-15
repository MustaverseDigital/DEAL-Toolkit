using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Draw Pre", fileName = "DrawPreAction")]
    public class DrawPreAction : ScriptableAction
    {
        // Actor pick card from target
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private ActionActorParams targetActorParams;
        [SerializeField] private CardChoice cardChoice;

        public override void Execute(DealFSM smc)
        {
            var actorAvatar = smc.GetActorAvatar(subjectActorParams);
            var targetDeck = smc.GetActorDeck(targetActorParams)[0];
            smc.RequestCardPick(actorAvatar, targetDeck, cardChoice);
        }
    }
}