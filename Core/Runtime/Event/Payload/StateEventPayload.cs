using System;

namespace Mustaverse.DEAL.Event
{
    [Serializable]
    public class StateEventPayload : BasePayload
    {
        public int additionalEventValue = -1;
    }
}