using UnityEngine;

namespace Mustaverse.DEAL.FSM
{
    public abstract class ScriptableAction : ScriptableObject
    {
        public abstract void Execute(DealFSM smc);
    }
}