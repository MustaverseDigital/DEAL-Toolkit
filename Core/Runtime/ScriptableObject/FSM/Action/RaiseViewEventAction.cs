using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Event/Raise View Event", fileName = "RaiseViewEventAction")]
    [DealBlock(DealBlockIntent.Presentation,
        "Tells the screen to play the named cue, such as an animation or effect; the rules do not change.",
        "通知畫面播放指定名稱的表現（動畫或特效），不影響規則。")]
    public class RaiseViewEventAction : ScriptableAction
    {
        [SerializeField] private string eventName = "";

        public override void Execute(DealFSM smc)
        {
            var payload = new BasePayload()
            {
                eventKey = eventName,
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }
    }
}