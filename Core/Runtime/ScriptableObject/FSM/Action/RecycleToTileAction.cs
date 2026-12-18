using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// FSM action that explicitly triggers card recycling from a source deck to a target tile.
    /// Cards are moved as CardSO references (old instances destroyed, fresh instances on next draw).
    /// </summary>
    [CreateAssetMenu(fileName = "RecycleToTileAction", menuName = "DEAL/FSM/Action/Deck/Recycle To Tile")]
    [DealBlock(DealBlockIntent.MoveAndDiscard,
        "Returns the cards of the chosen piles to a card source so they can be drawn again, optionally reshuffling it and leaving the newest cards where they are.",
        "把指定牌堆的牌收回牌源，之後可以再抽到；可選擇收回後重新洗牌，也可以把最新的幾張留在原地。")]
    public class RecycleToTileAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams sourceDeckParams;
        [SerializeField] private int targetTileIndex;
        [SerializeField] private bool shuffleAfterRecycle = true;
        [Tooltip("How many of the newest cards stay on each pile. 1 keeps the top card of a discard pile in play.")]
        [SerializeField] private int keepNewest;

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
                    foreach (var card in baseDeck.RecycleOldest(keepNewest))
                    {
                        tile.AddCard(card);
                        recycledCount++;
                    }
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
