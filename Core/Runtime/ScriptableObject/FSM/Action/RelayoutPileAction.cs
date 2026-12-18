using Mustaverse.DEAL.Blocks;
using UnityEngine;
using Mustaverse.DEAL.FSM; // added for ScriptableAction & ActionActorParams

namespace Mustaverse.DEAL.Core.Runtime.ScriptableObject.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Relayout Pile", fileName = "RelayoutPileAction")]
    [DealBlock(DealBlockIntent.Presentation,
        "Redraws the chosen piles on screen so the card layout matches what the piles hold now; no card moves and no rule changes.",
        "依目前的內容重新排列指定牌堆在畫面上的位置；不移動任何牌，也不影響規則。")]
    public class RelayoutPileAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams actorParams;

        public override void Execute(DealFSM smc)
        {
            var cardHolders = smc.GetActorDeck(actorParams);
            if (cardHolders == null)
            {
                DealLogger.LogError(LogCategory.FSM, "RelayoutPileAction: No card holders resolved from actor params");
                return;
            }
            foreach (var cardHolder in cardHolders)
            {
                if (cardHolder is BaseDeck deck)
                {
                    deck.OnRefreshData(force: true);
                }
                else
                {
                    DealLogger.LogWarning(LogCategory.FSM, $"RelayoutPileAction: {cardHolder} is not a BaseDeck");
                }
            }
        }
    }
}
