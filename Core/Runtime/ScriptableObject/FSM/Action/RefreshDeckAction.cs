using UnityEngine;
using Mustaverse.DEAL.FSM; // added for ScriptableAction & ActionActorParams

namespace Mustaverse.DEAL.Core.Runtime.ScriptableObject.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Refresh Deck", fileName = "RefreshDeckAction")]
    public class RefreshDeckAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams actorParams;

        public override void Execute(DealFSM smc)
        {
            var cardHolders = smc.GetActorDeck(actorParams);
            if (cardHolders == null)
            {
                DealLogger.LogError(LogCategory.FSM, "RefreshDeckAction: No card holders resolved from actor params");
                return;
            }
            foreach (var cardHolder in cardHolders)
            {
                if (cardHolder is BaseDeck deck)
                {
                    deck.OnRefreshData(force: true);
                }
                else
                {
                    DealLogger.LogWarning(LogCategory.FSM, $"RefreshDeckAction: {cardHolder} is not a BaseDeck");
                }
            }
        }
    }
}
