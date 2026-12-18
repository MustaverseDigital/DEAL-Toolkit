using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// Chooses the cards that are about to move. By default the chooser picks from their own pile (dealing,
    /// discarding); with <see cref="pickFromAnotherPile"/> they pick out of another pile (drawing).
    /// Replaces the former Draw Pre action.
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Deal Pre", fileName = "DealPreAction")]
    [DealBlock(DealBlockIntent.DealAndDraw,
        "Chooses which cards will leave a pile: the top N, random, all, or picked by hand, from the chooser's own pile or out of another pile; DealPostAction then moves them.",
        "決定哪些牌要離開牌堆：最上面 N 張、隨機、全部或親手挑，挑自己的牌堆或別的牌堆皆可；之後由 DealPostAction 移牌。",
        Notes = "First half of a pair: follow it with DealPostAction, which moves the cards. When picking from another pile, set DealPostAction to Take From Target with the same two sides.",
        NotesZh = "成對使用的前半：後面接 DealPostAction 來移牌。從別的牌堆挑牌時，DealPostAction 要設成「從目標拿過來」，兩邊的對象填一樣。")]
    public class DealPreAction : ScriptableAction
    {
        [Tooltip("Who chooses. Without Pick From Another Pile, the cards also come from this side's pile.")]
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private CardChoice cardChoice;

        [Tooltip("On: the chooser picks out of the pile below instead of their own, e.g. the draw pile or an opponent's hand.")]
        [SerializeField] private bool pickFromAnotherPile;
        [Tooltip("Pick From Another Pile only: the pile the cards are picked out of.")]
        [SerializeField] private ActionActorParams targetActorParams;

        public override void Execute(DealFSM smc)
        {
            var actorAvatar = smc.GetActorAvatar(subjectActorParams);
            var pile = smc.GetActorDeck(pickFromAnotherPile ? targetActorParams : subjectActorParams)[0];
            smc.RequestCardPick(actorAvatar, pile, cardChoice);
        }
    }
}
