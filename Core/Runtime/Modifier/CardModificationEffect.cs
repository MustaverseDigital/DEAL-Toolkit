using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Poker;
using UnityEngine;
using Mustaverse.DEAL.Modifier;

namespace Mustaverse.DEAL.Poker.Modifier
{
    /// <summary>
    /// Unified ModifierEffect that can perform different types of card modifications
    /// Similar to PokerTable's CardModificationSelectionMode but as a ModifierEffect
    /// </summary>
    [CreateAssetMenu(fileName = "CardModificationEffect", menuName = "DEAL/Modifier/Effect/Card Modification")]
    public class CardModificationEffect : ModifierEffect
    {
        [Header("Modification Settings")]
        [SerializeField] private CardModificationType modificationType = CardModificationType.Suit;
        [SerializeField] private GlobalEnum.PokerSuit targetSuit = GlobalEnum.PokerSuit.Heart;
        [SerializeField] private int numberModification = 1;
        [SerializeField] private bool wrapAroundNumbers = true;
        [SerializeField] private bool showChangeLog = true;
        
        [Header("Conditional Suit Change")]
        [SerializeField] private bool useConditionalSuit = false;
        [SerializeField] private GlobalEnum.PokerSuit sourceSuit = GlobalEnum.PokerSuit.Heart;
        
        protected override void ApplyOnCard(BaseCard source, BaseCard target)
        {
            if (target == null || target.CardSO == null) return;
            
            var table = FindPokerTable();
            if (table == null)
            {
                DealLogger.LogWarning(LogCategory.Card, $"CardModificationEffect: No PokerTable found to apply modification");
                return;
            }
            
            switch (modificationType)
            {
                case CardModificationType.Suit:
                    ApplySuitChange(source, target, table);
                    break;
                    
                case CardModificationType.AddNumber:
                    ApplyNumberChange(source, target, table, numberModification);
                    break;
                    
                case CardModificationType.MinusNumber:
                    ApplyNumberChange(source, target, table, -numberModification);
                    break;
            }
        }
        
        protected override void ApplyOnHolder(BaseCard source, CardHolder target)
        {
            if (target == null) return;
            
            var cardsInHolder = GetCardsInHolder(target);
            foreach (var card in cardsInHolder)
            {
                ApplyOnCard(source, card);
            }
        }
        
        private void ApplySuitChange(BaseCard source, BaseCard target, PokerTable table)
        {
            // 保存原始花色（在改變之前）
            var originalSuit = target.CardSO.Suit();
            
            // 如果啟用條件判斷，檢查目標卡牌的花色是否匹配源花色
            if (useConditionalSuit)
            {
                if (originalSuit != sourceSuit)
                {
                    // 花色不匹配，不執行改變
                    if (showChangeLog)
                    {
                        DealLogger.Log(LogCategory.Card, $"{source?.name ?? "Unknown"}: 目標卡牌 {target?.name ?? "Unknown"} 的花色是 {originalSuit}，不符合條件花色 {sourceSuit}，跳過改變");
                    }
                    return;
                }
            }
            
            // 執行花色改變
            table.ChangeSuit(target, targetSuit);
            
            if (showChangeLog)
            {
                string conditionInfo = useConditionalSuit ? $" (條件：{sourceSuit} → {targetSuit})" : "";
                DealLogger.Log(LogCategory.Card, $"{source?.name ?? "Unknown"} changed {target?.name ?? "Unknown"} suit from {originalSuit} to {targetSuit}{conditionInfo}");
            }
        }
        
        private void ApplyNumberChange(BaseCard source, BaseCard target, PokerTable table, int modification)
        {
            int currentNumber = target.CardSO.Number();
            int newNumber = CalculateNewNumber(currentNumber, modification);
            
            table.ChangeNumber(target, newNumber);
            
            if (showChangeLog)
            {
                string operation = modification > 0 ? "increased" : "decreased";
                DealLogger.Log(LogCategory.Card, $"{source?.name ?? "Unknown"} {operation} {target?.name ?? "Unknown"} number from {currentNumber} to {newNumber}");
            }
        }
        
        private int CalculateNewNumber(int currentNumber, int modification)
        {
            int newNumber = currentNumber + modification;
            
            if (wrapAroundNumbers)
            {
                // Handle wraparound logic like PokerTable does
                if (modification > 0)
                {
                    // Adding: wrap from 13 to 1 (matches PokerTable: currentAdd == 13 ? 1 : currentAdd + 1)
                    while (newNumber > 13)
                    {
                        newNumber = newNumber - 13;
                    }
                }
                else
                {
                    // Subtracting: wrap from 1 to 13 (matches PokerTable: currentMinus == 1 ? 13 : currentMinus - 1)
                    while (newNumber < 1)
                    {
                        newNumber = newNumber + 13;
                    }
                }
            }
            else
            {
                // Clamp without wraparound
                newNumber = Mathf.Clamp(newNumber, 1, 13);
            }
            
            return newNumber;
        }
        
        private static PokerTable _cachedPokerTable;

        private PokerTable FindPokerTable()
        {
            if (_cachedPokerTable != null) return _cachedPokerTable;

            _cachedPokerTable = Object.FindObjectOfType<PokerTable>();
            if (_cachedPokerTable == null)
            {
                var baseTable = Object.FindObjectOfType<BaseTable>();
                _cachedPokerTable = baseTable as PokerTable;
            }
            return _cachedPokerTable;
        }
        
        private System.Collections.Generic.IEnumerable<BaseCard> GetCardsInHolder(CardHolder holder)
        {
            if (holder is BaseDeck deck)
            {
                return deck.PickCards(new CardChoice
                {
                    count = 0,
                    isRevealedToPicker = false,
                    rule = CardChoiceRule.All
                });
            }
            return new System.Collections.Generic.List<BaseCard>();
        }
        
        // Public methods for runtime configuration
        public void SetModificationType(CardModificationType type) => modificationType = type;
        public void SetTargetSuit(GlobalEnum.PokerSuit suit) => targetSuit = suit;
        public void SetSourceSuit(GlobalEnum.PokerSuit suit) => sourceSuit = suit;
        public void SetUseConditionalSuit(bool use) => useConditionalSuit = use;
        public void SetNumberModification(int amount) => numberModification = amount;
        public void SetWrapAround(bool wrap) => wrapAroundNumbers = wrap;
    }
    
    /// <summary>
    /// Card modification types matching PokerTable's implementation
    /// </summary>
    public enum CardModificationType
    {
        Suit,       // 修改花色
        AddNumber,  // 加點數
        MinusNumber // 減點數
    }
}
