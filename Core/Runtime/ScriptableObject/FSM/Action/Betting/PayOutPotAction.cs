using System.Collections.Generic;
using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// Empties the pot into the winners' chips. One winner takes it all; several share it equally,
    /// and chips that do not divide go one each to the first winners, so the pot always ends at zero
    /// and no chip is made or lost.
    ///
    /// The winners are everyone listed (the flow has already decided who won), or — for a showdown
    /// between several players — whoever among them has the best stored value, ties included.
    /// </summary>
    [CreateAssetMenu(fileName = "PayOutPotAction", menuName = "DEAL/FSM/Action/Betting/Pay Out Pot")]
    [DealBlock(DealBlockIntent.Betting,
        "Empties the pot into the winners' chips: everyone listed, or only those among them with the best stored value; several winners share it equally.",
        "把底池清空付給贏家：列出的每一位，或只付給其中某個數值最好的那幾位；贏家不只一位時平分。",
        Notes = "Chips that cannot be shared equally go one each to the first winners. Players who folded or were eliminated never win. One pot only: side pots for players who are all in are not covered.",
        NotesZh = "分不盡的籌碼依序各給排在前面的贏家一個。已棄牌或已淘汰的玩家不會分到。只處理一個底池，不含全下時的邊池。")]
    public class PayOutPotAction : ScriptableAction
    {
        public enum Winners
        {
            /// Everyone listed wins; the flow has already decided.
            EveryoneListed = 0,
            /// Of those listed, whoever has the highest value wins; equal values share.
            HighestValue = 1,
            /// Of those listed, whoever has the lowest value wins; equal values share.
            LowestValue = 2,
        }

        [Tooltip("The pile that holds the pot.")]
        [SerializeField] private ActionActorParams pot = new ActionActorParams { type = ActionActor.SystemDeck, specificIndex = new[] { 0 } };

        [Tooltip("Name of the whole-number value on that pile that holds the pot.")]
        [SerializeField] private string potProperty = "Pot";

        [Tooltip("Who can be paid. One row may name several, e.g. every player; list two rows to share a pot between a player and the house.")]
        [SerializeField] private ActionActorParams[] candidates = { new ActionActorParams { type = ActionActor.CurrentPlayer } };

        [Tooltip("Name of the whole-number value that holds a winner's chips.")]
        [SerializeField] private string chipsProperty = "Chips";

        [Tooltip("Everyone Listed: all of them win. Highest / Lowest Value: only the best of them win.")]
        [SerializeField] private Winners winners = Winners.EveryoneListed;

        [Tooltip("Highest / Lowest Value: name of the value that is compared, e.g. a hand score stored earlier.")]
        [SerializeField] private string rankProperty = "";

        [Tooltip("Optional. Anyone whose value of this name is 1 or more has folded and is left out.")]
        [SerializeField] private string foldedProperty = "";

        public override void Execute(DealFSM smc)
        {
            var potPiles = BettingRules.Holders(smc, pot);
            if (potPiles.Count == 0)
            {
                DealLogger.LogWarning(LogCategory.FSM, $"PayOutPotAction '{name}': the pot resolved to no pile; nothing was paid.");
                return;
            }
            var potPile = potPiles[0];

            var paid = WinnersAmong(BettingRules.Holders(smc, candidates));
            if (paid.Count == 0)
            {
                DealLogger.LogWarning(LogCategory.FSM, $"PayOutPotAction '{name}': nobody is left to win; the pot stays where it is.");
                return;
            }

            var shares = BettingRules.Split(BettingRules.Read(potPile, potProperty), paid.Count);
            for (var i = 0; i < paid.Count; i++)
            {
                var moved = BettingRules.Move(potPile, potProperty, paid[i], chipsProperty, shares[i]);
                DealLogger.Log(LogCategory.GameLogic,
                    $"PayOutPotAction '{name}': {paid[i].name} is paid {moved}, holds {BettingRules.Read(paid[i], chipsProperty)}");
            }
        }

        private List<CardHolder> WinnersAmong(List<CardHolder> listed)
        {
            var stillIn = new List<CardHolder>();
            foreach (var pile in listed)
                if (!BettingRules.IsOut(pile, foldedProperty)) stillIn.Add(pile);
            if (winners == Winners.EveryoneListed || string.IsNullOrEmpty(rankProperty) || stillIn.Count == 0) return stillIn;

            var best = BettingRules.Read(stillIn[0], rankProperty);
            foreach (var pile in stillIn)
            {
                var value = BettingRules.Read(pile, rankProperty);
                if (winners == Winners.HighestValue ? value > best : value < best) best = value;
            }
            var result = new List<CardHolder>();
            foreach (var pile in stillIn)
                if (BettingRules.Read(pile, rankProperty) == best) result.Add(pile);
            return result;
        }

        public override string Describe()
        {
            var names = new List<string>();
            if (candidates != null)
                foreach (var candidate in candidates) names.Add(DealText.Actor(candidate));
            string who = names.Count == 0 ? DealText.Pick("nobody", "（未指定）") : DealText.JoinAnd(names);
            string where = DealText.Actor(pot);
            switch (winners)
            {
                case Winners.HighestValue:
                    return DealText.Pick(
                        $"the pot on {where} is paid to whoever of {who} has the highest {rankProperty}; equal values share it",
                        $"{where}的底池付給{who}之中 {rankProperty} 最高的；相同時平分");
                case Winners.LowestValue:
                    return DealText.Pick(
                        $"the pot on {where} is paid to whoever of {who} has the lowest {rankProperty}; equal values share it",
                        $"{where}的底池付給{who}之中 {rankProperty} 最低的；相同時平分");
                default:
                    return DealText.Pick(
                        $"the pot on {where} is paid to {who}, shared equally",
                        $"{where}的底池付給{who}，平分");
            }
        }
    }
}
