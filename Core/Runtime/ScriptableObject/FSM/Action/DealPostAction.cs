using UnityEngine;
using Mustaverse.DEAL.Event;
using System.Collections.Generic;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Deal Post", fileName = "DealPostAction")]

    public class DealPostAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private ActionActorParams targetActorParams;
        [SerializeField] private string ActionType = "Send";

        public override void Execute(DealFSM smc)
        {
            var actorAvatar = smc.GetActorAvatar(subjectActorParams);
            var actorDeck = smc.GetActorDeck(subjectActorParams)[0];
            var targetDeck = smc.GetActorDeck(targetActorParams)[0];
            
            // 獲取即將轉移的卡牌（在執行轉移前）
            var cardsToTransfer = new List<BaseCard>(actorDeck.CardPickBuffer);
            
            // 執行卡牌轉移
            smc.ExecuteCardTransfer(actorAvatar, actorDeck, targetDeck);
            
            // 為每張轉移的卡牌廣播視圖事件
            foreach (var card in cardsToTransfer)
            {
                var payload = new BasePayload
                {
                    eventKey = "Card",
                    data = new CardActionData(card, targetDeck, ActionType)
                };
                NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
            }
        }
    }
}