using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Transfer Post", fileName = "TransferPostAction")]
    public class TransferPostAction : ScriptableAction
    {
        // Actor give out card to target
        [SerializeField] private ActionActor actor = ActionActor.CurrentPlayer;
        [SerializeField] private int[] actorParams;
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private ActionActor target = ActionActor.SystemDeck;
        [SerializeField] private int[] targetParams;
        [SerializeField] private ActionActorParams targetActorParams;

        public override void Execute(DealFSM smc)
        {
            var actorChipHolder = smc.GetActorChipHolder(subjectActorParams)[0];
            var targetChipHolder = smc.GetActorChipHolder(targetActorParams)[0];
            actorChipHolder.TransferChip(targetChipHolder);
        }
    }
}