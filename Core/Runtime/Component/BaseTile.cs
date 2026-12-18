using System;
using Mustaverse.DEAL.Poker;
using System.Collections.Generic;
using System.Linq;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.Utility;
using UnityEngine;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Helper;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// How a tile refills its card pool when empty.
    /// </summary>
    public enum TileRefillSource
    {
        /// <summary>Copy fresh cards from tileSO.CardPool (current default behavior).</summary>
        RegenerateFromTemplate,
        /// <summary>Recycle CardSO references from a specific deck (e.g., discard pile).</summary>
        RecycleFromDeck,
        /// <summary>Do not refill. A draw takes what is left, and the game flow decides what an empty source means.</summary>
        None,
    }

    /// <summary>
    /// Base class for all tiles in the game <para/>
    /// A tile is a type of card holder that generates cards from tile data.
    /// Usually used as a card pool for players to draw cards from.
    /// </summary>
    public class BaseTile : CardHolder
    {
        [SerializeField]
        protected TileSO tileSO;

        [SerializeField]
        protected List<CardSO> cardPool;

        [SerializeField]
        protected bool shuffleOnRefresh = true;

        [Header("Refill Settings")]
        [SerializeField]
        protected TileRefillSource refillSource = TileRefillSource.RegenerateFromTemplate;

        [SerializeField]
        [Tooltip("The deck to recycle cards from (only used when refillSource = RecycleFromDeck)")]
        protected FSM.ActionActorParams recycleDeckSource;

        [SerializeField]
        [Tooltip("How many of the newest cards stay on that deck when it is recycled. 1 keeps the top card of a discard pile in play.")]
        protected int recycleKeepNewest;

        [SerializeField]
        [Tooltip("When there is nothing to recycle: on = start a fresh copy of the template (old behaviour), off = stay empty.")]
        protected bool regenerateWhenNothingToRecycle = true;

        protected List<BaseCard> cardBuffer;

        public virtual void InitCardData(TileSO data)
        {
            _filledOnce = false;
            tileSO = data;
            cardPool = new List<CardSO>();
            cardBuffer = new List<BaseCard>();
            OnRefreshData();
        }

        public override void OnCardCleared(BaseCard c)
        {
            cardBuffer.Remove(c);
        }

        public void AddCard(CardSO cardData)
        {
            cardPool.Add(cardData);
        }

        public CardSO FindCardSO(CardSOJsonData cardData)
        {
            var matchingList = tileSO.CardPool.Where(c =>
                NetworkEventSystem.GetUniqueId(c) == cardData.CardSOUniqueId).ToList();
            return matchingList.Count > 0 ? matchingList[0] : null;
        }

        public void GenerateCard(CardSOJsonData cardData)
        {
            // TODO: not spawn based on suit and number
            var matchingList = tileSO.CardPool.Where(c =>
                c.Suit() == (GlobalEnum.PokerSuit)Enum.Parse(typeof(GlobalEnum.PokerSuit), cardData.Suit) &&
                c.Number() == cardData.Number).ToList();
            if (cardPool != null && matchingList.Count > 0)
            {
                cardPool.Add(matchingList[0]);
            }
        }

        public void GenerateCards(IEnumerable<CardSOJsonData> cardDatas)
        {
            foreach (var cardData in cardDatas)
            {
                GenerateCard(cardData);
            }
        }

        public override int GetHolderId()
        {
            if (tileSO != null)
            {
                return tileSO.Index;
            }
            else if (avatar != null)
            {
                return avatar.SeatId;
            }
            else
            {
                return -1;
            }
        }

        public override int GetSize()
        {
            return cardPool.Count;
        }
        
        public override void RegisterCardSelection(Avatar executor, CardChoice cardChoice)
        {
            var sendImmediately = true;

            CardPickExecutor = executor;

            // Dynamic count evaluation using executor's avatar deck if any (fallback none)
            if (cardChoice.useDynamicCount && executor != null && executor.deck is { Length: > 0 })
            {
                var effective = cardChoice.GetEffectiveCount(executor.deck[0]);
                if (effective != cardChoice.count)
                {
                    var modified = cardChoice;
                    modified.count = effective;
                    cardChoice = modified;
                }
                if (cardChoice.count <= 0)
                {
                    // Nothing to draw, still send selection event (empty)
                    if (sendImmediately)
                    {
                        CompleteCardSelection();
                    }
                    return;
                }
            }
            
            switch (cardChoice.rule)
            {
                // Manual selection
                case CardChoiceRule.Specific:
                {
                    sendImmediately = false;
                    throw new NotImplementedException("Manual selection not implemented!");
                    break;
                }
                // Auto selection
                case CardChoiceRule.FromTop:
                case CardChoiceRule.Random:
                case CardChoiceRule.All:
                {
                    if (cardChoice.count > 0)
                    {
                        CardPickBuffer.AddRange(PickCards(cardChoice));
                    }
                    break;
                }
                // Not Implemented
                default:
                {
                    DealLogger.LogWarning(LogCategory.Deck, "Card choice rule not implemented!");
                    break;
                }
            }
            
            if (sendImmediately)
            {
                CompleteCardSelection();
            }
        }
        
        public override void UnregisterCardSelection(Avatar executor)
        {
            // No need to do anything here, tile does not have selection
            // Tile is a card pool, so it does not have selection
        }

        public override BaseCard[] PickCards(CardChoice choice)
        {
            if (choice.count <= 0)
            {
                DealLogger.LogWarning(LogCategory.Deck, "PickCards called with non-positive count after dynamic evaluation; returning empty array.");
                return Array.Empty<BaseCard>();
            }

            // A source that takes a pile back deals the cards it still holds first; the refill only
            // supplies the rest. Starting over from the template replaces the whole pool, as before.
            var refillWhenEmpty = _filledOnce && refillSource == TileRefillSource.RecycleFromDeck;
            if (cardPool.Count < choice.count && !refillWhenEmpty)
            {
                RepopulateCardPool();
            }
            var refilled = false;

            switch (choice.rule)
            {
                case CardChoiceRule.FromTop:
                {
                    for (var i = 0; i < choice.count && HasCardToDeal(refillWhenEmpty, ref refilled); i++)
                    {
                        var cardData = cardPool[^1];
                        var dealCard = GenerateCard(cardData);
                        cardPool.RemoveAt(cardPool.Count - 1);
                        cardBuffer.Add(dealCard);
                    }

                    return cardBuffer.ToArray();
                }
                case CardChoiceRule.Random:
                {
                    for (var i = 0; i < choice.count && HasCardToDeal(refillWhenEmpty, ref refilled); i++)
                    {
                        var randomIndex = RNGProvider.IsInitialized
                            ? RNGProvider.Instance.Range(0, cardPool.Count)
                            : UnityEngine.Random.Range(0, cardPool.Count);
                        var cardData = cardPool[randomIndex];
                        var dealCard = GenerateCard(cardData);
                        cardPool.RemoveAt(randomIndex);
                        cardBuffer.Add(dealCard);
                    }

                    return cardBuffer.ToArray();
                }
                default:
                {
                    throw new NotImplementedException("Card choice rule not implemented for tile!");
                }
            }
        }

        /// <summary>
        /// True while a card can be dealt. When the pool runs dry part-way through a draw and
        /// <paramref name="refillWhenEmpty"/> is set, it refills once and deals from the refill.
        /// </summary>
        private bool HasCardToDeal(bool refillWhenEmpty, ref bool refilled)
        {
            if (cardPool.Count > 0) return true;
            if (!refillWhenEmpty || refilled) return false;
            refilled = true;
            RepopulateCardPool();
            return cardPool.Count > 0;
        }

        public override void OnRefreshData(bool force=false)
        {
            if (shuffleOnRefresh)
            {
                Shuffle();
            }
            cardBuffer.Clear();
        }
        
        /// <summary> False until the pool has been filled once: the first fill is the deal, not a refill. </summary>
        private bool _filledOnce;

        protected virtual void RepopulateCardPool()
        {
            // The very first fill always comes from the template. What happens when the source runs
            // out later is the game's choice (refillSource).
            if (!_filledOnce)
            {
                _filledOnce = true;
                RepopulateFromSource();
                return;
            }

            switch (refillSource)
            {
                case TileRefillSource.RecycleFromDeck:
                    RepopulateFromDeck();
                    break;

                case TileRefillSource.None:
                    break;

                case TileRefillSource.RegenerateFromTemplate:
                default:
                    RepopulateFromSource();
                    break;
            }
        }

        private void RepopulateFromSource()
        {
            if (tileSO.Pool_Mode == TilePoolMode.Weighted)
                RepopulateFromWeighted();
            else
                RepopulateFromTemplate();
        }

        private void RepopulateFromWeighted()
        {
            var pool = tileSO.WeightedCardPool;

            if (pool == null || pool.Count == 0)
            {
                Debug.LogError($"[BaseTile] {tileSO.Label}: WeightedCardPool is empty. No cards generated.");
                cardPool.Clear();
                return;
            }

            // Build valid-entry list with cumulative weights in one pass.
            var validEntries = new List<(CardSO card, int cumWeight)>();
            int runningTotal = 0;

            for (int i = 0; i < pool.Count; i++)
            {
                var entry = pool[i];

                if (entry.card == null)
                {
                    Debug.LogWarning($"[BaseTile] {tileSO.Label}: WeightedCardPool[{i}] has a null card reference — skipping.");
                    continue;
                }
                if (entry.weight <= 0)
                {
                    Debug.LogWarning($"[BaseTile] {tileSO.Label}: WeightedCardPool entry '{entry.card.name}' has invalid weight ({entry.weight}) — skipping.");
                    continue;
                }

                runningTotal += entry.weight;
                validEntries.Add((entry.card, runningTotal));
            }

            if (validEntries.Count == 0)
            {
                Debug.LogError($"[BaseTile] {tileSO.Label}: All WeightedCardPool entries are invalid. No cards generated.");
                cardPool.Clear();
                return;
            }

            // Sample with replacement — one draw per valid entry.
            var newCards = new List<CardSO>(validEntries.Count);
            for (int slot = 0; slot < validEntries.Count; slot++)
            {
                int roll = RNGProvider.IsInitialized
                    ? RNGProvider.Instance.Range(0, runningTotal)
                    : UnityEngine.Random.Range(0, runningTotal);

                // Linear scan on cumulative-weight array to select entry.
                CardSO selected = validEntries[validEntries.Count - 1].card; // fallback to last
                for (int j = 0; j < validEntries.Count; j++)
                {
                    if (roll < validEntries[j].cumWeight)
                    {
                        selected = validEntries[j].card;
                        break;
                    }
                }
                newCards.Add(selected);
            }

            ShuffleIfEnabled(newCards);
            cardPool.Clear();
            cardPool.AddRange(newCards);
        }

        private void RepopulateFromTemplate()
        {
            var newCards = new List<CardSO>(tileSO.CardPool);
            ShuffleIfEnabled(newCards);
            cardPool.Clear();
            cardPool.AddRange(newCards);
        }

        private void RepopulateFromDeck()
        {
            if (DealEngine.Instance?.stateMachineComponent == null)
            {
                DealLogger.LogWarning(LogCategory.Deck, "RecycleFromDeck: DealEngine not available, falling back to template.");
                RepopulateFromTemplate();
                return;
            }

            var sourceDecks = DealEngine.Instance.stateMachineComponent.GetActorDeck(recycleDeckSource);
            var recycledCards = new List<CardSO>();

            foreach (var deck in sourceDecks)
            {
                if (deck is BaseDeck baseDeck && baseDeck.DebugVisibleCardPool != null)
                {
                    // The cards are consumed by the tile; the newest ones may stay where they are.
                    recycledCards.AddRange(baseDeck.RecycleOldest(recycleKeepNewest));
                }
            }

            if (recycledCards.Count == 0)
            {
                if (!regenerateWhenNothingToRecycle)
                {
                    DealLogger.LogWarning(LogCategory.Deck, "RecycleFromDeck: No cards to recycle, the tile stays empty.");
                    return;
                }
                DealLogger.LogWarning(LogCategory.Deck, "RecycleFromDeck: No cards to recycle, falling back to template.");
                RepopulateFromTemplate();
                return;
            }

            // Cards still in the pool stay on top: they are dealt before the recycled ones.
            ShuffleIfEnabled(recycledCards);
            cardPool.InsertRange(0, recycledCards);
        }

        private void ShuffleIfEnabled<T>(IList<T> list)
        {
            if (!shuffleOnRefresh) return;

            if (RNGProvider.IsInitialized)
            {
                RNGProvider.Instance.Shuffle(list);
            }
            else
            {
                // Fallback for non-IList (List<T> implements IList)
                if (list is List<T> concreteList)
                {
                    concreteList.Shuffle();
                }
            }
        }
        
        protected virtual BaseCard GenerateCard(CardSO cardData)
        {
            var cardObj = NetworkEventSystem.Instantiate(DealEngine.Instance.GlobalInfoSO.cardPrefabPath,
                transform.position, transform.rotation);
            cardObj.transform.SetParent(transform);
            var card = cardObj.GetComponent<BaseCard>();
            card.SetCardData(cardData, this);
            return card;
        }

        protected void Shuffle()
        {
            if (RNGProvider.IsInitialized)
            {
                RNGProvider.Instance.Shuffle(cardPool);
            }
            else
            {
                cardPool.Shuffle();
            }
            tileSO.OnShuffleEvent?.Invoke();
        }
    }
}
