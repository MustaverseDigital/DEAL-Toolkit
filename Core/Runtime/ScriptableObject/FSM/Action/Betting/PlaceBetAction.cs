using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// A bet: chips leave the bettor and arrive in the pot. The amount is fixed, read from a stored
    /// value (a dialog answer), whatever it takes to match the highest bet at the table (a call), or
    /// everything (all in). Whatever is asked for, the bettor never pays more than they hold — a
    /// bet they cannot cover puts them all in.
    ///
    /// The existing value blocks can subtract here and add there, but as two separate steps with no
    /// "at most what is there", so a mistake makes or loses chips. This block moves them in one step.
    /// </summary>
    [CreateAssetMenu(fileName = "PlaceBetAction", menuName = "DEAL/FSM/Action/Betting/Place Bet")]
    [DealBlock(DealBlockIntent.Betting,
        "Moves chips from the bettor to the pot in one step, never more than the bettor holds: a typed amount, a stored amount, a call of the highest bet, or everything.",
        "一步把籌碼從下注者移到底池，付出的不會超過持有的：手填的數量、某個儲存的數量、跟到最高注額，或全下。",
        Notes = "The value blocks can subtract here and add there, but as two steps and with no limit. Chips, the pot and what each bettor has put in this round are whole-number values named in the fields. A raise is a call followed by a second bet. Set every bet back to 0 when a new round starts.",
        NotesZh = "數值積木也能這邊減、那邊加，但要分兩步，而且沒有上限。籌碼、底池和每個人這一輪已下的注都是整數數值，由欄位指定名稱。加注就是先跟注、再下一次注。新的一輪開始時，要把每個人已下的注設回 0。")]
    public class PlaceBetAction : ScriptableAction
    {
        public enum Amount
        {
            /// The number in Fixed Amount.
            Fixed = 0,
            /// A stored whole-number value, such as the answer to a dialog.
            StoredValue = 1,
            /// Whatever brings the bettor's bet up to the highest bet at the table (a call).
            MatchHighestBet = 2,
            /// Everything the bettor holds (all in).
            Everything = 3,
        }

        [Tooltip("Who pays. When this names several, each of them pays the amount (an ante).")]
        [SerializeField] private ActionActorParams bettor = new ActionActorParams { type = ActionActor.CurrentPlayer };

        [Tooltip("Name of the whole-number value that holds the bettor's chips.")]
        [SerializeField] private string chipsProperty = "Chips";

        [Tooltip("The pile that holds the pot.")]
        [SerializeField] private ActionActorParams pot = new ActionActorParams { type = ActionActor.SystemDeck, specificIndex = new[] { 0 } };

        [Tooltip("Name of the whole-number value on that pile that holds the pot.")]
        [SerializeField] private string potProperty = "Pot";

        [Tooltip("Name of the value on the bettor that adds up what they have put in this round. Leave empty to not keep count; Match Highest Bet and the round-over condition need it.")]
        [SerializeField] private string betProperty = "Bet";

        [Tooltip("How much is bet. Whatever the answer, it stops at what the bettor holds.")]
        [SerializeField] private Amount amount = Amount.Fixed;

        [Tooltip("Fixed: the number of chips.")]
        [SerializeField] private int fixedAmount = 10;

        [Tooltip("Stored Value: whose value holds the amount.")]
        [SerializeField] private ActionActorParams amountFrom = new ActionActorParams { type = ActionActor.CurrentPlayer };

        [Tooltip("Stored Value: name of the value, e.g. the callback name of the dialog that asked for the bet.")]
        [SerializeField] private string amountProperty = "";

        [Tooltip("Match Highest Bet: whose bets are looked at to find the highest. Usually every player.")]
        [SerializeField] private ActionActorParams matchAgainst = new ActionActorParams { type = ActionActor.AllPlayer };

        public override void Execute(DealFSM smc)
        {
            var bettors = BettingRules.Holders(smc, bettor);
            var potPiles = BettingRules.Holders(smc, pot);
            if (bettors.Count == 0 || potPiles.Count == 0)
            {
                DealLogger.LogWarning(LogCategory.FSM,
                    $"PlaceBetAction '{name}': {(bettors.Count == 0 ? "the bettor" : "the pot")} resolved to no pile; nothing was bet.");
                return;
            }
            var potPile = potPiles[0];

            // Found once, before anyone pays: several bettors calling at once call the same bet.
            var highest = 0;
            if (amount == Amount.MatchHighestBet)
            {
                var table = BettingRules.Holders(smc, matchAgainst);
                foreach (var pile in bettors) if (!table.Contains(pile)) table.Add(pile);
                highest = BettingRules.HighestBet(table, betProperty);
            }

            foreach (var pile in bettors)
            {
                var asked = AskedOf(smc, pile, highest);
                var moved = BettingRules.Move(pile, chipsProperty, potPile, potProperty, asked);
                if (moved > 0 && !string.IsNullOrEmpty(betProperty))
                    BettingRules.Write(pile, betProperty, BettingRules.Read(pile, betProperty) + moved);
                DealLogger.Log(LogCategory.GameLogic,
                    $"PlaceBetAction '{name}': {pile.name} asked {asked}, bet {moved}, holds {BettingRules.Read(pile, chipsProperty)}; " +
                    $"pot {BettingRules.Read(potPile, potProperty)}");
            }
        }

        private int AskedOf(DealFSM smc, CardHolder pile, int highest)
        {
            switch (amount)
            {
                case Amount.StoredValue:
                    var from = BettingRules.Holders(smc, amountFrom);
                    if (from.Count == 0 || string.IsNullOrEmpty(amountProperty)) return 0;
                    return BettingRules.Read(from[0], amountProperty);
                case Amount.MatchHighestBet:
                    return highest - BettingRules.Read(pile, betProperty);
                case Amount.Everything:
                    return BettingRules.Read(pile, chipsProperty);
                default:
                    return fixedAmount;
            }
        }

        public override string Describe()
        {
            string who = DealText.Actor(bettor);
            string where = DealText.Actor(pot);
            switch (amount)
            {
                case Amount.StoredValue:
                    return DealText.Pick(
                        $"{who} bets the amount stored as {amountProperty} on {DealText.Actor(amountFrom)} into the pot on {where}",
                        $"{who}把{DealText.Actor(amountFrom)}身上 {amountProperty} 的數量下注到{where}的底池");
                case Amount.MatchHighestBet:
                    return DealText.Pick(
                        $"{who} calls: bets up to the highest bet among {DealText.Actor(matchAgainst)}, into the pot on {where}",
                        $"{who}跟注：補到{DealText.Actor(matchAgainst)}之中的最高注額，下注到{where}的底池");
                case Amount.Everything:
                    return DealText.Pick(
                        $"{who} goes all in: bets everything into the pot on {where}",
                        $"{who}全下：把所有籌碼下注到{where}的底池");
                default:
                    return DealText.Pick(
                        $"{who} bets {fixedAmount} into the pot on {where}",
                        $"{who}下注 {fixedAmount} 到{where}的底池");
            }
        }
    }
}
