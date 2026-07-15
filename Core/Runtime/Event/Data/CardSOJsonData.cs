using System;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Event
{
    [Serializable]
    public class CardSOJsonData
    {
        public int SourceUniqueId;
        public int CardSOUniqueId;
        public string Suit;
        public int Number;
        public bool IsSpecialCard;
        public CardData[] SpecialCardData;
        public string _json_SpecialCardData;
    }
}