using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mustaverse.DEAL
{
    public class CountingDeck : BaseDeck
    {
        [SerializeField]
        private Text countText;

        [SerializeField]
        private int count_number = 0;

        public override void InitDeck(DeckSO data)
        {
            base.InitDeck(data);
            count_number = 0;
        }

        public override void OnCardClaimed(BaseCard c)
        {
            base.OnCardClaimed(c);
            var score = 0;
            foreach (var card in cardPool)
            {
                card.AddToScore(ref score);
                if (score < 0) score = 0; //For 99 to avoid deducting lower than 0
            }
            count_number = score;
            countText.text = count_number.ToString();
        }
    }
}