using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Clear Deck", fileName = "ClearDeckAction")]

    [DealBlock(DealBlockIntent.MoveAndDiscard,
        "Removes every card from the chosen piles; the actor field picks whose pile or which system pile is emptied.",
        "移除指定牌堆裡的所有牌，由 actor 欄位選擇清空誰的牌堆或哪個系統牌區。",
        Notes = "The cards are deleted, not moved to a discard pile.",
        NotesZh = "牌會被刪除，不是移到棄牌堆。")]
    public class ClearDeckAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams actorParams;

        public override void Execute(DealFSM smc)
        {
            var cardHolders = smc.GetActorDeck(actorParams);
            foreach (var cardHolder in cardHolders)
            {
                if (cardHolder is BaseDeck deck)
                {
                    deck.ClearPool();
                }
                else
                {
                    DealLogger.LogError(LogCategory.Deck, $"ClearDeckAction: {cardHolder} is not a deck");
                }
            }
        }
    }
}