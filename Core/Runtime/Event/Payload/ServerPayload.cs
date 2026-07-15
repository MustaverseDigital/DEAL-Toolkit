using System;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Event
{
    [Serializable]
    public class ServerPayload : BasePayload
    {
        public object responseData;
        public string _responseData;
    }
}