using System.Collections.Generic;
using System.Linq;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.CardTrait;
using UnityEngine;

namespace Mustaverse.DEAL
{
    [CreateAssetMenu(fileName = "NewCard", menuName = "DEAL/Data/Card")]
    public class CardSO : ScriptableObject
    {
        public string ABkey
        {
            get
            {
                return name;
            }
        }
        public int index;

        [Header("Card traits")]
        public TraitInfoArray Traits;

        [Header("Card graphics")]
        public Texture PortraitF;
        public Texture PortraitB;

        // Poker suit/number accessors moved to Mustaverse.DEAL.Poker.CardSOPokerExtensions (so.Suit()/so.Number())
        // to keep the base card model trait-only and free of poker vocabulary.

        [Header("Special card data")]
        public bool IsSpecialCard = false;
        public CardData[] SpecialCardData;

        public bool HasSpecial(string dataKey)
        {
            return IsSpecialCard && SpecialCardDict.ContainsKey(dataKey);
        }

        private Dictionary<string, string> specialCardDict;
        public Dictionary<string, string> SpecialCardDict
        {
            get
            {
                if (specialCardDict != null) return specialCardDict;
                specialCardDict = new Dictionary<string, string>();
                foreach (var specialCardData in SpecialCardData)
                {
                    specialCardDict[specialCardData.name] = specialCardData.enumValue;
                }
                return specialCardDict;
            }
        }

        public delegate void CardEvent();
        public CardEvent OnCardEvent;
    }
}
