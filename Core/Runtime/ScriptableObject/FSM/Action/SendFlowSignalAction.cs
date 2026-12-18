using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Event;
using UnityEngine;
using UnityEngine.Serialization;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// Sends a named flow signal, optionally with a piece of text. Replaces the former Update State Event and
    /// Request Server actions (the latter never reached a server).
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Event/Send Flow Signal", fileName = "SendFlowSignalAction")]
    [DealBlock(DealBlockIntent.TurnAndFlow,
        "Sends a named flow signal, with optional text, that a WaitEventCondition of the same name or a built-in handler picks up.",
        "送出一個指定名稱的流程訊號（可附一段文字），由同名的 WaitEventCondition 或內建處理接收。",
        Notes = "Pair it with WaitEventCondition using the same name. RaiseFlowSignalEffect sends the same signal from a card.",
        NotesZh = "搭配同名的 WaitEventCondition 使用。要從卡片送出同樣的訊號請用 RaiseFlowSignalEffect。")]
    public class SendFlowSignalAction : ScriptableAction
    {
        [SerializeField] private string eventName = "";
        [Tooltip("Optional text sent along with the signal.")]
        [FormerlySerializedAs("response")]
        [SerializeField] private string text = "";

        public override void Execute(DealFSM smc)
        {
            var payload = new StateEventPayload { eventKey = eventName };
            // Left unset when there is no text, as the signal was before text could be attached
            if (!string.IsNullOrEmpty(text)) payload.data = text;
            NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, payload);
        }
    }
}
