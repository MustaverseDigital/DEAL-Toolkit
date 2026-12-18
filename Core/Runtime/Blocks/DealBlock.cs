using System;

namespace Mustaverse.DEAL.Blocks
{
    /// <summary>
    /// What a designer is trying to get done when they reach for a block. The catalogue and the guides
    /// are organised by this, not by class name: a designer looks for "how do I deal cards", not for
    /// <c>DealPreAction</c>.
    /// </summary>
    public enum DealBlockIntent
    {
        /// Prepare or reset the table before play.
        Setup = 0,
        /// Hand cards out, or let a player take cards.
        DealAndDraw = 1,
        /// Move cards between piles, discard, recycle.
        MoveAndDiscard = 2,
        /// Whose turn it is, when a step ends, timers, waiting.
        TurnAndFlow = 3,
        /// Ask a player to decide something.
        PlayerChoice = 4,
        /// Judge the cards: patterns, comparisons, "when does this trigger".
        Evaluate = 5,
        /// Change a score.
        Score = 6,
        /// Change the cards themselves (suit, number).
        CardChange = 7,
        /// Lasting effects: apply, trigger, tick, count.
        Status = 8,
        /// Decide who is out and when the game ends.
        WinLose = 9,
        /// Tell the screen something, without changing the rules.
        Presentation = 10,
        /// Read, copy or change a stored value.
        Data = 11,
        /// Units with health: enemies and their moves, damage, shields.
        Combat = 12,
        /// Chips: bet into a pot, pay it out, tell when a betting round is settled.
        Betting = 13,
    }

    /// <summary>Which socket a block plugs into.</summary>
    public enum DealBlockKind
    {
        /// A condition on a card's trait: "when does this card's effect happen".
        CardCondition = 0,
        /// An effect on a card's trait: "what happens".
        CardEffect = 1,
        /// A lasting effect on a player or an enemy.
        Status = 2,
        /// A condition that gates when a status triggers.
        StatusCondition = 3,
        /// A step in the game flow (runs when a state is entered, left or updated).
        FlowAction = 4,
        /// A condition on a transition between states of the game flow.
        FlowCondition = 5,
        /// A rule that reduces a set of cards to one number.
        ScoreCounter = 6,
        /// A value the game flow can read from the running game.
        PropertyProvider = 7,
        /// Not a step of its own: data a block reads, such as an enemy and its moves. Any
        /// ScriptableObject that carries a <see cref="DealBlockAttribute"/> and plugs into no socket.
        DataAsset = 8,
    }

    /// <summary>Language of the generated descriptions.</summary>
    public enum DealLanguage
    {
        English = 0,
        TraditionalChinese = 1,
    }

    /// <summary>
    /// Says, in one plain sentence each, what a building block does — in English and in Traditional
    /// Chinese — and which designer intent it serves. Every creatable block carries one; a test fails
    /// when a new block is added without it, so the catalogue cannot fall behind the code.
    ///
    /// Write the sentence for someone who designs games and does not read code: what happens on the
    /// table, and what the main fields let them choose.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class DealBlockAttribute : Attribute
    {
        public DealBlockIntent Intent { get; }
        public string Summary { get; }
        public string SummaryZh { get; }

        /// <summary>Things worth knowing that do not fit the sentence (pairs with another block, limits).</summary>
        public string Notes { get; set; } = "";

        /// <summary><see cref="Notes"/> in Traditional Chinese.</summary>
        public string NotesZh { get; set; } = "";

        public DealBlockAttribute(DealBlockIntent intent, string summary, string summaryZh)
        {
            Intent = intent;
            Summary = summary ?? "";
            SummaryZh = summaryZh ?? "";
        }

        public string SummaryIn(DealLanguage language) =>
            language == DealLanguage.TraditionalChinese && !string.IsNullOrEmpty(SummaryZh) ? SummaryZh : Summary;

        public string NotesIn(DealLanguage language) =>
            language == DealLanguage.TraditionalChinese && !string.IsNullOrEmpty(NotesZh) ? NotesZh : Notes;
    }

    /// <summary>
    /// A building block that can say what it does as configured: not "adds to a score" (that is the
    /// type's <see cref="DealBlockAttribute"/>) but "ATK +40" for this asset with these field values.
    /// The block base classes implement it with a generic sentence built from the fields
    /// (<see cref="DealBlockDescriber.Generic"/>); a block overrides <c>Describe</c> to read better.
    /// </summary>
    public interface IDealBlock
    {
        /// <summary>One sentence or phrase for this asset, in <see cref="DealText.Language"/>.</summary>
        string Describe();
    }
}
