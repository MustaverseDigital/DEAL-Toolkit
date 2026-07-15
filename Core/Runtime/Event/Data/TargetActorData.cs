using System;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Event
{
    [Serializable]
    public class TargetActorData
    {
        public ActionActorParams actor;
        public int actorSeatIndex;
    }
}