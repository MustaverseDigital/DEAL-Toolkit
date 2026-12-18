using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.Utility;
using UnityEngine;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Base class for all decks in the game <para/>
    /// A deck is a type of card holder that can either be a player's hand or a dealer's deck.
    /// Cards can be added or removed from the deck.
    /// </summary>
    public class BaseDeck : CardHolder
    {
        [SerializeField]
        protected DeckSO deckSO;

        [SerializeField]
        protected List<BaseCard> cardPool;

        public List<BaseCard> DebugVisibleCardPool => cardPool;

        private bool _newSelectionRegistered = false;
        private int _aiPickIndex;
        private IEnumerable<BaseCard>[] _aiCardChoiceCombinations;

        [SerializeField]
        protected BaseDeck targetDeck;

        [SerializeField]
        protected CardDropZone dropZone;
        
        private Coroutine _snapBufferToCardCoroutine;

        /// <summary>
        /// Debug method to test revealing all cards in the deck
        /// </summary>
        public void TestShowHand()
        {
            foreach (var card in cardPool)
            {
                TweenHelper.Instance.ShowCard(card);
            }
        }

        private void Start()
        {
            if (dropZone != null)
                dropZone.BindToDeck(this);
            OnRefreshData();
        }

        /// <summary>
        /// Initialize the deck with a given deck data
        /// </summary>
        /// <param name="data"></param>
        public virtual void InitDeck(DeckSO data)
        {
            deckSO = data;
            cardPool = new List<BaseCard>();
            for (int i = 0; i < deckSO.CardPool.Count; i++)
            {
                var go = NetworkEventSystem.Instantiate(DealEngine.Instance.GlobalInfoSO.cardPrefabPath, transform.position, transform.rotation);
                var card = go.GetComponent<BaseCard>();
                card.CardSO = deckSO.CardPool[i];
                card.CardSO.index = i;
            }
            OnRefreshData();
        }

        public override void OnCardClaimed(BaseCard c)
        {
            cardPool.Add(c);
            c.RefreshFace();
            OnRefreshData(force: true);
        }

        /// <summary> Redraw every card of this pile face up or face down, as this screen should show it now. </summary>
        public void RefreshFaces()
        {
            if (cardPool == null) return;
            foreach (var card in cardPool)
                if (card != null) card.RefreshFace();
        }

        public override void OnCardCleared(BaseCard c)
        {
            cardPool.Remove(c);
        }

        public override bool OnCardSelected(BaseCard c)
        {
            if (CardPickBuffer.Contains(c))
            {
                CardPickBuffer.Remove(c);
                return false;
            }
            else
            {
                CardPickBuffer.Add(c);
                return true;
            }
        }

        public override void RegisterCardSelection(Avatar executor, CardChoice cardChoice)
        {
            foreach (var card in CardPickBuffer)
            {
                card.ResetCardData();
            }
            CardPickBuffer.Clear();
            CardPickChoice = cardChoice;
            CardPickExecutor = executor;
            OnRefreshData();

            var sendImmediately = true;

            // Determine effective dynamic count if enabled
            if (cardChoice.useDynamicCount)
            {
                var effective = cardChoice.GetEffectiveCount(this);
                if (effective != cardChoice.count)
                {
                    var modifiedChoice = cardChoice;
                    modifiedChoice.count = effective;
                    cardChoice = modifiedChoice;
                    CardPickChoice = modifiedChoice;
                }
            }

            // A computer player only stands in for a pick a person would make by hand. Rules that pick
            // by themselves (from the top, at random, all) run the same for every executor.
            if (executor.IsAI && cardChoice.rule == CardChoiceRule.Specific)
            {
                if (!_newSelectionRegistered)
                {
                    _aiCardChoiceCombinations = executor.GenerateAutoPickCombinations(cardPool, cardChoice);
                    _aiPickIndex = 0;
                }
                CardPickBuffer.AddRange(_aiCardChoiceCombinations[_aiPickIndex]);
                _aiPickIndex++;
            }
            else
            {
                switch (cardChoice.rule)
                {
                    // Manual selection
                    case CardChoiceRule.Specific:
                    {
                        // Any further logic for manual selection
                        sendImmediately = false;
                        break;
                    }
                    // Auto selection
                    case CardChoiceRule.FromTop:
                    case CardChoiceRule.Random:
                    case CardChoiceRule.All:
                    {
                        sendImmediately = !cardChoice.holdIfAutoSelected;
                        var cards = PickCards(cardChoice);
                        foreach (var card in cards)
                        {
                            // card.ToggleSelect();
                            if (card == null) continue;
                            if (!card.IsPicked)
                            {
                                // Directly perform selection without trait toggle side-effects
                                card.PerformDefaultSelection();
                            }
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
            }

            _newSelectionRegistered = true;
            
            if (sendImmediately)
            {
                CompleteCardSelection();
            }
        }
        
        public override void UnregisterCardSelection(Avatar executor)
        {
            CardPickBuffer.Clear();
            // CardPickChoice = null;
            CardPickExecutor = null;
            _newSelectionRegistered = false;
            OnRefreshData();
        }

        public override void ClearOwnership(BaseCard c)
        {
            cardPool.Remove(c);
            base.ClearOwnership(c);
        }
        
        public override void ClaimOwnership(BaseCard c)
        {
            base.ClaimOwnership(c);
            OnRefreshData();
        }

        public virtual void RearrangeCardOrder(BaseCard c, int newIndex)
        {
            cardPool.Remove(c);
            cardPool.Insert(newIndex, c);
        }
        
        public override BaseCard[] PickCards(CardChoice choice)
        {
            switch (choice.rule)
            {
                case CardChoiceRule.FromTop:
                    {
                        if (cardPool.Count <= 0)
                        {
                            DealLogger.LogError(LogCategory.Deck, $"Deck max amount in deck is {gameObject.name}");
                            return null;
                        }
                        var cards = cardPool.GetRange(0, choice.count);
                        return cards.ToArray();
                    }
                case CardChoiceRule.Random:
                    {
                        if (cardPool.Count <= 0)
                        {
                            DealLogger.LogError(LogCategory.Deck, $"Deck max amount in deck is {gameObject.name}");
                            return null;
                        }
                        if (RNGProvider.IsInitialized)
                        {
                            return RNGProvider.Instance.PickMultiple(cardPool, choice.count).ToArray();
                        }
                        // Fallback: index-based random selection (non-seeded, no pool mutation)
                        var count = Mathf.Min(choice.count, cardPool.Count);
                        var indices = new List<int>(cardPool.Count);
                        for (int i = 0; i < cardPool.Count; i++) indices.Add(i);
                        var result = new BaseCard[count];
                        for (int i = 0; i < count; i++)
                        {
                            var pick = UnityEngine.Random.Range(0, indices.Count);
                            result[i] = cardPool[indices[pick]];
                            indices[pick] = indices[^1];
                            indices.RemoveAt(indices.Count - 1);
                        }
                        return result;
                    }
                case CardChoiceRule.All:
                    {
                        return cardPool.ToArray();
                    }
                default:
                    {
                        DealLogger.LogError(LogCategory.Deck, $"Card choice rule {choice.rule} is not implemented!");
                        return null;
                    }
            }
        }

        public override void TransferCard(BaseCard c, CardHolder newOwner)
        {
            if (cardPool.Count <= 0)
            {
                DealLogger.LogError(LogCategory.Deck, "Deck is empty");
                return;
            }
            _newSelectionRegistered = false;
            base.TransferCard(c, newOwner);
        }

        public override void TransferCards(IEnumerable<BaseCard> cards, CardHolder newOwner)
        {
            if (cardPool.Count <= 0)
            {
                DealLogger.LogError(LogCategory.Deck, "Deck is empty");
                return;
            }
            _newSelectionRegistered = false;
            // Build position lookup to avoid O(n) IndexOf per sort comparison
            var positionMap = new Dictionary<BaseCard, int>(cardPool.Count);
            for (int i = 0; i < cardPool.Count; i++)
                positionMap[cardPool[i]] = i;
            var cardList = cards as List<BaseCard> ?? cards.ToList();
            cardList.Sort((a, b) =>
            {
                positionMap.TryGetValue(a, out var posA);
                positionMap.TryGetValue(b, out var posB);
                return posA.CompareTo(posB);
            });
            base.TransferCards(cardList, newOwner);
        }

        public override int GetHolderId()
        {
            if (avatar != null)
            {
                return avatar.SeatId;
            }
            else
            {
                return Index;
            }
        }

        public override int GetSize()
        {
            return cardPool.Count;
        }

        /// <summary>
        /// Removes every card except the newest <paramref name="keepNewest"/> and returns what the removed
        /// cards were, so a card source can deal them again. Cards whose data is hidden here are removed
        /// but not returned.
        /// </summary>
        public List<CardSO> RecycleOldest(int keepNewest = 0)
        {
            var recycled = new List<CardSO>();
            var removeCount = Mathf.Max(0, cardPool.Count - Mathf.Max(0, keepNewest));
            for (var i = 0; i < removeCount; i++)
            {
                var card = cardPool[i];
                if (card == null) continue;
                if (card.CardSO != null && !HiddenCardSO.IsHidden(card.CardSO)) recycled.Add(card.CardSO);
                NetworkEventSystem.Destroy(card.gameObject);
            }
            cardPool.RemoveRange(0, removeCount);
            return recycled;
        }

        public void ClearPool()
        {
            foreach (var card in cardPool)
            {
                NetworkEventSystem.Destroy(card.gameObject);
            }
            cardPool.Clear();
        }

        public void SnapBufferToCard(BaseCard draggedCard)
        {
            if (_snapBufferToCardCoroutine != null)
            {
                return;
            }
            var candidates = CardPickBuffer.Except(new[] { draggedCard }).Where(c => c.IsPicked).ToList();
            if (candidates.Count <= 0)
            {
                return;
            }
            draggedCard.SetAsDragHead();
            foreach (var card in candidates)
            {
                card.SaveTransform();
            }
            _snapBufferToCardCoroutine = StartCoroutine(SnapBufferToCardCoroutine(draggedCard, candidates));
        }

        private IEnumerator SnapBufferToCardCoroutine(BaseCard draggedCard, List<BaseCard> buffer)
        {
            while (true)
            {
                var pointer = draggedCard.transform.position;
                var slotIndex = 1;
                foreach (var card in buffer)
                {
                    card.FollowPointer(pointer, slotIndex);
                    slotIndex++;
                }
                yield return null;
            }
        }

        public void StopSnapBufferToCard()
        {
            if (_snapBufferToCardCoroutine != null)
            {
                StopCoroutine(_snapBufferToCardCoroutine);
                _snapBufferToCardCoroutine = null;
            }

            foreach (var card in CardPickBuffer)
            {
                card.UnsetDragHead();
                card.RestoreTransform();
            }
        }
    }

    [Serializable]
    public class UserDeckArray
    {
        public BaseDeck[] Decks;
    }
}
