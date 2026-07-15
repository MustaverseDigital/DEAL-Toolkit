using System.Linq;
using UnityEngine;

namespace Mustaverse.DEAL
{
    public class CardDropZone : MonoBehaviour
    {
        protected BaseDeck BindDeck;
        
        public void BindToDeck(BaseDeck deck)
        {
            BindDeck = deck;
        }

        protected void DropInZone(BaseCard card)
        {
            if (card != null && card.Owner != BindDeck)
            {
                if (card.IsDragHead)
                {
                    var cards = card.Owner.CardPickBuffer.Where(c => c.IsPicked).ToList();
                    foreach (var c in cards)
                    {
                        c.SetDestination(BindDeck);
                    }
                }
                card.SetDestination(BindDeck);
            }
        }
        
        protected void DragExitZone(BaseCard draggedCard)
        {
            if (draggedCard != null)
            {
                BindDeck.SnapBufferToCard(draggedCard);
            }
        }
    }
}