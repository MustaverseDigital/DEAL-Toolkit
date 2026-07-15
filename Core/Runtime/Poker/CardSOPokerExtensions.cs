using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Poker
{
    /// <summary>
    /// Poker-specific convenience accessors over a <see cref="CardSO"/>'s open trait bag.
    ///
    /// These used to live as <c>Suit</c>/<c>Number</c> properties on the base <see cref="CardSO"/>,
    /// which leaked the poker vocabulary (<see cref="GlobalEnum.PokerSuit"/>) into the engine's card
    /// model. They now live here as a separate poker module: a non-poker game uses <c>CardSO</c>
    /// (trait-only) without ever seeing poker types, while poker games add
    /// <c>using Mustaverse.DEAL.Poker;</c> to read suit/number off the standard "PokerSuit" / "PokerNumber"
    /// traits. The data itself is still just traits — these are pure readers.
    /// </summary>
    public static class CardSOPokerExtensions
    {
        public const string PokerSuitTraitName = "PokerSuit";
        public const string PokerNumberTraitName = "PokerNumber";

        /// <summary>The card's poker suit, read from its "PokerSuit" trait (None if absent).</summary>
        public static GlobalEnum.PokerSuit Suit(this CardSO so)
        {
            var suitTrait = so == null ? null : so.Traits?.GetByName(PokerSuitTraitName) as TraitInfo<SuitTrait>;
            return suitTrait ? suitTrait.Trait.Suit : GlobalEnum.PokerSuit.None;
        }

        /// <summary>The card's poker number, read from its "PokerNumber" trait (0 if absent).</summary>
        public static int Number(this CardSO so)
        {
            var numberTrait = so == null ? null : so.Traits?.GetByName(PokerNumberTraitName) as TraitInfo<NumberTrait>;
            return numberTrait ? numberTrait.Trait.Number : 0;
        }
    }
}
