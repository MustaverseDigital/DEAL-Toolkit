using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/UI/Share Property", fileName = "SharePropertyAction")]
    public class SharePropertyAction : ScriptableAction
    {
        [SerializeField] protected ActionActorParams sourceActorParams;
        [SerializeField] private string sourcePropertyName;
        
        [SerializeField] protected ActionActorParams targetActorParams;
        [SerializeField] private string targetPropertyName;

        public override void Execute(DealFSM smc)
        {
            var sourceDeck = smc.GetActorDeck(sourceActorParams)[0];
            var targetDeck = smc.GetActorDeck(targetActorParams)[0];
            
            var sourceProp = sourceDeck.GetCustomProperty(sourcePropertyName);
            if (sourceProp == null)
            {
                DealLogger.LogError(LogCategory.FSM, $"actorPropertyName {sourcePropertyName} not found on actor {sourceActorParams.type.ToString()}.");
                return;
            }
            targetDeck.SetCustomProperty(targetPropertyName, sourceProp);
        }
    }
}