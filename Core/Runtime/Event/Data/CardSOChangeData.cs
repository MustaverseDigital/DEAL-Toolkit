using System;
using UnityEngine;

namespace Mustaverse.DEAL
{
    [Serializable]
    public class CardSOChangeData
    {
        public GlobalEnum.PokerSuit newSuit;
        public int[] targetCardIds; // 可選，如果為 null 則改變所有牌
        public GameObject targetCardObject; // 目標卡牌對象
        public bool isSelectionMode; // 是否為選擇模式
    }
} 