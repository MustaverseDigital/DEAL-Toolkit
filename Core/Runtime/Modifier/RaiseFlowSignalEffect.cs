using System.Collections.Generic;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// Lets a card start a piece of the game flow: when the card's trait fires, a named signal goes
    /// out, and a transition that waits for that name takes the flow into the extra steps
    /// ("the next player draws two", "skip", "reverse").
    ///
    /// The signal is sent once per trait resolution, whatever the trait's targets are, and only by the
    /// client whose turn it is, so a networked table receives one signal, not one per client.
    /// </summary>
    [CreateAssetMenu(fileName = "RaiseFlowSignalEffect", menuName = "DEAL/Modifier/Effect/Raise Flow Signal")]
    [DealBlock(DealBlockIntent.TurnAndFlow,
        "When the card's effect happens, sends a named flow signal, with an optional number, so the game flow can branch into extra steps such as making the next player draw.",
        "卡片效果發動時送出一個指定名稱的流程訊號（可帶一個數字），讓流程分岔去做額外的步驟，例如讓下一位玩家抽牌。",
        Notes = "Pair it with WaitEventCondition using the same name on the transition out of the state that resolves the card: its true branch runs the extra steps. The number is stored under the signal's name on the sending player's pile.",
        NotesZh = "搭配同名的 WaitEventCondition，放在結算這張牌的狀態離開時的轉換上：成立的那一邊去做額外的步驟。數字會以訊號名稱存在送出訊號的玩家牌堆上。")]
    public partial class RaiseFlowSignalEffect : ModifierEffect
    {
        [Tooltip("Name of the signal. A WaitEventCondition with the same name reacts to it.")]
        [SerializeField] private string signalName = "";
        [Tooltip("A number that travels with the signal, e.g. how many cards the next player draws.")]
        [SerializeField] private int value;

        public override string Describe() =>
            DealText.Pick($"send flow signal \"{signalName}\" ({value})",
                          $"送出流程訊號「{signalName}」（{value}）");

        public override void Apply(BaseCard source, IEnumerable<BaseCard> applyTargets, CardHolder applyTargetHolder)
        {
            if (string.IsNullOrEmpty(signalName))
            {
                DealLogger.LogError(LogCategory.Card, $"RaiseFlowSignalEffect '{name}': the signal name is empty.");
                return;
            }

            var fsm = ModifierEvaluationScope.Fsm != null
                ? ModifierEvaluationScope.Fsm
                : DealEngine.Instance != null ? DealEngine.Instance.StateMachineComponent : null;
            if (fsm != null && fsm.CurrentAvatar != null && !fsm.CurrentAvatar.IsMine) return;

            NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, new StateEventPayload
            {
                eventKey = signalName,
                additionalEventValue = value
            });
        }

    }
}
