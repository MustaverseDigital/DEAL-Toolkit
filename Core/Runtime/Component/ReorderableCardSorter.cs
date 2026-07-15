using UnityEngine;

namespace Mustaverse.DEAL
{
    public class ReorderableCardSorter : CardSorter
    {
        private int draggingCardIndex = -1;
        private int predictedIndex = -1;
        
        private int latestDraggingCardIndex = -1;
        private int latestPredictedIndex = -1;
        
        protected override void UpdateLayout()
        {
            // Get all the cards in the parent object
            var cards = GetComponentsInChildren<BaseCard>();
            var cardCount = cards.Length;
            
            // Calculate the total width and height of the grid
            var totalWidth = cardWidth * cardCount;
            var totalDepth = cardDepth * cardCount;
            
            // Calculate the starting position of the first card
            var startX = -totalWidth / 2;
            var startY = 0f;
            var startZ = -totalDepth / 2;
            
            // Check if any card is being dragged
            latestPredictedIndex = predictedIndex;
            latestDraggingCardIndex = draggingCardIndex;
            draggingCardIndex = -1;
            predictedIndex = -1;
            for (var i = 0; i < cardCount; i++)
            {
                if (cards[i].IsDragging)
                {
                    draggingCardIndex = i;
                    // Calculate closest position of the card being dragged to predict which card to swap position
                    var x = startX + i * cardWidth;
                    var deltaX = cards[i].transform.localPosition.x - x;
                    var deltaIndex = Mathf.RoundToInt(deltaX / cardWidth);
                    predictedIndex = Mathf.Clamp(i + deltaIndex, 0, cardCount - 1);
                    break;
                }
            }
            
            // If card drag has stopped at this frame, insert the card at the predicted index
            if (latestDraggingCardIndex != draggingCardIndex && draggingCardIndex == -1)
            {
                if (latestPredictedIndex != latestDraggingCardIndex)
                {
                    // Swap the card to the predicted index
                    var card = cards[latestDraggingCardIndex];
                    card.transform.SetSiblingIndex(latestPredictedIndex);
                    // Also update the deck's card pool order
                    if (card.Owner is BaseDeck deck)
                    {
                        // Remove the card from the old index and insert it at the new index
                        deck.RearrangeCardOrder(card, latestPredictedIndex);
                    }
                }
            }
            
            // Loop through all the cards and set their position
            for (var i = 0; i < cardCount; i++)
            {
                if (i == draggingCardIndex)
                {
                    // Skip the card that is being dragged
                    continue;
                }
                var card = cards[i];

                var displayIndex = i;
                if (i <= predictedIndex && i > draggingCardIndex)
                {
                    displayIndex--;
                }
                else if (i >= predictedIndex && i < draggingCardIndex)
                {
                    displayIndex++;
                }
                
                // Calculate the position of the card
                var x = startX + displayIndex * cardWidth;
                var y = startY;
                var z = startZ + displayIndex * cardDepth;
                
                if (card.IsPicked)
                {
                    y += pickedCardYOffset;
                }
                
                // Set the position of the card
                card.transform.localPosition = new Vector3(x, y, z);
                card.transform.localRotation = Quaternion.identity * Quaternion.Euler(0, 0, cardCount / 2 - i);

            }
        }
    }
}