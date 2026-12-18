using Mustaverse.DEAL.Blocks;
using System.Linq;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.UI;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/UI/Show Dialog", fileName = "ShowDialogAction")]
    [DealBlock(DealBlockIntent.PlayerChoice,
        "Opens a dialog for the chosen players (confirm, single choice, slider, dropdown or timed) and stores the answer on the player.",
        "對指定玩家開啟對話框（確認、單選、滑桿、下拉或限時），並把回答存在玩家身上。",
        Notes = "Pair it with WaitEventCondition using the callback name; set it to Every Chosen Player when several players answer.",
        NotesZh = "搭配 WaitEventCondition 使用，名稱填回呼名稱；要等多位玩家都回答時，把它設成「每位指定玩家」。")]
    public class ShowDialogAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams targetActorParams;
        [SerializeField] private DialogType dialogType;
        [SerializeField] private string dialogKey;
        [SerializeField] private string callbackActionName;
        [SerializeField] private string[] displayText;
        [SerializeField]
        private DialogPropertyArray dialogPropertiesArray;

        public override void Execute(DealFSM smc)
        {
            var targetIds = smc.GetActorIds(targetActorParams);
            // trigger dialog lock if local player is in the targetIds
            if (targetIds.Contains(DealEngine.Instance.LocalAvatarId))
            {
                smc.WaitDialogLock = true;
            }
            var payload = new BasePayload()
            {
                eventKey = "OpenDialog",
                data = new PopDialogData()
                {
                    TargetIds = targetIds,
                    DialogType = dialogType,
                    DialogKey = dialogKey,
                    CallbackEventKey = "PropertyChange",
                    CallbackActionName = callbackActionName,
                    DisplayText = displayText,
                    DialogProperties = dialogPropertiesArray.props.ToArray()
                }
            };
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
        }
    }
}