using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// FSM action that explicitly triggers card recycling from a source deck to a target tile.
    /// Cards are moved as CardSO references (old instances destroyed, fresh instances on next draw).
    /// </summary>
    [CreateAssetMenu(fileName = "RecycleToTileAction", menuName = "DEAL/FSM/Action/Deck/Recycle To Tile")]
    public class RecycleToTileAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams sourceDeckParams;
        [SerializeField] private int targetTileIndex;
        [SerializeField] private bool shuffleAfterRecycle = true;

        public override void Execute(DealFSM smc)
        {
            var engine = DealEngine.Instance;
            if (engine?.ActiveSystemTileArray == null || targetTileIndex >= engine.ActiveSystemTileArray.Length)
            {
                DealLogger.LogWarning(LogCategory.Deck, $"RecycleToTileAction: Invalid tile index {targetTileIndex}");
                return;
            }

            var tile = engine.ActiveSystemTileArray[targetTileIndex];
            var sourceDecks = smc.GetActorDeck(sourceDeckParams);

            int recycledCount = 0;
            foreach (var deck in sourceDecks)
            {
                if (deck is BaseDeck baseDeck && baseDeck.DebugVisibleCardPool != null)
                {
                    foreach (var card in baseDeck.DebugVisibleCardPool)
                    {
                        if (card?.CardSO != null && !HiddenCardSO.IsHidden(card.CardSO))
                        {
                            tile.AddCard(card.CardSO);
                            recycledCount++;
                        }
                    }
                    baseDeck.ClearPool();
                }
            }

            if (shuffleAfterRecycle)
            {
                tile.OnRefreshData();
            }

            DealLogger.Log(LogCategory.Deck, $"RecycleToTileAction: Recycled {recycledCount} cards to tile {targetTileIndex}");
        }
    }
}
