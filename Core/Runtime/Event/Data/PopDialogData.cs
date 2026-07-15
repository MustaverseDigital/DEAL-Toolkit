using System;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.UI;
using UnityEngine;

namespace Mustaverse.DEAL.Event
{
    [Serializable]
    public class PopDialogData
    {
        public int[] TargetIds;
        public DialogType DialogType;
        public string DialogKey;
        public string CallbackEventKey;
        public string CallbackActionName;
        public int CallbackActionTargetId = -1;
        public string[] DisplayText;
        [SerializeReference]
        public DialogProperty[] DialogProperties;
        public string _json_DialogProperties;
    }
}