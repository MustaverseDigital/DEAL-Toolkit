using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Draw Post", fileName = "DrawPostAction")]
    public class DrawPostAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams subjectActorParams;

        public override void Execute(DealFSM smc)
        {
            var actorAvatar = smc.GetActorAvatar(subjectActorParams);
            var targetDeck = smc.GetActorDeck(subjectActorParams)[0];
            var actorDeck = smc.GetActorDeck(subjectActorParams)[0];
            smc.ExecuteCardTransfer(actorAvatar, targetDeck, actorDeck);
        }
    }
}