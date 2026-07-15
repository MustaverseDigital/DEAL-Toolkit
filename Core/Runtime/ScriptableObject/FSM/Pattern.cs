namespace Mustaverse.DEAL.FSM
{
    [System.Serializable]
    public struct CardData
    {
        public string name;
        public int id;
        public string enumValue;
    }

    [System.Serializable]
    public struct PatternCard
    {
        public GlobalEnum.PokerSuit Suit;
        public int Number;

        public PatternCard(GlobalEnum.PokerSuit suit, int number)
        {
            Suit = suit;
            Number = number;
        }
    }
}