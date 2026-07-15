using System;

namespace Mustaverse.DEAL.Event
{
    [Serializable]
    public class BasePayload
    {
        // Name of event
        public string eventKey;
        // Event sender
        public int senderViewId;
        // Event receivers
        public int[] receiverViewIds;
        // Event timestamp
        public long timestamp;
        // Additional Data
        public GlobalEnum.PropertyType dataType;
        public object data;
        public string _json_data; //TODO: auto create this field from JsonConverter

        public BasePayload()
        {
            senderViewId = DealEngine.Instance.LocalAvatarId;
            timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
    }
}