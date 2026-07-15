using System;
using Mustaverse.DEAL.Poker;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Card
{
    /// <summary>
    /// Pure data model for a card. Contains all state and data without visual dependencies.
    /// </summary>
    [Serializable]
    public class CardModel
    {
        #region Core Data
        
        [SerializeField] private CardSO _cardData;
        public CardSO CardData => _cardData;
        
        public BaseTile InitialOwner { get; private set; }
        public List<Trait> Traits { get; private set; } = new List<Trait>();
        
        #endregion

        #region State
        
        private CardHolder _owner;
        public CardHolder Owner
        {
            get => _owner;
            private set
            {
                if (_owner == value) return;
                var oldOwner = _owner;
                _owner = value;
                OnOwnerChanged?.Invoke(oldOwner, _owner);
            }
        }
        
        private int _slotIndex;
        public int SlotIndex
        {
            get => _slotIndex;
            private set
            {
                if (_slotIndex == value) return;
                var oldIndex = _slotIndex;
                _slotIndex = value;
                OnSlotIndexChanged?.Invoke(oldIndex, _slotIndex);
            }
        }
        
        private bool _isPicked;
        /// <summary>
        /// Whether the card is selected/picked (for card selection mechanics).
        /// Note: "Picked" and "Selected" are used interchangeably - this is the single source of truth.
        /// </summary>
        public bool IsPicked
        {
            get => _isPicked;
            private set
            {
                if (_isPicked == value) return;
                _isPicked = value;
                OnSelectionChanged?.Invoke(_isPicked);
            }
        }
        
        /// <summary>
        /// Alias for IsPicked for semantic clarity in contexts where "selected" is more intuitive.
        /// </summary>
        public bool IsSelected => IsPicked;
        
        #endregion

        #region Events
        
        /// <summary>
        /// Fired when ownership changes. Parameters: (oldOwner, newOwner)
        /// </summary>
        public event Action<CardHolder, CardHolder> OnOwnerChanged;
        
        /// <summary>
        /// Fired when slot index changes. Parameters: (oldIndex, newIndex)
        /// </summary>
        public event Action<int, int> OnSlotIndexChanged;
        
        /// <summary>
        /// Fired when selection/picked state changes. Parameter: isSelected
        /// Note: This fires when IsPicked changes (IsPicked and IsSelected are the same state).
        /// </summary>
        public event Action<bool> OnSelectionChanged;
        
        /// <summary>
        /// Fired when card data (CardSO) changes
        /// </summary>
        public event Action OnDataChanged;
        
        #endregion

        #region Initialization
        
        public CardModel() { }
        
        public CardModel(CardSO cardData, BaseTile initialOwner)
        {
            Initialize(cardData, initialOwner);
        }
        
        public void Initialize(CardSO cardData, BaseTile initialOwner)
        {
            _cardData = cardData;
            InitialOwner = initialOwner;
            ResetTraits();
        }
        
        private void ResetTraits()
        {
            Traits.Clear();
            if (_cardData?.Traits?.props == null) return;
            
            foreach (var trait in _cardData.Traits.props)
            {
                Traits.Add((Trait)trait.traitInfo.BaseValue);
            }
        }
        
        #endregion

        #region State Management
        
        /// <summary>
        /// Set the owner and slot index. This is called during ownership transfer.
        /// </summary>
        public void SetOwner(CardHolder newOwner, int slotIndex)
        {
            Owner = newOwner;
            SlotIndex = slotIndex;
        }
        
        /// <summary>
        /// Update slot index within the same owner (reordering)
        /// </summary>
        public void SetSlotIndex(int newIndex)
        {
            SlotIndex = newIndex;
        }
        
        /// <summary>
        /// Set selection/picked state. Alias for SetPicked for semantic clarity.
        /// </summary>
        public void SetSelected(bool selected)
        {
            SetPicked(selected);
        }
        
        /// <summary>
        /// Set picked/selection state (for card picking mechanics)
        /// </summary>
        public void SetPicked(bool picked)
        {
            IsPicked = picked;
        }
        
        /// <summary>
        /// Update the card's data (used for card transformation effects).
        /// Passing null clears the card data and traits (used for hiding cards from opponents).
        /// </summary>
        public void UpdateCardData(CardSO newData)
        {
            _cardData = newData;

            if (newData != null)
            {
                ResetTraits();
            }
            else
            {
                Traits.Clear();
            }

            OnDataChanged?.Invoke();
        }
        
        /// <summary>
        /// Clear all event subscriptions (call when card is being destroyed/pooled)
        /// </summary>
        public void ClearEventSubscriptions()
        {
            OnOwnerChanged = null;
            OnSlotIndexChanged = null;
            OnSelectionChanged = null;
            OnDataChanged = null;
        }
        
        #endregion

        #region Score Calculation
        
        private Tuple<NumberModifyType, int> _score;
        public Tuple<NumberModifyType, int> Score => _score;
        
        public void UpdateScore()
        {
            if (_cardData == null)
            {
                _score = new Tuple<NumberModifyType, int>(NumberModifyType.Add, 0);
                return;
            }
            
            if (!_cardData.IsSpecialCard)
            {
                var pokerScore = ((_cardData.Number() + 11) % 13) * 4 + (int)_cardData.Suit();
                _score = new Tuple<NumberModifyType, int>(NumberModifyType.Add, pokerScore);
                return;
            }
            
            if (_cardData.HasSpecial("Score"))
            {
                _score = ParseScore(_cardData.SpecialCardDict["Score"]);
                return;
            }
            
            _score = new Tuple<NumberModifyType, int>(NumberModifyType.Add, 0);
        }
        
        /// <summary>
        /// Parse a score string to get the score type and value
        /// </summary>
        private Tuple<NumberModifyType, int> ParseScore(string scoreString)
        {
            if (string.IsNullOrEmpty(scoreString))
                return new Tuple<NumberModifyType, int>(NumberModifyType.Add, 0);
                
            var typeChar = scoreString[0];
            if (!int.TryParse(scoreString[1..], out var score))
                return new Tuple<NumberModifyType, int>(NumberModifyType.Add, 0);
                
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
        
        #endregion
    }
}

