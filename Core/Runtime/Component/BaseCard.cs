using System;
using Mustaverse.DEAL.Poker;
using System.Collections.Generic;
using Mustaverse.DEAL.Card;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.UI;
using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Base class for all cards in the game.
    /// Internally uses CardModel for data management while maintaining backward compatibility.
    /// </summary>
    public class BaseCard : MonoBehaviour
    {
        #region MVC Components (Optional)
        
        /// <summary>
        /// The underlying data model. Created automatically if not assigned.
        /// </summary>
        [SerializeField] protected CardModel _model;
        public CardModel Model => _model ??= new CardModel();
        
        /// <summary>
        /// Optional slot reference for MVC-based layout systems
        /// </summary>
        public CardSlot Slot { get; set; }
        
        #endregion

        #region Legacy Properties (Backward Compatible)
        
        public CardSO.CardEvent OnCardEvent;
        
        /// <summary>
        /// CardSO data - now backed by CardModel
        /// </summary>
        public CardSO CardSO
        {
            get => Model.CardData;
            set => SetCardSOInternal(value);
        }
        
        /// <summary>
        /// Current owner - now backed by CardModel
        /// </summary>
        public CardHolder Owner
        {
            get => Model.Owner;
            protected set => Model.SetOwner(value, Model.SlotIndex);
        }
        
        public BaseTile InitialOwner
        {
            get => Model.InitialOwner;
            protected set { } // Set via Model.Initialize
        }
        
        /// <summary>
        /// Whether card is picked/selected - now backed by CardModel
        /// </summary>
        public bool IsPicked
        {
            get => Model.IsPicked;
            private set => Model.SetPicked(value);
        }
        
        public bool IsDragHead { get; private set; } = false;
        public CardHolder Destination { get; private set; }

        protected Transform MemParent;
        protected int MemSiblingIndex;
        public bool IsDragging { get; protected set; } = false;

        #endregion

        #region Dynamic Data

        private bool _scoreActivate = false;
        private int _scoreChoice = -1;

        public Tuple<NumberModifyType, int> Score => Model.Score;

        #endregion

        #region Dynamic Traits

        /// <summary>
        /// Traits - now backed by CardModel.
        /// Use CardModel.Traits directly to manage traits.
        /// </summary>
        [Obsolete("Setting Traits directly is deprecated. Use CardModel.Traits instead. This setter will be removed in a future version.")]
        public List<Trait> Traits
        {
            get => Model.Traits;
            set => Debug.LogError("[DEAL] Cannot set Traits directly on BaseCard. Use CardModel.Traits to manage traits.");
        }

        #endregion

        #region Unity Lifecycle

        protected virtual void Awake()
        {
            // Ensure model exists
            _model ??= new CardModel();
        }

        void Start()
        {
            initCard();
        }

        protected virtual void OnEnable()
        {
            SubscribeToModelEvents();
        }

        protected virtual void OnDisable()
        {
            UnsubscribeFromModelEvents();
        }

        #endregion

        #region Model Event Subscriptions

        protected virtual void SubscribeToModelEvents()
        {
            if (_model == null) return;
            _model.OnSelectionChanged += OnModelSelectionChanged;
            _model.OnOwnerChanged += OnModelOwnerChanged;
            _model.OnDataChanged += OnModelDataChanged;
        }

        protected virtual void UnsubscribeFromModelEvents()
        {
            if (_model == null) return;
            _model.OnSelectionChanged -= OnModelSelectionChanged;
            _model.OnOwnerChanged -= OnModelOwnerChanged;
            _model.OnDataChanged -= OnModelDataChanged;
        }

        /// <summary>
        /// Called when selection/picked state changes via Model. Override for custom behavior.
        /// </summary>
        protected virtual void OnModelSelectionChanged(bool isSelected)
        {
            // A game's card subclass can override to sync visual state
        }

        /// <summary>
        /// Called by the table when this card's click-to-target ability has just been applied to its
        /// targets (for example after it changed another card's suit or number). The base card does
        /// nothing; a game overrides it to consume the card, grey it out, play feedback, and so on.
        /// </summary>
        public virtual void MarkAsUsed()
        {
        }

        /// <summary>
        /// Called when owner changes via Model. Override for custom behavior.
        /// </summary>
        protected virtual void OnModelOwnerChanged(CardHolder oldOwner, CardHolder newOwner)
        {
            // Subclasses can override for ownership change handling
        }

        /// <summary>
        /// Called when card data changes via Model. Override for custom behavior.
        /// </summary>
        protected virtual void OnModelDataChanged()
        {
            // Trigger visual refresh
            initCard();
        }

        #endregion

        #region Initialization

        private void SetCardSOInternal(CardSO value)
        {
            if (value == null) return;
            
            // Update event handlers
            if (Model.CardData != null)
            {
                OnCardEvent -= Model.CardData.OnCardEvent;
            }
            
            Model.UpdateCardData(value);
            OnCardEvent += value.OnCardEvent;
        }

        public virtual void SetCardData(CardSO data, BaseTile initialOwner)
        {
            // Initialize the model with data
            Model.Initialize(data, initialOwner);
            
            // Set up event handler
            OnCardEvent += data.OnCardEvent;
            
            // Set initial owner
            Model.SetOwner(initialOwner, 0);
            
            initCard();
        }

        /// <summary>
        /// Initialize the card with the data from the set CardSO
        /// </summary>
        public virtual void initCard() { }

        /// <summary>
        /// Reset special data of the card to its default values
        /// </summary>
        public void ResetCardData()
        {
            Model.SetPicked(false);
            Destination = null;
            // Round reset also ends any pending exclusive-effect choice.
            ModifierChoiceRegistry.ClearChoice(this);

            // Traits are now managed by CardModel, reinitialize them
            // (CardSO traits first, then this battle's rolled affixes).
            Model.RebuildTraits();

            _scoreActivate = true;
            _scoreChoice = 0;

            UpdateScore();
        }

        #endregion

        #region Selection

        public virtual void ToggleSelect()
        {
            if (Destination != null) return;
            
            // Check if any Trait is ModifierTrait with ApplyOnClick type
            if (HandleApplyOnClickModifierTraits())
            {
                // Trait handling took over, don't proceed with default behavior
                return;
            }
            
            // Check if we're in modifier trait selection mode and handle it
            var baseTableForSelection = DealEngine.Instance.Table;
            if (baseTableForSelection != null && baseTableForSelection.HandleModifierTraitCardSelection(this))
            {
                // Card selection was handled by modifier trait selection mode
                return;
            }
            
            // Default behavior
            PerformDefaultSelection();
        }

        /// <summary>
        /// Handle ApplyOnClick modifier traits for this card
        /// </summary>
        /// <returns>True if trait handling took over, false otherwise</returns>
        protected virtual bool HandleApplyOnClickModifierTraits()
        {
            // If card already picked and no selection mode active, allow default behavior (toggle off) and don't start modifier trait selection.
            var baseTable = DealEngine.Instance.Table;
            if (IsPicked && (baseTable == null || !baseTable.IsModifierTraitSelectionActive))
            {
                return false; // let default selection toggle unpick
            }

            foreach (var trait in Traits)
            {
                if (trait is ModifierTrait modifierTrait && modifierTrait.Type == ModifierType.ApplyOnClick)
                {
                    baseTable = DealEngine.Instance.Table;

                    // Gameplay-v2 dual-effect cards: an exclusive-group ApplyOnClick trait needs
                    // the player's transmute-or-bonus decision BEFORE targeting starts. Route the
                    // first click to the game-layer popup; its callback records the choice and
                    // re-drives selection. Skipped when a choice already exists this play.
                    if (!string.IsNullOrEmpty(modifierTrait.ExclusiveChoiceGroup)
                        && ModifierChoiceRegistry.GetChoice(this, modifierTrait.ExclusiveChoiceGroup) == null
                        && BaseTable.ExclusiveChoiceHandler != null
                        && baseTable != null && !baseTable.IsModifierTraitSelectionActive)
                    {
                        BaseTable.ExclusiveChoiceHandler.Invoke(this, modifierTrait);
                        return true; // click consumed by the choice popup
                    }

                    // With a recorded choice, only the chosen alternative may act on click;
                    // a bonus-chosen card falls through to plain pick/unpick.
                    if (!ModifierChoiceRegistry.ShouldApply(this, modifierTrait))
                    {
                        continue;
                    }

                    if (baseTable != null)
                    {
                        bool wasInSelectionMode = baseTable.IsModifierTraitSelectionActive;
                        var shouldSelect = baseTable.HandleApplyOnClickModifierTrait(this, modifierTrait);
                        if (!shouldSelect)
                        {
                            if (wasInSelectionMode && IsPicked)
                            {
                                PerformDefaultSelection();
                            }
                            return true; // handled by table
                        }
                    }
                    else
                    {
                        DealLogger.LogWarning(LogCategory.Card, "BaseTable not found for ApplyOnClick modifier trait handling");
                    }

                    if (IsPicked)
                    {
                        return false; // allow default toggle
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Perform the default card selection behavior
        /// </summary>
        public virtual void PerformDefaultSelection()
        {
            var picked = Owner.OnCardSelected(this);
            Model.SetPicked(picked);
            // Deselecting ends this "play" — forget the exclusive-effect choice so the
            // next click re-offers the transmute/bonus decision (per-play semantics).
            if (!picked)
            {
                ModifierChoiceRegistry.ClearChoice(this);
            }
            Owner.OnRefreshData();
        }

        #endregion

        #region Ownership

        /// <summary>
        /// RPC method to lock the ownership of the card to the specified deck
        /// </summary>
        public void TryLockOwnership(ActorArgs args)
        {
            if (Owner != null)
            {
                // failed to acquire ownership of this card
                DealLogger.LogError(LogCategory.Card, "Failed to acquire ownership of this card");
            }

            var actor = args.actor;
            var index = args.actorParams;
            var secondIndex = args.secondParams;
            var deck = DealEngine.Instance.StateMachineComponent.GetActorDeck(actor, new int[] { index }, secondIndex);
            LockOwnership(deck[0]);

            if (actor == ActionActor.SystemDeck)
            {
                NetworkEventSystem.TransferOwnershipToMaster(this.gameObject);
            }
            else
            {
                NetworkEventSystem.TransferOwnership(this.gameObject, deck[0].avatar);
            }
            Owner.OnCardClaimed(this);
        }

        protected void LockOwnership(CardHolder deck)
        {
            Model.SetOwner(deck, transform.GetSiblingIndex());
            transform.SetParent(deck.transform);
        }

        /// <summary>
        /// RPC method to release the ownership of the card
        /// </summary>
        public void ReleaseOwnership()
        {
            if (Owner != null)
            {
                Owner.OnCardCleared(this);
            }
            Model.SetOwner(null, -1);
        }

        /// <summary>
        /// RPC method to sync the card data
        /// </summary>
        public void SyncCardData(CardSOJsonData data)
        {
            DealLogger.Log(LogCategory.Card, $"SyncCardData: {data}");
            if (data == null)
                return;
            var initialOwner = DealEngine.Instance.StateMachineComponent.GetTileById(data.SourceUniqueId);
            var cardSO = initialOwner.FindCardSO(data);
            
            Model.Initialize(cardSO, initialOwner);
            OnCardEvent += cardSO.OnCardEvent;
            initCard();
        }

        /// <summary>
        /// Clears the card's data by resetting its associated scriptable object and event handlers.
        /// </summary>
        public void ClearCardData()
        {
            if (Model.CardData != null)
            {
                OnCardEvent -= Model.CardData.OnCardEvent;
            }
            Model.UpdateCardData(null);
            OnCardEvent = null;
            initCard();
        }

        /// <summary>
        /// Replaces the card's data with HiddenCardSO to hide it from unauthorized players.
        /// Unlike ClearCardData(), this sets a valid placeholder so the card remains functional
        /// (e.g., can be visually rendered as a card-back) without exposing real suit/number data.
        /// </summary>
        public void HideCardData()
        {
            if (Model.CardData != null)
            {
                OnCardEvent -= Model.CardData.OnCardEvent;
            }
            Model.UpdateCardData(HiddenCardSO.Instance);
            OnCardEvent = null;
            initCard();
        }

        /// <summary>
        /// Whether this card's data is currently hidden (replaced with HiddenCardSO).
        /// </summary>
        public bool IsHidden => HiddenCardSO.IsHidden(Model.CardData);

        /// <summary>
        /// Whether this screen should draw the card's back: its data is hidden from this device, or the
        /// pile it lies in is a hand this screen does not show (see <see cref="CardHolder.ShowsFaceOnThisScreen"/>).
        /// </summary>
        public bool IsFaceDown => IsHidden || (Owner != null && !Owner.ShowsFaceOnThisScreen);

        /// <summary> Redraw the face or the back, without touching the card's play state. Views override it. </summary>
        public virtual void RefreshFace() { }

        /// <summary>
        /// 改變牌的數據（可改變花色、數字等屬性）
        /// </summary>
        public void ChangeCardDataSO(CardSO newCardSO)
        {
            if (Model.CardData == null)
            {
                DealLogger.LogError(LogCategory.Card, "Cannot change card data - current CardSO is null");
                return;
            }

            if (newCardSO == null)
            {
                DealLogger.LogError(LogCategory.Card, "Cannot change card data - new CardSO is null");
                return;
            }

            DealLogger.Log(LogCategory.Card, $"Changing card data from {Model.CardData.Suit()}{Model.CardData.Number()} to {newCardSO.Suit()}{newCardSO.Number()}");

            // Update via model (triggers OnDataChanged)
            OnCardEvent -= Model.CardData.OnCardEvent;
            Model.UpdateCardData(newCardSO);
            OnCardEvent += newCardSO.OnCardEvent;
            
            ResetCardData();
            ClearHighlightEffect();
            
            DealLogger.Log(LogCategory.Card, $"Card data changed successfully to {newCardSO.Suit()}{newCardSO.Number()}");
        }

        /// <summary>
        /// 清除高亮效果（虛擬方法，子類可以重寫）
        /// </summary>
        protected virtual void ClearHighlightEffect()
        {
            // Override in subclasses
        }

        #endregion

        #region Score

        /// <summary>
        /// Update the score of the card
        /// </summary>
        public void UpdateScore()
        {
            Model.UpdateScore();
            
            // Handle special score choices
            if (Model.CardData != null && Model.CardData.IsSpecialCard && _scoreChoice >= 0 && _scoreActivate && Model.CardData.HasSpecial("Score"))
            {
                var scoreList = Model.CardData.SpecialCardDict["Score"].Split(',');
                if (_scoreChoice < scoreList.Length)
                {
                    // Score is handled by model, but we can extend here if needed
                }
            }
        }

        /// <summary>
        /// Parse the score string to get the score type and value
        /// </summary>
        public Tuple<NumberModifyType, int> ParseScore(string scoreString)
        {
            var typeChar = scoreString[0];
            var score = int.Parse(scoreString[1..]);
            var type = typeChar switch
            {
                '+' => NumberModifyType.Add,
                '-' => NumberModifyType.Minus,
                '*' => NumberModifyType.Multiply,
                '/' => NumberModifyType.Divide,
                '=' => NumberModifyType.Set,
                _ => NumberModifyType.Add
            };
            return new Tuple<NumberModifyType, int>(type, score);
        }

        /// <summary>
        /// Calculate the total score after adding this card
        /// </summary>
        public void AddToScore(ref int originalScore)
        {
            if (Score == null) return;
            var (type, score) = Score;
            switch (type)
            {
                case NumberModifyType.Minus:
                    originalScore -= score;
                    break;
                case NumberModifyType.Multiply:
                    originalScore *= score;
                    break;
                case NumberModifyType.Divide:
                    originalScore /= score;
                    break;
                case NumberModifyType.Set:
                    originalScore = score;
                    break;
                default:
                case NumberModifyType.Add:
                    originalScore += score;
                    break;
            }
        }

        #endregion

        #region Preview & Visual

        public void TogglePreviewCard(bool b)
        {
            // Debug.Log("TogglePreviewCard: " + b);
        }

        /// <summary>
        /// Show the preview of selecting this card
        /// </summary>
        public void ShowSelectPreview()
        {
            DealLogger.Log(LogCategory.Card, $"Select card {Model.CardData?.Suit()}{Model.CardData?.Number()}");
        }

        #endregion

        #region Transform Management

        public bool IsMoving = false;

        public void SaveTransform()
        {
            MemParent = transform.parent;
            MemSiblingIndex = transform.GetSiblingIndex();
        }

        public void RestoreTransform()
        {
            transform.SetParent(MemParent);
            transform.SetSiblingIndex(MemSiblingIndex);
            Owner?.OnRefreshData();
        }

        public virtual void FollowPointer(Vector3 pointerPosition, int slot = 0)
        {
            var distance = Vector3.Distance(pointerPosition, transform.position);
            if (distance < 0.1f)
            {
                return;
            }
            var newDistBySlot = slot * 10 / distance;
            transform.position = Vector3.Lerp(transform.position, pointerPosition, newDistBySlot);
        }

        #endregion

        #region Drag Head & Destination

        public void SetAsDragHead()
        {
            IsDragHead = true;
        }

        public void UnsetDragHead()
        {
            IsDragHead = false;
        }

        public void SetDestination(CardHolder newOwner)
        {
            if (!Owner.CardPickBuffer.Contains(this))
            {
                Owner.CardPickBuffer.Add(this);
            }
            Model.SetPicked(false);
            Destination = newOwner;
        }

        public void UnsetDestination()
        {
            Model.SetPicked(true);
            Destination = null;
        }

        #endregion

        #region Input Callbacks

        public virtual void OnHoverEnter()
        {
            TogglePreviewCard(true);
        }

        public virtual void OnHoverExit()
        {
            TogglePreviewCard(false);
        }

        public void OnBeginSelect()
        {
            if (!OnBeginSelectCheck())
            {
                return;
            }
            OnBeginSelectMethod();
        }

        protected virtual bool OnBeginSelectCheck()
        {
            return true;
        }

        protected virtual void OnBeginSelectMethod()
        {
            IsDragging = true;
            SaveTransform();
        }

        public void OnEndSelect()
        {
            if (!OnEndSelectCheck())
            {
                return;
            }
            OnEndSelectMethod();
        }

        protected virtual bool OnEndSelectCheck()
        {
            return IsDragging;
        }

        protected virtual void OnEndSelectMethod()
        {
            IsDragging = false;
        }

        public void OnSelect()
        {
            if (!OnSelectCheck())
            {
                return;
            }
            OnSelectMethod();
        }

        protected virtual bool OnSelectCheck()
        {
            return DealEngine.Instance.LocalAvatar == Owner?.CardPickExecutor;
        }

        protected virtual void OnSelectMethod()
        {
            if (!IsDragging && Owner.VerifyCardSelection(this))
            {
                ToggleSelect();
            }
            Owner.CheckSelection();
        }

        #endregion
    }
}
