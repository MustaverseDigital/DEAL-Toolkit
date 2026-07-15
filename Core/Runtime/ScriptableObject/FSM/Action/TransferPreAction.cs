using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Transfer Pre", fileName = "TransferPreAction")]
    public class TransferPreAction : ScriptableAction
    {
        // Actor give out card to target
        [SerializeField] private ActionActor actor = ActionActor.CurrentPlayer;
        [SerializeField] private int[] actorParams;
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private int amount;

        public override void Execute(DealFSM smc)
        {
            var actorChipHolder = smc.GetActorChipHolder(subjectActorParams)[0];
            actorChipHolder.PickChipToBuffer(amount);
        }
    }
}