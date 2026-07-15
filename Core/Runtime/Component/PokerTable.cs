using System;
using Mustaverse.DEAL.Poker;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Mustaverse.DEAL.Event;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// 選擇模式抽象基類
    /// </summary>
    public abstract class SelectionMode
    {
        public bool IsActive { get; protected set; } = false;
        public event Action<bool> OnSelectionModeChanged;

        public virtual void Enter()
        {
            IsActive = true;
            DealLogger.Log(LogCategory.UI, $"SelectionMode: Enter called, IsActive: {IsActive}");
            OnSelectionModeChanged?.Invoke(true);
        }

        public virtual void Exit()
        {
            IsActive = false;
            DealLogger.Log(LogCategory.UI, $"SelectionMode: Exit called, IsActive: {IsActive}");
            OnSelectionModeChanged?.Invoke(false);
        }

        public abstract void OnCardSelected(BaseCard selectedCard, PokerTable pokerTable);
    }

    /// <summary>
    /// 卡牌修改操作類型
    /// </summary>
    public enum CardModificationType
    {
        Suit,       // 修改花色
        AddNumber,  // 加點數
        MinusNumber // 減點數
    }

    /// <summary>
    /// 卡牌修改選擇模式（整合花色和點數修改）
    /// </summary>
    public class CardModificationSelectionMode : SelectionMode
    {
        private CardModificationType _modificationType = CardModificationType.Suit;
        private GlobalEnum.PokerSuit _pendingSuitChange = GlobalEnum.PokerSuit.Heart;

        public void Enter(CardModificationType modificationType, GlobalEnum.PokerSuit targetSuit = GlobalEnum.PokerSuit.Heart)
        {
            _modificationType = modificationType;
            _pendingSuitChange = targetSuit;
            base.Enter();
        }

        public override void Exit()
        {
            if (_modificationType == CardModificationType.Suit)
            {
                _pendingSuitChange = GlobalEnum.PokerSuit.Heart;
            }
            base.Exit();
        }

        public override void OnCardSelected(BaseCard selectedCard, PokerTable pokerTable)
        {
            if (!IsActive) return;

            switch (_modificationType)
            {
                case CardModificationType.Suit:
                    var cardId = NetworkEventSystem.GetUniqueId(selectedCard);
                    pokerTable.ChangeSpecificCardSuit(cardId, _pendingSuitChange);
                    break;

                case CardModificationType.AddNumber:
                    int currentAdd = selectedCard.CardSO.Number();
                    int newNumberAdd = currentAdd == 13 ? 1 : currentAdd + 1;
                    pokerTable.ChangeNumber(selectedCard, newNumberAdd);
                    break;

                case CardModificationType.MinusNumber:
                    int currentMinus = selectedCard.CardSO.Number();
                    int newNumberMinus = currentMinus == 1 ? 13 : currentMinus - 1;
                    pokerTable.ChangeNumber(selectedCard, newNumberMinus);
                    break;
            }
            Exit(); // 只 Exit，不呼叫 highlight 關閉
        }
    }

    /// <summary>
    /// 負責處理所有卡牌變更相關邏輯的管理器
    /// </summary>
    public class PokerTable : BaseTable, IEventListener
    {
        // 選擇模式管理
        private SelectionMode _currentSelectionMode;
        private readonly CardModificationSelectionMode _cardModificationMode = new CardModificationSelectionMode();
        
        // 追蹤當前觸發修改的原卡（用於標記為已使用）
        private BaseCard _currentSourceCard;
        
        // 追蹤當前已選取的ApplyOnClick修改器卡牌（用於互斥機制）
        private BaseCard _currentSelectedModifierCard;
        
        // 標記是否正在進行互斥取消（用於避免清除高亮效果）
        private bool _isPerformingExclusiveCancel = false;

        protected override void Awake()
        {
            base.Awake(); // Call BaseTable's Awake method
            DealLogger.Log(LogCategory.GameLogic, "PokerTable: Awake called");
            // 訂閱選擇模式的事件
            _cardModificationMode.OnSelectionModeChanged += (highlight) => BroadcastSelectionModeHighlight(highlight);
            DealLogger.Log(LogCategory.GameLogic, "PokerTable: Event subscriptions completed");
            // NetworkEventSystem.AttachListener(EventType.VIEW_EVENT, this); // 移到 Start
        }

        protected override void OnDestroy()
        {
            base.OnDestroy(); // Call BaseTable's OnDestroy method
            NetworkEventSystem.DetachListener(EventType.VIEW_EVENT, this);
        }

        private void Start()
        {
            NetworkEventSystem.AttachListener(EventType.VIEW_EVENT, this);
        }

        public void OnEvent(EventMsg e)
        {
            if (e.Type == EventType.VIEW_EVENT && e.Data is BasePayload payload)
            {
                switch (payload.eventKey)
                {
                    case "ChangeCardSO":
                        if (payload.data is CardSOChangeData data)
                        {
                            if (data.targetCardIds == null)
                            {
                                ChangeAllCardsSuit(data.newSuit);
                            }
                            else
                            {
                                foreach (var cardId in data.targetCardIds)
                                {
                                    ChangeSpecificCardSuit(cardId, data.newSuit);
                                }
                            }
                        }
                        break;
                    case "EnterSuitSelectionMode":
                        if (payload.data is GlobalEnum.PokerSuit suit)
                        {
                            EnterSuitSelectionMode(suit);
                        }
                        break;
                    case "EnterAddNumberSelectionMode":
                        EnterAddNumberSelectionMode();
                        break;
                    case "EnterMinusNumberSelectionMode":
                        EnterMinusNumberSelectionMode();
                        break;
                    case "ChangeAllCardsSuit":
                        if (payload.data is GlobalEnum.PokerSuit suitAll)
                        {
                            ChangeAllCardsSuit(suitAll);
                        }
                        break;
                    case "ExitSuitSelectionMode":
                        ExitSuitSelectionMode();
                        break;
                }
            }
        }

        // 屬性訪問器，保持向後兼容
        public bool IsInSuitSelectionMode => _cardModificationMode.IsActive && _currentSelectionMode == _cardModificationMode;
        public bool IsInAddNumberSelectionMode => _cardModificationMode.IsActive && _currentSelectionMode == _cardModificationMode;
        public bool IsInMinusNumberSelectionMode => _cardModificationMode.IsActive && _currentSelectionMode == _cardModificationMode;

        /// <summary>
        /// 重寫BaseTable的HandleApplyOnClickModifierTrait來追蹤原卡並實現互斥機制
        /// </summary>
        public override bool HandleApplyOnClickModifierTrait(BaseCard sourceCard, Mustaverse.DEAL.CardTrait.ModifierTrait modifierTrait)
        {
            // 檢查是否有其他ApplyOnClick修改器卡牌已被選取
            if (_currentSelectedModifierCard != null && _currentSelectedModifierCard != sourceCard)
            {
                // 取消選取上一張修改器卡牌
                CancelPreviousModifierCard();
            }
            
            // 設置當前原卡和選取的修改器卡牌
            _currentSourceCard = sourceCard;
            _currentSelectedModifierCard = sourceCard;
            
            // 調用基類方法來處理修改器trait
            return base.HandleApplyOnClickModifierTrait(sourceCard, modifierTrait);
        }

        /// <summary>
        /// 取消選取上一張ApplyOnClick修改器卡牌
        /// </summary>
        private void CancelPreviousModifierCard()
        {
            if (_currentSelectedModifierCard == null) return;
            
            DealLogger.Log(LogCategory.Card, $"Cancelling previous modifier card: {_currentSelectedModifierCard.name}");
            
            // 設置標記，告知即將進行互斥取消
            _isPerformingExclusiveCancel = true;
            
            // 強制取消選取上一張卡牌
            if (_currentSelectedModifierCard.IsPicked)
            {
                // _currentSelectedModifierCard.PerformDefaultSelection();
            }
            
            // 重置標記
            _isPerformingExclusiveCancel = false;
            
            _currentSelectedModifierCard = null;
        }

        /// <summary>
        /// 清除當前選取的修改器卡牌追蹤（由GemCard調用）
        /// </summary>
        private void ClearCurrentSelectedModifierCard(BaseCard card)
        {
            // 只有當指定的卡牌是當前選取的修改器卡牌時才清除
            if (_currentSelectedModifierCard == card)
            {
                DealLogger.Log(LogCategory.Card, $"Clearing current selected modifier card: {card?.name}");
                _currentSelectedModifierCard = null;
                _currentSourceCard = null;
            }
        }

        /// <summary>
        /// 檢查是否正在進行互斥取消（由GemCard調用）
        /// </summary>
        public bool IsPerformingExclusiveCancel()
        {
            return _isPerformingExclusiveCancel;
        }

        /// <summary>
        /// 進入花色選擇模式
        /// </summary>
        public void EnterSuitSelectionMode(GlobalEnum.PokerSuit targetSuit)
        {
            ExitAllSelectionModes();
            _currentSelectionMode = _cardModificationMode;
            _cardModificationMode.Enter(CardModificationType.Suit, targetSuit);
            // 進入選擇模式時，開啟 highlight
            BroadcastSelectionModeHighlight(true);
        }

        /// <summary>
        /// 退出花色選擇模式
        /// </summary>
        public void ExitSuitSelectionMode()
        {
            _cardModificationMode.Exit();
            _currentSelectionMode = null;
            // 離開選擇模式時，關閉 highlight
            BroadcastSelectionModeHighlight(false);
        }

        /// <summary>
        /// 進入加點數選擇模式
        /// </summary>
        public void EnterAddNumberSelectionMode()
        {
            ExitAllSelectionModes();
            _currentSelectionMode = _cardModificationMode;
            _cardModificationMode.Enter(CardModificationType.AddNumber);
            BroadcastSelectionModeHighlight(true);
        }

        /// <summary>
        /// 退出加點數選擇模式
        /// </summary>
        public void ExitAddNumberSelectionMode()
        {
            _cardModificationMode.Exit();
            _currentSelectionMode = null;
            BroadcastSelectionModeHighlight(false);
        }

        /// <summary>
        /// 進入減點數選擇模式
        /// </summary>
        public void EnterMinusNumberSelectionMode()
        {
            ExitAllSelectionModes();
            _currentSelectionMode = _cardModificationMode;
            _cardModificationMode.Enter(CardModificationType.MinusNumber);
            BroadcastSelectionModeHighlight(true);
        }

        /// <summary>
        /// 退出減點數選擇模式
        /// </summary>
        public void ExitMinusNumberSelectionMode()
        {
            _cardModificationMode.Exit();
            _currentSelectionMode = null;
            BroadcastSelectionModeHighlight(false);
        }

        /// <summary>
        /// 退出所有選擇模式
        /// </summary>
        private void ExitAllSelectionModes()
        {
            _cardModificationMode.Exit();
            _currentSelectionMode = null;
            _currentSourceCard = null; // 清除原卡追蹤
            _currentSelectedModifierCard = null; // 清除選取的修改器卡牌追蹤
            // 離開所有選擇模式時，關閉 highlight
            BroadcastSelectionModeHighlight(false);
        }

        /// <summary>
        /// Override the modifier trait card selection to also check for PokerTable specific selection modes
        /// </summary>
        /// <param name="selectedCard">The card that was selected</param>
        /// <returns>True if the selection was handled, false otherwise</returns>
        public override bool HandleModifierTraitCardSelection(BaseCard selectedCard)
        {
            // First check if BaseTable's modifier trait selection mode handles it
            if (base.HandleModifierTraitCardSelection(selectedCard))
            {
                return true;
            }

            // Then check PokerTable specific selection modes
            if (_currentSelectionMode != null && _currentSelectionMode.IsActive)
            {
                _currentSelectionMode.OnCardSelected(selectedCard, this);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 統一處理卡牌選擇
        /// </summary>
        public void OnCardSelected(BaseCard selectedCard)
        {
            // First try to handle with modifier trait selection
            if (HandleModifierTraitCardSelection(selectedCard))
            {
                return;
            }

            // Fall back to legacy selection mode handling
            _currentSelectionMode?.OnCardSelected(selectedCard, this);
        }

        // 向後兼容的方法
        public void OnCardSelectedForSuitChange(BaseCard selectedCard) => OnCardSelected(selectedCard);
        public void OnCardSelectedForAddNumber(BaseCard selectedCard) => OnCardSelected(selectedCard);
        public void OnCardSelectedForMinusNumber(BaseCard selectedCard) => OnCardSelected(selectedCard);

        /// <summary>
        /// 改變所有牌的花色
        /// </summary>
        public void ChangeAllCardsSuit(GlobalEnum.PokerSuit newSuit)
        {
            var allCards = GetAllCardsOnTable();
            foreach (var card in allCards)
            {
                ChangeSuit(card, newSuit);
            }
            // BroadcastCardSOChangeEvent(newSuit); // 移除事件廣播，交由外部處理
        }

        /// <summary>
        /// 改變指定卡牌的花色
        /// </summary>
        public void ChangeSpecificCardSuit(int cardId, GlobalEnum.PokerSuit newSuit)
        {
            var allCards = GetAllCardsOnTable();
            var card = allCards.FirstOrDefault(c => NetworkEventSystem.GetUniqueId(c) == cardId);
            if (card != null)
            {
                ChangeSuit(card, newSuit);
                // BroadcastCardSOChangeEvent(newSuit, new int[] { cardId }); // 移除事件廣播，交由外部處理
            }
        }

        /// <summary>
        /// 改變卡牌花色
        /// </summary>
        public void ChangeSuit(BaseCard card, GlobalEnum.PokerSuit newSuit)
        {
            if (card == null || card.CardSO == null) return;
            var newCardSO = FindCardSO(so => so.Number() == card.CardSO.Number() && so.Suit() == newSuit);
            ChangeCardDataSO(card, newCardSO);
            
            // 成功觸發ChangeCardSO事件後，標記原卡為已使用
            if (_currentSourceCard != null)
            {
                // 檢查是否有 MarkAsUsed 方法，如果有則調用
                var markAsUsedMethod = _currentSourceCard.GetType().GetMethod("MarkAsUsed");
                if (markAsUsedMethod != null)
                {
                    markAsUsedMethod.Invoke(_currentSourceCard, null);
                }
                _currentSourceCard = null; // 清除原卡追蹤
                _currentSelectedModifierCard = null; // 清除選取的修改器卡牌追蹤
            }
        }

        /// <summary>
        /// 改變卡牌點數
        /// </summary>
        public void ChangeNumber(BaseCard card, int newNumber)
        {
            if (card == null || card.CardSO == null) return;
            var newCardSO = FindCardSO(so => so.Suit() == card.CardSO.Suit() && so.Number() == newNumber);
            ChangeCardDataSO(card, newCardSO);
            
            // 成功觸發ChangeCardSO事件後，標記原卡為已使用
            if (_currentSourceCard != null)
            {
                // 檢查是否有 MarkAsUsed 方法，如果有則調用
                var markAsUsedMethod = _currentSourceCard.GetType().GetMethod("MarkAsUsed");
                if (markAsUsedMethod != null)
                {
                    markAsUsedMethod.Invoke(_currentSourceCard, null);
                }
                _currentSourceCard = null; // 清除原卡追蹤
                _currentSelectedModifierCard = null; // 清除選取的修改器卡牌追蹤
            }
        }

        private void BroadcastSelectionModeHighlight(bool highlight)
        {
            if (highlight)
            {
                // For PokerTable selection modes, we need to get cards from specific target decks
                // Check if there's an active FSM that specifies target decks
                var targetCards = GetCardsFromPickTargets();
                
                var payload = new BasePayload()
                {
                    eventKey = "SelectiveCardHighlight",
                    data = new SelectiveHighlightData
                    {
                        isActive = true,
                        targetCards = targetCards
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
        /// Get cards from currently active pick targets in the FSM
        /// </summary>
        /// <returns>List of cards that are currently available for picking</returns>
        private List<BaseCard> GetCardsFromPickTargets()
        {
            var targetCards = new List<BaseCard>();
            
            // Check if DealEngine is available and has an active state machine
            if (DealEngine.Instance?.stateMachineComponent == null)
            {
                // Fallback to all cards if no FSM is available
                return GetAllCardsOnTable();
            }

            try
            {
                // Try to get cards from current pick targets
                // This is a simplified approach - you may need to adjust based on your specific FSM structure
                var localAvatar = DealEngine.Instance.LocalAvatar;
                if (localAvatar != null)
                {
                    // Get cards that are currently available for picking by the local player
                    // This depends on your specific implementation of how pick targets are managed
                    var allCards = GetAllCardsOnTable();
                    foreach (var card in allCards)
                    {
                        // Check if this card is in a deck that allows picking
                        if (card.Owner != null && IsCardAvailableForPicking(card))
                        {
                            targetCards.Add(card);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                DealLogger.LogWarning(LogCategory.Card, $"Error getting cards from pick targets: {e.Message}");
                // Fallback to all cards if there's an error
                return GetAllCardsOnTable();
            }

            // If no specific pick targets found, fallback to all cards for PokerTable operations
            if (targetCards.Count == 0)
            {
                targetCards = GetAllCardsOnTable();
            }

            return targetCards;
        }

        /// <summary>
        /// Check if a card is available for picking based on current game state
        /// </summary>
        /// <param name="card">The card to check</param>
        /// <returns>True if the card can be picked</returns>
        private bool IsCardAvailableForPicking(BaseCard card)
        {
            // This is a placeholder implementation
            // You'll need to implement this based on your specific game logic
            // For example, check if the card's owner deck is set to allow card picking
            
            if (card.Owner == null) return false;
            
            // Check if the card's owner has CardPickChoice enabled
            if (card.Owner is CardHolder holder)
            {
                // You may need to access the CardPickChoice or similar property
                // This depends on your specific implementation
                return true; // Simplified for now
            }
            
            return true; // Default to allowing picking for PokerTable operations
        }
    }
}
