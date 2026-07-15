using UnityEngine;

namespace Mustaverse.DEAL.FSM
{
    public abstract class ScriptableCondition : ScriptableObject
    {
        public abstract bool Verify(DealFSM smc);
    }
}