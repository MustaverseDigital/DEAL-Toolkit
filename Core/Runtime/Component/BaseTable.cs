using UnityEngine;
using System.Collections.Generic;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.CardTrait;
using System;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Modifier;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Data structure for selective card highlighting
    /// </summary>
    [System.Serializable]
    public class SelectiveHighlightData
    {
        public bool isActive;
        public List<BaseCard> targetCards;
    }

    /// <summary>
    /// Generic card selection mode for modifier traits
    /// </summary>
    public class ModifierTraitSelectionMode
    {
        public bool IsActive { get; private set; } = false;
        public ModifierTrait ActiveModifierTrait { get; private set; }
        public BaseCard SourceCard { get; private set; }
        public List<BaseCard> SelectedCards { get; private set; } = new List<BaseCard>();
        public List<BaseCard> AvailableCards { get; private set; } = new List<BaseCard>();
        /// <summary>上一次完成選擇時可被選的牌(Exit 會清掉 AvailableCards,完成後的擴大範圍要用)。</summary>
        public List<BaseCard> LastAvailableCards { get; private set; } = new List<BaseCard>();
        public int RequiredSelectionCount { get; private set; } = 1;
        
        public event Action<bool> OnSelectionModeChanged;
        public event Action<List<BaseCard>> OnSelectionCompleted;
        public event Action OnSelectionCancelled;

        public void Enter(ModifierTrait modifierTrait, BaseCard sourceCard, List<BaseCard> availableCards, int requiredCount = 1)
        {
            ActiveModifierTrait = modifierTrait;
            SourceCard = sourceCard;
            AvailableCards = new List<BaseCard>(availableCards);
            RequiredSelectionCount = requiredCount;
            SelectedCards.Clear();
            IsActive = true;
            var fsm = DealEngine.Instance.stateMachineComponent;
            var pickTargets = fsm.GetActorDeck(ActiveModifierTrait.ConditionCheckTarget);
            foreach (var pickTarget in pickTargets)
            {
                fsm.RequestCardPick(DealEngine.Instance.LocalAvatar, pickTarget, new CardChoice()
                {
                    count = RequiredSelectionCount,
                    isRevealedToPicker = false,
                    rule = CardChoiceRule.Specific
                });
            }
            OnSelectionModeChanged?.Invoke(true);
        }

        public void Exit()
        {
            var fsm = DealEngine.Instance.stateMachineComponent;
            var pickTargets = fsm.GetActorDeck(ActiveModifierTrait?.ConditionCheckTarget);
            foreach (var pickTarget in pickTargets)
            {
                fsm.CancelCardPick(DealEngine.Instance.LocalAvatar, pickTarget, isCancelTurnLock: false);
            }
            IsActive = false;
            // ActiveModifierTrait = null;
            // SourceCard = null;
            AvailableCards.Clear();
            SelectedCards.Clear();
            RequiredSelectionCount = 1;
            OnSelectionModeChanged?.Invoke(false);
        }

        public bool TrySelectCard(BaseCard card)
        {
            if (!IsActive || !AvailableCards.Contains(card)) return false;

            if (SelectedCards.Contains(card))
            {
                SelectedCards.Remove(card);
            }
            else if (SelectedCards.Count < RequiredSelectionCount)
            {
                SelectedCards.Add(card);
            }
            else
            {
                // Replace the first selected card if at capacity
                SelectedCards[0] = card;
            }

            // Auto-complete if we have enough selections
            if (SelectedCards.Count == RequiredSelectionCount)
            {
                CompleteSelection();
            }

            return true;
        }

        public void CompleteSelection()
        {
            if (!IsActive) return;
            
            var selectedCards = new List<BaseCard>(SelectedCards);
            LastAvailableCards = new List<BaseCard>(AvailableCards);
            Exit();
            OnSelectionCompleted?.Invoke(selectedCards);
        }

        public void CancelSelection()
        {
            if (!IsActive) return;
            
            Exit();
            OnSelectionCancelled?.Invoke();
        }
    }

    public partial class BaseTable : MonoBehaviour
    {
        [Header("Table Specific Fields")]
        [SerializeField]
        private BaseTile[] systemTileArray;
        public BaseTile[] SystemTileArray
        {
            get => systemTileArray;
        }

        [SerializeField]
        private BaseDeck[] systemDeckArray;
        public BaseDeck[] SystemDeckArray
        {
            get => systemDeckArray;
        }

        [SerializeField]
        private UserDeckArray[] userDeckArray;
        public UserDeckArray[] UserDeckArray
        {
            get => userDeckArray;
        }

        [SerializeField]
        private BaseSeat[] seatArray;
        public BaseSeat[] SeatArray
        {
            get => seatArray;
        }

        // Toggle to enable/disable selection cancellation checks
        [Header("Selection Mode Settings")]
        [SerializeField]
        private bool enableModifierTraitSelectionCancellation = true;
        public bool EnableModifierTraitSelectionCancellation
        {
            get => enableModifierTraitSelectionCancellation;
            set => enableModifierTraitSelectionCancellation = value;
        }

        /// <summary>
        /// 找到桌上所有的牌
        /// </summary>
        /// <returns>所有牌的列表</returns>
        public List<BaseCard> GetAllCardsOnTable()
        {
            var allCards = new List<BaseCard>();

            // 從系統牌組中獲取牌
            if (systemDeckArray != null)
            {
                foreach (var deck in systemDeckArray)
                {
                    if (deck != null && deck.DebugVisibleCardPool != null)
                    {
                        allCards.AddRange(deck.DebugVisibleCardPool);
                    }
                }
            }

            // 從玩家牌組中獲取牌
            if (userDeckArray != null)
            {
                foreach (var userDeck in userDeckArray)
                {
                    if (userDeck != null && userDeck.Decks != null)
                    {
                        foreach (var deck in userDeck.Decks)
                        {
                            if (deck != null && deck.DebugVisibleCardPool != null)
                            {
                                allCards.AddRange(deck.DebugVisibleCardPool);
                            }
                        }
                    }
                }
            }

            return allCards;
        }

        /// <summary>
        /// 通用：變更指定卡牌的 CardSO（抽象/虛擬，供子類擴充）
        /// </summary>
        /// <param name="card">要變更的卡牌</param>
        /// <param name="newCardSO">新的 CardSO</param>
        public virtual void ChangeCardDataSO(BaseCard card, CardSO newCardSO)
        {
            if (card != null && newCardSO != null)
            {
                card.ChangeCardDataSO(newCardSO);
                // 可在此觸發事件通知（如 OnCardChanged），暫不實作，待子類擴充
            }
        }

        /// <summary>
        /// 通用：查找符合條件的 CardSO
        /// </summary>
        /// <param name="predicate">查找條件</param>
        /// <returns>第一個符合條件的 CardSO，找不到則回傳 null</returns>
        public virtual CardSO FindCardSO(System.Func<CardSO, bool> predicate)
        {
            if (predicate == null) return null;
            // 假設有全域 CardSO 集合可查找，這裡僅示意
            if (DealEngine.Instance?.GlobalInfoSO?.Tiles != null)
            {
                foreach (var tileSO in DealEngine.Instance.GlobalInfoSO.Tiles)
                {
                    if (tileSO?.CardPool != null)
                    {
                        foreach (var cardSO in tileSO.CardPool)
                        {
                            if (predicate(cardSO))
                                return cardSO;
                        }
                    }
                }
            }
            return null;
        }

        // Selection mode management
        private ModifierTraitSelectionMode _modifierTraitSelectionMode = new ModifierTraitSelectionMode();

        /// <summary>
        /// Property to check if modifier trait selection mode is currently active
        /// </summary>
        public bool IsModifierTraitSelectionActive => _modifierTraitSelectionMode.IsActive;

        /// <summary>The active targeting trait, for game-layer presentation.</summary>
        public ModifierTrait ActiveModifierTrait => IsModifierTraitSelectionActive
            ? _modifierTraitSelectionMode.ActiveModifierTrait : null;

        /// <summary>
        /// Game-layer hook for routing ApplyOnClick modifier traits that target
        /// monster entities (<see cref="ModifierTrait.TargetsEnemyEntity"/>) instead
        /// of cards. The game layer (e.g. the game's EnemyEntitySelectionMode)
        /// registers a callback that drives the highlight + click pipeline and
        /// resolves each chosen monster's SystemDeck back into <see cref="ModifierTrait.ApplyEffects"/>
        /// as the <c>applyTargetHolder</c>.
        /// </summary>
        public static Action<ModifierTrait, BaseCard, int> EnemyEntitySelectionHandler;

        /// <summary>
        /// Game-layer hook for the gameplay-v2 dual-effect choice: when a clicked card's
        /// ApplyOnClick trait belongs to a <see cref="ModifierTrait.ExclusiveChoiceGroup"/>
        /// and no choice is recorded yet, the click is routed here (the game shows a
        /// "transmute or bonus?" popup, records the pick in ModifierChoiceRegistry, then
        /// re-drives selection). Unregistered → the default-flag fallback applies.
        /// Args: (source card, the ApplyOnClick trait that was clicked).
        /// </summary>
        public static Action<BaseCard, ModifierTrait> ExclusiveChoiceHandler;

        protected virtual void Awake()
        {
            // Subscribe to selection mode events
            _modifierTraitSelectionMode.OnSelectionModeChanged += OnSelectionModeChanged;
            _modifierTraitSelectionMode.OnSelectionCompleted += OnModifierTraitSelectionCompleted;
            _modifierTraitSelectionMode.OnSelectionCancelled += OnModifierTraitSelectionCancelled;
        }

        protected virtual void Update()
        {
            CheckForModifierTraitSelectionCancellation();
        }
        
        protected virtual void CheckForModifierTraitSelectionCancellation()
        {
            if (!enableModifierTraitSelectionCancellation || !_modifierTraitSelectionMode.IsActive)
            {
                return;
            }

            // Handle ESC key to cancel modifier trait selection
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CancelModifierTraitSelection();
                return;
            }

            // Only raycast on mouse down (not every frame)
            if (!Input.GetMouseButtonDown(0)) return;

            bool shouldCancel = false;
            var cam = Camera.main;
            if (cam != null)
            {
                var ray = cam.ScreenPointToRay(Input.mousePosition);
                if (Physics.Raycast(ray, out var hit))
                {
                    if (hit.collider.TryGetComponent<BaseCard>(out var clickedCard))
                    {
                        if (!_modifierTraitSelectionMode.AvailableCards.Contains(clickedCard)
                            && clickedCard != _modifierTraitSelectionMode.SourceCard)
                        {
                            shouldCancel = true;
                        }
                    }
                    else
                    {
                        shouldCancel = true;
                    }
                }
                else
                {
                    shouldCancel = true;
                }
            }
            else
            {
                shouldCancel = true;
            }

            if (shouldCancel)
            {
                CancelModifierTraitSelection();
            }
        }

        protected virtual void OnDestroy()
        {
            // Unsubscribe from selection mode events
            if (_modifierTraitSelectionMode != null)
            {
                _modifierTraitSelectionMode.OnSelectionModeChanged -= OnSelectionModeChanged;
                _modifierTraitSelectionMode.OnSelectionCompleted -= OnModifierTraitSelectionCompleted;
                _modifierTraitSelectionMode.OnSelectionCancelled -= OnModifierTraitSelectionCancelled;
            }
        }

        /// <summary>
        /// Handle ApplyOnClick modifier trait activation
        /// </summary>
        /// <param name="sourceCard">The card with the modifier trait</param>
        /// <param name="modifierTrait">The modifier trait to process</param>
        /// <returns>True if the card should be selected, false otherwise</returns>
        public virtual bool HandleApplyOnClickModifierTrait(BaseCard sourceCard, ModifierTrait modifierTrait)
        {
            // Removed cancellation flag reset; rely on IsPicked state only.

            // Check if we're already in selection mode - if so, cancel it instead of entering a new one.
            // Route through CancelSelection (not the silent Exit) so OnModifierTraitSelectionCancelled
            // runs and the ORIGINAL source card reverts to unselected — otherwise clicking another gem
            // mid-targeting leaves the first gem picked and it gets played without its transmute
            // (gameplay-v2 strict-targeting rule: valid target or the card goes back to unselected).
            if (_modifierTraitSelectionMode.IsActive)
            {
                DealLogger.Log(LogCategory.Card, "Already in selection mode - cancelling current selection");
                _modifierTraitSelectionMode.CancelSelection();
                return false; // Don't select the source card
            }

            // Get target cards from ConditionCheckTarget
            var targetCards = GetCardsFromActionActorParams(modifierTrait.ConditionCheckTarget);
            if (targetCards == null || targetCards.Count == 0)
            {
                DealLogger.LogWarning(LogCategory.Card, "No target cards found for ApplyOnClick modifier trait");
                return false;
            }

            // Apply conditions to filter the target cards
            var filteredCards = new List<BaseCard>(targetCards);
            foreach (var condition in modifierTrait.Conditions)
            {
                if (!condition.Verify(modifierTrait, ref filteredCards))
                {
                    DealLogger.LogWarning(LogCategory.Card, "Condition verification failed for ApplyOnClick modifier trait");
                    return false;
                }
            }

            // Effects can impose additional eligibility (e.g. only clubs may
            // become diamonds). Use the same list for picking and highlighting,
            // so the UI never invites a click that cannot change a card.
            if (modifierTrait.SelectionCount > 0 && !modifierTrait.TargetsEnemyEntity &&
                modifierTrait.Effects != null && modifierTrait.Effects.Length > 0)
            {
                filteredCards.RemoveAll(card => !Array.Exists(modifierTrait.Effects,
                    effect => effect != null && effect.CanTargetCard(card)));
            }

            // An empty card-target list is still a previewable targeting state:
            // show the source's effect and let the view dim every unavailable
            // card. No effect can complete until a valid target is selected;
            // tapping the source again or cancelling unwinds the normal mode.
            if (filteredCards.Count == 0 &&
                (modifierTrait.SelectionCount <= 0 || modifierTrait.TargetsEnemyEntity))
            {
                DealLogger.LogWarning(LogCategory.Card, "No cards passed condition verification for ApplyOnClick modifier trait");
                return false;
            }

            // Use the selection count from the modifier trait
            int requiredCount = modifierTrait.SelectionCount;

            // Effects on the source card may grant extra picks (ModifierEffect.BonusSelectionCount),
            // never beyond the number of cards that can actually be picked.
            if (requiredCount > 0 && !modifierTrait.TargetsEnemyEntity)
                requiredCount = Math.Min(requiredCount + ModifierEffect.BonusSelectionCountOn(sourceCard),
                                         Math.Max(requiredCount, filteredCards.Count));

            // SelectionCount == 0 means no target picking is needed — the effects act on
            // the conditionCheckTarget holders directly (e.g. SystemDeck for score-modifying
            // statuses). Apply immediately without entering selection mode.
            if (requiredCount <= 0)
            {
                modifierTrait.ApplyEffects(sourceCard, filteredCards);
                sourceCard.PerformDefaultSelection();
                sourceCard.Owner?.OnRefreshData();
                return false;
            }

            // Enemy-entity targeting: route to the game-layer handler instead of the
            // card-based selection mode. Handler owns the monster highlight + click
            // pipeline and re-enters ApplyEffects with the chosen monster's SystemDeck.
            if (modifierTrait.TargetsEnemyEntity)
            {
                if (EnemyEntitySelectionHandler == null)
                {
                    DealLogger.LogWarning(LogCategory.Card,
                        "ModifierTrait.TargetsEnemyEntity is true but BaseTable.EnemyEntitySelectionHandler " +
                        "is not registered — game layer must wire EnemyEntitySelectionMode on scene init.");
                    return false;
                }

                sourceCard.PerformDefaultSelection();
                EnemyEntitySelectionHandler.Invoke(modifierTrait, sourceCard, requiredCount);
                return false;
            }

            // Use the PerformDefaultSelection method instead of setting IsPicked directly
            sourceCard.PerformDefaultSelection();
            // Enter selection mode
            _modifierTraitSelectionMode.Enter(modifierTrait, sourceCard, filteredCards, requiredCount);

            // Return false to prevent immediate selection of source card
            return false;
        }

        /// <summary>
        /// Get cards from ActionActorParams
        /// </summary>
        /// <param name="actorParams">The actor parameters specifying the target</param>
        /// <returns>List of cards from the specified target</returns>
        protected virtual List<BaseCard> GetCardsFromActionActorParams(ActionActorParams actorParams)
        {
            var cards = new List<BaseCard>();
            
            if (DealEngine.Instance?.stateMachineComponent == null) return cards;

            try
            {
                var cardHolders = DealEngine.Instance.stateMachineComponent.GetActorDeck(actorParams);
                foreach (var holder in cardHolders)
                {
                    if (holder != null)
                    {
                        // Get all visible cards from the holder
                        if (holder is BaseDeck deck && deck.DebugVisibleCardPool != null)
                        {
                            cards.AddRange(deck.DebugVisibleCardPool);
                        }
                        else if (holder.CardPickBuffer != null)
                        {
                            cards.AddRange(holder.CardPickBuffer);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                DealLogger.LogError(LogCategory.Card, $"Error getting cards from ActionActorParams: {e.Message}");
            }
            
            return cards;
        }

        /// <summary>
        /// Handle card selection in modifier trait selection mode
        /// </summary>
        /// <param name="selectedCard">The card that was selected</param>
        /// <returns>True if the selection was handled, false otherwise</returns>
        public virtual bool HandleModifierTraitCardSelection(BaseCard selectedCard)
        {
            if (!_modifierTraitSelectionMode.IsActive) return false;

            // If card is in available list, attempt selection
            if (_modifierTraitSelectionMode.AvailableCards.Contains(selectedCard))
            {
                return _modifierTraitSelectionMode.TrySelectCard(selectedCard);
            }

            // Clicking the source card or any unrelated card cancels the selection mode
            // Requirement: cancelling keeps the source card picked; we just consume the click.
            CancelModifierTraitSelection();
            return true; // Consume the click so default selection on this card doesn't occur
        }

        /// <summary>
        /// Cancel the current modifier trait selection
        /// </summary>
        public virtual void CancelModifierTraitSelection()
        {
            _modifierTraitSelectionMode.CancelSelection();
        }

        /// <summary>
        /// Called when selection mode changes
        /// </summary>
        /// <param name="isActive">True if selection mode is active</param>
        protected virtual void OnSelectionModeChanged(bool isActive)
        {
            if (isActive)
            {
                // Get the cards that should be highlighted (only available cards for selection)
                var availableCards = _modifierTraitSelectionMode.AvailableCards;
                var payload = new BasePayload()
                {
                    eventKey = "SelectiveCardHighlight",
                    data = new SelectiveHighlightData
                    {
                        isActive = true,
                        targetCards = availableCards
                    }
                };
                NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
            }
            else
            {
                // Turn off highlighting for all cards
                var payload = new BasePayload()
                {
                    eventKey = "SelectiveCardHighlight",
                    data = new SelectiveHighlightData
                    {
                        isActive = false,
                        targetCards = new List<BaseCard>()
                    }
                };
                NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
            }
        }

        /// <summary>
        /// Called when modifier trait selection is completed
        /// </summary>
        /// <param name="selectedCards">The cards that were selected</param>
        protected virtual void OnModifierTraitSelectionCompleted(List<BaseCard> selectedCards)
        {
            // Removed cancellation flag clear; rely on IsPicked state only.

            if (_modifierTraitSelectionMode.ActiveModifierTrait != null && _modifierTraitSelectionMode.SourceCard != null)
            {
                // 付費版 Slot 2「擴大影響範圍」:把相鄰、本來就能選的牌一起加進目標(沒有標記時原樣)。
                List<BaseCard> targets = selectedCards;
                SpreadTargets(ref targets);

                // Apply the modifier trait effects to the selected cards
                _modifierTraitSelectionMode.ActiveModifierTrait.ApplyEffects(_modifierTraitSelectionMode.SourceCard, targets);
                
                // Let the card remain selected
                // Optionally refresh the owner to ensure UI is in correct state
                _modifierTraitSelectionMode.SourceCard.Owner.OnRefreshData();
            }
        }

        /// <summary>Paid edition: widens the picked targets to the neighbours an affix allows.</summary>
        partial void SpreadTargets(ref List<BaseCard> targets);

        /// <summary>
        /// Called when modifier trait selection is cancelled.
        /// Gameplay-v2 strict targeting: the transmute is all-or-nothing — the player
        /// either picks a valid target or the source card goes BACK TO UNSELECTED.
        /// (The card was picked on selection-mode entry for visual feedback; a cancel
        /// must revert that, or the card gets played without using its ability.)
        /// </summary>
        protected virtual void OnModifierTraitSelectionCancelled()
        {
            var sourceCard = _modifierTraitSelectionMode.SourceCard;
            if (sourceCard != null)
            {
                if (sourceCard.IsPicked)
                {
                    // Toggles through Owner.OnCardSelected so the pick buffer stays consistent.
                    sourceCard.PerformDefaultSelection();
                }
                // A cancelled transmute also forgets any recorded exclusive choice so the
                // next click re-offers the transmute/bonus decision.
                CardTrait.ModifierChoiceRegistry.ClearChoice(sourceCard);
                sourceCard.Owner?.OnRefreshData();
            }
        }
    }
}
