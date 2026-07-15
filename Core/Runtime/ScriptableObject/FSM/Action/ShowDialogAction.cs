using System.Linq;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.UI;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/UI/Show Dialog", fileName = "ShowDialogAction")]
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