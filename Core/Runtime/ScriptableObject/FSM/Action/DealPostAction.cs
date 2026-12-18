using System;
using System.Collections.Generic;
using System.Linq;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary> Which way a <see cref="DealPostAction"/> moves the chosen cards. </summary>
    public enum CardMoveMode
    {
        /// <summary> From the subject's pile to the target pile (dealing, playing, discarding). </summary>
        GiveToTarget = 0,
        /// <summary> From the target pile to the subject's pile (drawing). </summary>
        TakeFromTarget = 1,
        /// <summary> From the subject's pile to several piles, a set number each. </summary>
        SplitAmongTargets = 2,
    }

    [Serializable]
    public class DealToDestTarget
    {
        public ActionActorParams targetActorParams;
        public int count;
    }

    /// <summary>
    /// Moves the cards chosen by <see cref="DealPreAction"/>. Replaces the former Draw Post (now Take From
    /// Target) and Deal To Dest Post (now Split Among Targets) actions.
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Deck/Deal Post", fileName = "DealPostAction")]
    [DealBlock(DealBlockIntent.DealAndDraw,
        "Moves the cards chosen by DealPreAction: from the giver's pile to a receiving pile (hand, board, discard), the other way round for a draw, or split among several piles.",
        "把 DealPreAction 選好的牌移走：從給牌方移到一個接收牌堆（手牌、桌面、棄牌堆），抽牌時方向相反，也可以一次分給多個牌堆。",
        Notes = "Second half of a pair: DealPreAction asks for the pick, this moves the cards. Give and Take tell the screen to animate each card; Split sends no per-card cue.",
        NotesZh = "成對使用的後半：DealPreAction 負責挑牌，這個負責移牌。「給出去」和「拿過來」會通知畫面播放每張牌的動畫；「分給多個」不會逐張通知。")]
    public class DealPostAction : ScriptableAction
    {
        [Tooltip("Give To Target: subject's pile → target pile. Take From Target: target pile → subject's pile (a draw). Split Among Targets: subject's pile → the piles in Targets.")]
        [SerializeField] private CardMoveMode mode = CardMoveMode.GiveToTarget;
        [SerializeField] private ActionActorParams subjectActorParams;
        [Tooltip("Give / Take only: the other pile.")]
        [SerializeField] private ActionActorParams targetActorParams;
        [Tooltip("Give / Take only: name of the cue the screen gets for each card.")]
        [SerializeField] private string ActionType = "Send";
        [Tooltip("Split Among Targets only: each receiving pile and how many cards it gets.")]
        [SerializeField] private DealToDestTarget[] targets;

        public override void Execute(DealFSM smc)
        {
            var actorAvatar = smc.GetActorAvatar(subjectActorParams);
            var actorDeck = smc.GetActorDeck(subjectActorParams)[0];

            if (mode == CardMoveMode.SplitAmongTargets)
            {
                var newOwnerList = (targets ?? Array.Empty<DealToDestTarget>())
                    .Select(target => (smc.GetActorDeck(target.targetActorParams)[0], target.count)).ToList();
                smc.ExecuteMultiCardTransfer(actorAvatar, actorDeck, newOwnerList);
                return;
            }

            var otherDeck = smc.GetActorDeck(targetActorParams)[0];
            // The pick lives on the pile the cards leave
            var from = mode == CardMoveMode.TakeFromTarget ? otherDeck : actorDeck;
            var to = mode == CardMoveMode.TakeFromTarget ? actorDeck : otherDeck;

            // Copy the pick before the transfer empties it
            var cardsToTransfer = new List<BaseCard>(from.CardPickBuffer);

            smc.ExecuteCardTransfer(actorAvatar, from, to);

            foreach (var card in cardsToTransfer)
            {
                var payload = new BasePayload
                {
                    eventKey = "Card",
                    data = new CardActionData(card, to, ActionType)
                };
                NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
            }
        }
    }
}
