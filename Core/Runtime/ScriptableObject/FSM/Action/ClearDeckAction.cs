using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Clear Deck", fileName = "ClearDeckAction")]

    public class ClearDeckAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams actorParams;

        public override void Execute(DealFSM smc)
        {
            var cardHolders = smc.GetActorDeck(actorParams);
            foreach (var cardHolder in cardHolders)
            {
                if (cardHolder is BaseDeck deck)
                {
                    deck.ClearPool();
                }
                else
                {
                    DealLogger.LogError(LogCategory.Deck, $"ClearDeckAction: {cardHolder} is not a deck");
                }
            }
        }
    }
}