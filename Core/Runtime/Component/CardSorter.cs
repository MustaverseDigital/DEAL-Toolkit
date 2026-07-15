using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Mustaverse.DEAL
{
    public class CardSorter : MonoBehaviour
    {
        // Recreating UGUI's LayoutGroup in 3D space
        // This script will be attached to the parent object of the cards
        // It will sort the cards in a grid layout
        // The cards will be sorted in the order they are in the hierarchy
        
        public float cardWidth = 1.0f;
        public float cardDepth = 0.001f;
        public float pickedCardYOffset = 0.1f;
        
        private void OnValidate()
        {
            // Update the layout when the values are changed in the inspector
            UpdateLayout();
        }
        
        protected virtual void UpdateLayout()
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
            
            // Loop through all the cards and set their position
            for (var i = 0; i < cardCount; i++)
            {
                var card = cards[i];
                if (card.IsDragging)
                {
                    continue;
                }
                
                // Calculate the position of the card
                var x = startX + i * cardWidth;
                var y = startY;
                var z = startZ + i * cardDepth;
                
                if (card.IsPicked)
                {
                    y += pickedCardYOffset;
                }
                
                // Set the position of the card
                card.transform.localPosition = new Vector3(x, y, z);
                card.transform.localRotation = Quaternion.identity * Quaternion.Euler(0, 0, cardCount / 2 - i);

            }
        }
        
        private void Start()
        {
            // Update the layout when the game starts
            UpdateLayout();
        }
        
        private void Update()
        {
            // Update the layout every frame
            UpdateLayout();
        }
    }
}
