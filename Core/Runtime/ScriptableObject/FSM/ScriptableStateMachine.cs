using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.FSM
{
    [CreateAssetMenu(menuName = "DEAL/FSM/State Machine", fileName = "StateMachine")]
    public class ScriptableStateMachine : ScriptableObject
    {
        [SerializeField] private List<StateTransition> transitions;

        public ScriptableState InitialState => transitions.Count > 0 ? transitions[0].OriginState : null;

        public ScriptableState CheckTransitions(DealFSM smc, ScriptableState currentState)
        {
            foreach (var transition in transitions)
            {
                if (transition.OriginState != currentState) continue;
                // Test locking transition whenever there's existing locks (tweens etc.)
                if (HasExistingLocks()) return null;
                if (transition.Conditions == null || transition.Conditions.Length == 0)
                {
                    return HasExistingLocks() ? transition.FalseState : transition.TrueState;
                }

                if (HasExistingLocks() || transition.Conditions.Any(condition => condition != null && !condition.Verify(smc)))
                    return transition.FalseState;
                else
                    return transition.TrueState;
            }
            return null;
        }
        
        private bool HasExistingLocks()
        {
            return TweenHelper.Instance.CheckRunning();
        }
    }
}