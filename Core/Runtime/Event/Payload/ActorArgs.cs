using System;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Event
{
    //Temporary storage
    [Serializable]
    public class ActorArgs
    {
        public ActionActor actor;
        public int actorParams;
        public int secondParams;
    }
}