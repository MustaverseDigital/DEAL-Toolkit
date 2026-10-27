using UnityEngine;
using UnityEngine.UI;
using Mustaverse.DEAL.Event;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// 卡牌花色變更功能示例
    /// 展示如何使用 ViewManager 的卡牌變更功能
    /// </summary>
    public class CardSOChangeExample : MonoBehaviour
    {
        [Header("UI Buttons - All Cards")]
        [SerializeField] private Button heartButton;
        [SerializeField] private Button spadeButton;
        [SerializeField] private Button diamondButton;
        [SerializeField] private Button clubButton;

        [Header("UI Elements - Specific Card Selection")]
        [SerializeField] private Button specificHeartButton;
        [SerializeField] private Button specificSpadeButton;
        [SerializeField] private Button specificDiamondButton;
        [SerializeField] private Button specificClubButton;
        [SerializeField] private Button addNumberButton;
        [SerializeField] private Button minusNumberButton;
        [SerializeField] private Button cancelSelectionButton;

        private void Start()
        {
            InitializeButtonEvents();
        }

        private void OnDestroy()
        {
            CleanupButtonEvents();
        }

        /// <summary>
        /// 初始化按鈕事件綁定
        /// </summary>
        private void InitializeButtonEvents()
        {
            // Bind all cards button events
            if (heartButton != null)
                heartButton.onClick.AddListener(() => BroadcastChangeAllCardsSuit(GlobalEnum.PokerSuit.Heart));

            if (spadeButton != null)
                spadeButton.onClick.AddListener(() => BroadcastChangeAllCardsSuit(GlobalEnum.PokerSuit.Spade));

            if (diamondButton != null)
                diamondButton.onClick.AddListener(() => BroadcastChangeAllCardsSuit(GlobalEnum.PokerSuit.Diamond));

            if (clubButton != null)
                clubButton.onClick.AddListener(() => BroadcastChangeAllCardsSuit(GlobalEnum.PokerSuit.Club));

            // Bind specific card selection mode button events
            if (specificHeartButton != null)
                specificHeartButton.onClick.AddListener(() => BroadcastEnterSuitSelectionMode(GlobalEnum.PokerSuit.Heart));

            if (specificSpadeButton != null)
                specificSpadeButton.onClick.AddListener(() => BroadcastEnterSuitSelectionMode(GlobalEnum.PokerSuit.Spade));

            if (specificDiamondButton != null)
                specificDiamondButton.onClick.AddListener(() => BroadcastEnterSuitSelectionMode(GlobalEnum.PokerSuit.Diamond));

            if (specificClubButton != null)
                specificClubButton.onClick.AddListener(() => BroadcastEnterSuitSelectionMode(GlobalEnum.PokerSuit.Club));

            // Bind cancel selection button
            if (cancelSelectionButton != null)
                cancelSelectionButton.onClick.AddListener(BroadcastExitSuitSelectionMode);

            if (addNumberButton != null)
                addNumberButton.onClick.AddListener(() => BroadcastEnterAddNumberSelectionMode());
            if (minusNumberButton != null)
                minusNumberButton.onClick.AddListener(() => BroadcastEnterMinusNumberSelectionMode());
        }

        /// <summary>
        /// 清理按鈕事件綁定
        /// </summary>
        private void CleanupButtonEvents()
        {
            // Clean up all cards button events
            if (heartButton != null)
                heartButton.onClick.RemoveAllListeners();

            if (spadeButton != null)
                spadeButton.onClick.RemoveAllListeners();

            if (diamondButton != null)
                diamondButton.onClick.RemoveAllListeners();

            if (clubButton != null)
                clubButton.onClick.RemoveAllListeners();

            // Clean up specific card button events
            if (specificHeartButton != null)
                specificHeartButton.onClick.RemoveAllListeners();

            if (specificSpadeButton != null)
                specificSpadeButton.onClick.RemoveAllListeners();

            if (specificDiamondButton != null)
                specificDiamondButton.onClick.RemoveAllListeners();

            if (specificClubButton != null)
                specificClubButton.onClick.RemoveAllListeners();

            // Clean up cancel selection button events
            if (cancelSelectionButton != null)
                cancelSelectionButton.onClick.RemoveAllListeners();
        }

        /// <summary>
        /// 廣播換牌事件給所有牌或指定牌
        /// </summary>
        /// <param name="newSuit">新的花色</param>
        /// <param name="targetCardIds">目標牌的ID，如果為null則改變所有牌</param>
        private void BroadcastCardSOChangeEvent(GlobalEnum.PokerSuit newSuit, int[] targetCardIds = null)
        {
            var payload = new BasePayload()
            {
                eventKey = "ChangeCardSO",
                data = new CardSOChangeData()
                {
                    newSuit = newSuit,
                    targetCardIds = targetCardIds
                }
            };

            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }

        private void BroadcastEnterSuitSelectionMode(GlobalEnum.PokerSuit suit)
        {
            var payload = new BasePayload()
            {
                eventKey = "EnterSuitSelectionMode",
                data = suit
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }

        private void BroadcastEnterAddNumberSelectionMode()
        {
            var payload = new BasePayload()
            {
                eventKey = "EnterAddNumberSelectionMode",
                data = null
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }

        private void BroadcastEnterMinusNumberSelectionMode()
        {
            var payload = new BasePayload()
            {
                eventKey = "EnterMinusNumberSelectionMode",
                data = null
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }

        private void BroadcastChangeAllCardsSuit(GlobalEnum.PokerSuit suit)
        {
            var payload = new BasePayload()
            {
                eventKey = "ChangeAllCardsSuit",
                data = suit
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }

        private void BroadcastExitSuitSelectionMode()
        {
            var payload = new BasePayload()
            {
                eventKey = "ExitSuitSelectionMode",
                data = null
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }
    }
}