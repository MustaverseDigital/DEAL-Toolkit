using System;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Samples.TexasHoldem
{
    /// <summary>
    /// The one rule this sample adds to the framework's betting blocks: every hand is played for the
    /// shortest stack at the table. Before the cards are dealt each player sets aside whatever they
    /// hold above that amount, so everyone brings the same number of chips to the hand; when the hand
    /// is over everyone takes their set-aside chips back.
    ///
    /// Why: the framework pays out one pot. When stacks differ, a player who is all in for less than
    /// the others have bet would need a side pot to be treated fairly. With equal stacks in play
    /// nobody can ever be asked for more than they hold, so one pot is always enough.
    ///
    /// Chips are only moved between two values of the same player, never made or lost.
    /// </summary>
    [CreateAssetMenu(fileName = "TableStakesAction", menuName = "DEAL/Samples/Texas Hold'em/Table Stakes")]
    [DealBlock(DealBlockIntent.Betting,
        "Before a hand: every player sets aside the chips they hold above the shortest stack, so all bring the same amount. After a hand: everyone takes them back.",
        "一手牌開始前：每位玩家把超過最短籌碼的部分放到一旁，大家帶進這一手的籌碼一樣多；結束後各自拿回來。",
        Notes = "Sample-only block. It is how this sample avoids side pots: with equal stacks in play nobody can be all in for less than the others have bet.",
        NotesZh = "範例專用的積木。這個範例靠它避開邊池：帶進這一手的籌碼一樣多，就不會有人全下的金額比別人已下的少。")]
    public class TableStakesAction : ScriptableAction
    {
        public enum Step
        {
            /// Before the hand: chips above the shortest stack go aside.
            SetAside = 0,
            /// After the hand: the chips set aside come back.
            TakeBack = 1,
        }

        [Tooltip("Set Aside before the cards are dealt, Take Back when the hand is over.")]
        [SerializeField] private Step step = Step.SetAside;

        [Tooltip("Who plays. Players who were knocked out of the game are left alone.")]
        [SerializeField] private ActionActorParams players = new ActionActorParams { type = ActionActor.AllPlayer };

        [Tooltip("Name of the whole-number value that holds a player's chips.")]
        [SerializeField] private string chipsProperty = "Chips";

        [Tooltip("Name of the whole-number value that holds the chips a player has set aside.")]
        [SerializeField] private string asideProperty = "Aside";

        public override void Execute(DealFSM smc)
        {
            var piles = BettingRules.Holders(smc, players);

            if (step == Step.TakeBack)
            {
                foreach (var pile in piles)
                    BettingRules.Move(pile, asideProperty, pile, chipsProperty, BettingRules.Read(pile, asideProperty));
                return;
            }

            var shortest = int.MaxValue;
            foreach (var pile in piles)
                if (!BettingRules.IsOut(pile, "")) shortest = Math.Min(shortest, BettingRules.Read(pile, chipsProperty));
            if (shortest == int.MaxValue) return;

            foreach (var pile in piles)
            {
                if (BettingRules.IsOut(pile, "")) continue;
                var above = BettingRules.Read(pile, chipsProperty) - shortest;
                var moved = BettingRules.Move(pile, chipsProperty, pile, asideProperty, above);
                if (moved > 0)
                    DealLogger.Log(LogCategory.GameLogic,
                        $"TableStakesAction '{name}': {pile.name} sets {moved} aside and plays this hand with {shortest}");
            }
        }

        public override string Describe() => step == Step.TakeBack
            ? DealText.Pick(
                $"everyone takes the chips they set aside ({asideProperty}) back into {chipsProperty}",
                $"每個人把放在一旁的籌碼（{asideProperty}）拿回 {chipsProperty}")
            : DealText.Pick(
                $"everyone sets aside ({asideProperty}) the chips they hold above the shortest stack, so all play this hand with the same {chipsProperty}",
                $"每個人把超過最短籌碼的部分放到一旁（{asideProperty}），大家用一樣多的 {chipsProperty} 打這一手");
    }
}
