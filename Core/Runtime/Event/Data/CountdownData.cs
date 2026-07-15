using System;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Event
{
    [Serializable]
    public class CountdownData
    {
        public float maxTime;
        public float duration;
        public string callbackEventKey;
    }
}