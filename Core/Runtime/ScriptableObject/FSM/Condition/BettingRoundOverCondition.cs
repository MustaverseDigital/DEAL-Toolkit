using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    /// <summary>
    /// "Is this round of betting over?" — the question a flow asks after each player has acted.
    /// It is over when nobody still owes chips: every player still in the hand has matched the
    /// highest bet, has nothing left (all in), or has folded.
    ///
    /// No existing condition can say this: it looks across all players at once, and a transition
    /// cannot combine "matched, or all in, or folded" out of separate conditions.
    /// </summary>
    [CreateAssetMenu(fileName = "BettingRoundOver_Condition", menuName = "DEAL/FSM/Condition/Betting Round Over")]
    [DealBlock(DealBlockIntent.Betting,
        "True when nobody still owes chips this betting round, looking at all players at once: each one still in has matched the highest bet, is all in, or has folded.",
        "這一輪下注沒有人還欠注時成立：一次看所有玩家，還在局內的每一位都已跟到最高注額、已全下，或已棄牌。",
        Notes = "Put it on the transition after a player's action: the true side moves on, the false side passes the turn. Name an 'acted' value so a round where nobody has bet yet is not over before everyone has had a turn.",
        NotesZh = "放在玩家行動之後的轉換上：成立的那一邊進下一步，不成立的那一邊把回合交給下一位。填上「已行動」的數值名稱，還沒有人下注的那一輪才不會在每個人都輪到之前就結束。")]
    public class BettingRoundOverCondition : ScriptableCondition
    {
        [Tooltip("Whose bets are looked at. Usually every player.")]
        [SerializeField] private ActionActorParams players = new ActionActorParams { type = ActionActor.AllPlayer };

        [Tooltip("Name of the value that adds up what a player has put in this round (the one PlaceBetAction keeps).")]
        [SerializeField] private string betProperty = "Bet";

        [Tooltip("Name of the value that holds a player's chips. A player with none left is all in.")]
        [SerializeField] private string chipsProperty = "Chips";

        [Tooltip("Optional. A player whose value of this name is 1 or more has folded.")]
        [SerializeField] private string foldedProperty = "Folded";

        [Tooltip("Optional. A player whose value of this name is 1 or more has had a turn this round. Leave empty to not require it.")]
        [SerializeField] private string actedProperty = "";

        public override bool Verify(DealFSM smc) =>
            BettingRules.RoundIsSettled(BettingRules.Holders(smc, players), betProperty, chipsProperty, foldedProperty, actedProperty);

        public override string Describe() => DealText.Pick(
            $"the betting round is over: {DealText.Actor(players)} still in has matched the highest {betProperty}, is all in, or has folded",
            $"下注輪結束：{DealText.Actor(players)}中還在局內的都已跟到最高的 {betProperty}、已全下，或已棄牌");
    }
}
