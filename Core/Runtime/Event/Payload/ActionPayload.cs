using System;

namespace Mustaverse.DEAL.Event
{
    /// <summary>
    /// Action Payload
    /// </summary>
    [Serializable]
    public class ActionPayload : BasePayload
    {
        /// <summary>
        /// the name of the action, which should be same as the name of the method on the target
        /// </summary>
        public string actionName;
        /// <summary>
        /// the target of the action
        /// </summary>
        public int actionTargetId;
    }
}