using System;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Poker;
using Mustaverse.DEAL.Scoring;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    /// <summary>Ways a card can match the card it is played onto. Tick several: any one of them is enough.</summary>
    [Flags]
    public enum CardMatchRule
    {
        None = 0,
        SameSuit = 1,
        SameNumber = 2,
        HigherNumber = 4,
        LowerNumber = 8,
    }

    /// <summary>Which end of a pile counts as its top card.</summary>
    public enum PileEnd
    {
        /// The card that was put on the pile most recently (a discard pile).
        LastPlaced,
        /// The card a draw from the top would take (a draw pile).
        DrawSide,
    }

    /// <summary>How many of the checked cards have to match.</summary>
    public enum CardMatchScope
    {
        EveryCard,
        AnyCard,
    }

    /// <summary>
    /// "Can this card go on that pile?" — the play rule of shedding games (crazy eights and its family,
    /// climbing games, patience): the player's cards are compared with the top card of a pile.
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Compare Card With Pile Top", fileName = "CompareCardWithPileTop_Condition")]
    [DealBlock(DealBlockIntent.Evaluate,
        "True when the chosen player's picked cards, or any card in their pile, can go on a pile's top card: same suit, same number, higher or lower, as ticked.",
        "指定玩家挑的牌（或他牌堆裡任一張）能接在某個牌堆最上面那張牌上時成立：同花色、同點數、較大或較小，依勾選而定。",
        Notes = "Check the whole pile with Any Card to ask whether the player has a playable card at all. Always-playable numbers are wild cards. A suit a player named can replace the top card's suit.",
        NotesZh = "把範圍設成整個牌堆、搭配「任一張」，就是在問「這位玩家有沒有牌可出」。「永遠可出的點數」就是萬用牌。玩家指定的花色可以取代最上面那張牌的花色。")]
    public class CompareCardWithPileTopCondition : ScriptableCondition
    {
        [Tooltip("Whose cards are checked.")]
        [SerializeField] private ActionActorParams subjectActorParams;
        [Tooltip("Current Buffer: the cards the player has picked. Whole Deck: every card in the pile.")]
        [SerializeField] private CheckScale subjectCheckScale = CheckScale.CurrentBuffer;
        [Tooltip("Every Card: all checked cards must match. Any Card: one match is enough.")]
        [SerializeField] private CardMatchScope subjectScope = CardMatchScope.EveryCard;

        [Tooltip("The pile the cards would be played onto.")]
        [SerializeField] private ActionActorParams pileActorParams;
        [Tooltip("Last Placed: the most recently added card (discard pile). Draw Side: the card a draw from the top would take.")]
        [SerializeField] private PileEnd pileEnd = PileEnd.LastPlaced;

        [Tooltip("Tick every way a card may match. One of them is enough.")]
        [SerializeField] private CardMatchRule matchRules = CardMatchRule.SameSuit | CardMatchRule.SameNumber;
        [Tooltip("Optional. Higher / lower compare with this counter's value of each card instead of the printed number, e.g. a number table that puts the ace on top.")]
        [SerializeField] private ScoreCounterSO rankCounter;
        [Tooltip("Card numbers that may always be played, whatever is on the pile (the 8 in crazy eights).")]
        [SerializeField] private int[] alwaysPlayableNumbers = Array.Empty<int>();
        [Tooltip("What an empty pile answers: true lets any card start the pile.")]
        [SerializeField] private bool passWhenPileEmpty = true;

        [Tooltip("Optional. The player or pile that carries a named suit. Leave the key empty to always follow the top card.")]
        [SerializeField] private ActionActorParams suitOverrideActorParams;
        [Tooltip("Name of a whole-number value holding the suit to follow (0 spade, 1 heart, 2 diamond, 3 club). A negative or missing value means: follow the top card.")]
        [SerializeField] private string suitOverrideKey = "";

        private static readonly CardChoice AllCards = new CardChoice
        {
            count = 0,
            isRevealedToPicker = false,
            rule = CardChoiceRule.All
        };

        public override bool Verify(DealFSM smc)
        {
            var subject = FirstHolder(smc, subjectActorParams);
            var pile = FirstHolder(smc, pileActorParams);
            if (subject == null || pile == null)
            {
                DealLogger.LogError(LogCategory.FSM,
                    $"CompareCardWithPileTopCondition '{name}': the checked pile or the target pile resolved to nothing.");
                return false;
            }

            var cards = subjectCheckScale == CheckScale.CurrentBuffer
                ? subject.CardPickBuffer.ToArray()
                : subject.PickCards(AllCards);
            if (cards == null || cards.Length == 0) return false;

            var top = TopCardOf(pile);
            if (top == null) return passWhenPileEmpty;

            var suitToFollow = SuitToFollow(smc, top);
            foreach (var card in cards)
            {
                var matches = card != null && Matches(card, top, suitToFollow);
                if (matches && subjectScope == CardMatchScope.AnyCard) return true;
                if (!matches && subjectScope == CardMatchScope.EveryCard) return false;
            }
            return subjectScope == CardMatchScope.EveryCard;
        }

        private bool Matches(BaseCard card, BaseCard top, GlobalEnum.PokerSuit suitToFollow)
        {
            var number = card.CardSO.Number();
            if (alwaysPlayableNumbers != null && Array.IndexOf(alwaysPlayableNumbers, number) >= 0) return true;

            if (matchRules.HasFlag(CardMatchRule.SameSuit))
            {
                var suit = card.CardSO.Suit();
                if (suit != GlobalEnum.PokerSuit.None && suit == suitToFollow) return true;
            }

            if (matchRules.HasFlag(CardMatchRule.SameNumber) && number == top.CardSO.Number()) return true;

            if (matchRules.HasFlag(CardMatchRule.HigherNumber) || matchRules.HasFlag(CardMatchRule.LowerNumber))
            {
                var rank = RankOf(card);
                var topRank = RankOf(top);
                if (matchRules.HasFlag(CardMatchRule.HigherNumber) && rank > topRank) return true;
                if (matchRules.HasFlag(CardMatchRule.LowerNumber) && rank < topRank) return true;
            }

            return false;
        }

        private int RankOf(BaseCard card) =>
            rankCounter != null ? rankCounter.Count(new[] { card }, null) : card.CardSO.Number();

        private BaseCard TopCardOf(CardHolder pile)
        {
            var cards = pile.PickCards(AllCards);
            if (cards == null || cards.Length == 0) return null;
            return pileEnd == PileEnd.LastPlaced ? cards[cards.Length - 1] : cards[0];
        }

        /// <summary>The named suit when one is set, otherwise the top card's own suit.</summary>
        private GlobalEnum.PokerSuit SuitToFollow(DealFSM smc, BaseCard top)
        {
            if (!string.IsNullOrEmpty(suitOverrideKey))
            {
                var carrier = FirstHolder(smc, suitOverrideActorParams);
                var named = carrier != null ? carrier.GetCustomProperty(suitOverrideKey) : null;
                if (named != null && named.type == GlobalEnum.PropertyType.Int)
                {
                    var value = (int)named.value;
                    if (value >= 0 && value < (int)GlobalEnum.PokerSuit.None) return (GlobalEnum.PokerSuit)value;
                }
            }
            return top.CardSO.Suit();
        }

        private static CardHolder FirstHolder(DealFSM smc, ActionActorParams actor)
        {
            if (actor == null) return null;
            var holders = smc.GetActorDeck(actor);
            return holders != null && holders.Length > 0 ? holders[0] : null;
        }
    }
}
