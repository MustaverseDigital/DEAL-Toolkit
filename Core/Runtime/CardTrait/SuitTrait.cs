using System;
using UnityEngine;

namespace Mustaverse.DEAL.CardTrait
{
    [Serializable]
    public class SuitTrait : Trait
    {
        [SerializeField]
        protected GlobalEnum.PokerSuit suit;
        public GlobalEnum.PokerSuit Suit => suit;
        
        public SuitTrait(GlobalEnum.PokerSuit suit)
        {
            this.suit = suit;
        }
    }
}