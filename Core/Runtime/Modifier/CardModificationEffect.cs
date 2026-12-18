using Mustaverse.DEAL.Blocks;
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
    [DealBlock(DealBlockIntent.CardChange,
        "Changes the targeted cards: sets their suit, or raises or lowers their number, optionally wrapping around the range.",
        "改變目標牌：設定花色，或把點數加減，可選擇超過範圍時循環。")]
    public partial class CardModificationEffect : ModifierEffect
    {
        public override string Describe()
        {
            if (modificationType == CardModificationType.Suit)
                return useConditionalSuit
                    ? DealText.Pick($"change {sourceSuit} cards to {targetSuit}", $"把 {sourceSuit} 的牌改成 {targetSuit}")
                    : DealText.Pick($"change the suit to {targetSuit}", $"把花色改成 {targetSuit}");
            string sign = modificationType == CardModificationType.MinusNumber ? "-" : "+";
            return DealText.Pick($"number {sign}{numberModification}", $"點數 {sign}{numberModification}");
        }

        [Header("Modification Settings")]
        [SerializeField] private CardModificationType modificationType = CardModificationType.Suit;
        [SerializeField] private GlobalEnum.PokerSuit targetSuit = GlobalEnum.PokerSuit.Heart;
        [SerializeField] private int numberModification = 1;
        [SerializeField] private bool wrapAroundNumbers = true;
        [SerializeField] private bool showChangeLog = true;
        
        [Header("Conditional Suit Change")]
        [SerializeField] private bool useConditionalSuit = false;
        [SerializeField] private GlobalEnum.PokerSuit sourceSuit = GlobalEnum.PokerSuit.Heart;

        public CardModificationType ModificationType => modificationType;
        public GlobalEnum.PokerSuit TargetSuit => targetSuit;
        public int NumberModification => numberModification;

        public override bool CanTargetCard(BaseCard target)
        {
            if (!base.CanTargetCard(target)) return false;
            int number = target.CardSO.Number();
            // 牌面範圍跟著桌面設定走(遊戲用 1–9,一般撲克 1–13);沒有桌面時退回撲克預設。
            var table = FindPokerTable();
            int maxNumber = table != null ? table.MaxCardNumber : PokerTable.DefaultMaxCardNumber;
            if (number < 1 || number > maxNumber) return false;
            if (modificationType == CardModificationType.Suit)
            {
                var suit = target.CardSO.Suit();
                return suit != targetSuit && (!useConditionalSuit || suit == sourceSuit);
            }
            int delta = modificationType == CardModificationType.MinusNumber ? -numberModification : numberModification;
            return PokerTable.GetModifiedNumber(number, delta, maxNumber, wrapAroundNumbers) != number;
        }
        
        protected override void ApplyOnCard(BaseCard source, BaseCard target)
        {
            if (!CanTargetCard(target)) return;
            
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
            table.ChangeSuit(target, targetSuit, source);
            
            if (showChangeLog)
            {
                string conditionInfo = useConditionalSuit ? $" (條件：{sourceSuit} → {targetSuit})" : "";
                DealLogger.Log(LogCategory.Card, $"{source?.name ?? "Unknown"} changed {target?.name ?? "Unknown"} suit from {originalSuit} to {targetSuit}{conditionInfo}");
            }
        }
        
        private void ApplyNumberChange(BaseCard source, BaseCard target, PokerTable table, int modification)
        {
            int currentNumber = target.CardSO.Number();
            int newNumber = table.GetModifiedNumber(currentNumber, modification, wrapAroundNumbers);
            
            table.ChangeNumber(target, newNumber, source);
            
            if (showChangeLog)
            {
                string operation = modification > 0 ? "increased" : "decreased";
                DealLogger.Log(LogCategory.Card, $"{source?.name ?? "Unknown"} {operation} {target?.name ?? "Unknown"} number from {currentNumber} to {newNumber}");
            }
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
