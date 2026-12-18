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

        public ScriptableState CheckTransitions(DealFSM smc, ScriptableState currentState) =>
            CheckTransitions(smc, currentState, out _);

        /// <summary>
        /// The same check, also telling which transition and which condition decided it — read from the one
        /// evaluation the check makes; no condition is asked twice.
        /// </summary>
        public ScriptableState CheckTransitions(DealFSM smc, ScriptableState currentState, out DealNotices.Transition decision)
        {
            decision = default;
            var index = -1;
            foreach (var transition in transitions)
            {
                index++;
                if (transition.OriginState != currentState) continue;
                ReportMissingCondition(smc, transition, index);
                // Test locking transition whenever there's existing locks (tweens, transition holds etc.)
                if (HasExistingLocks(smc)) return null;
                if (transition.Conditions == null || transition.Conditions.Length == 0)
                {
                    var locked = HasExistingLocks(smc);
                    var next = locked ? transition.FalseState : transition.TrueState;
                    decision = new DealNotices.Transition(smc, currentState, next, !locked, null, -1, index);
                    return next;
                }

                if (HasExistingLocks(smc))
                {
                    decision = new DealNotices.Transition(smc, currentState, transition.FalseState, false, null, -1, index);
                    return transition.FalseState;
                }
                // The first condition not met decides, and the ones after it are not asked (as Any() did).
                for (var c = 0; c < transition.Conditions.Length; c++)
                {
                    var condition = transition.Conditions[c];
                    if (condition != null && !condition.Verify(smc))
                    {
                        decision = new DealNotices.Transition(smc, currentState, transition.FalseState, false, condition, c, index);
                        return transition.FalseState;
                    }
                }
                decision = new DealNotices.Transition(smc, currentState, transition.TrueState, true, null, -1, index);
                return transition.TrueState;
            }
            return null;
        }

        /// <summary> Transitions already reported, per running flow, so each is reported once and not every frame. </summary>
        [System.NonSerialized] private HashSet<(int flow, int transition)> _reportedMissing;

        /// <summary>
        /// A condition slot that is empty, or points at an asset that was deleted, is skipped by the check
        /// above: the transition does not wait for it. That is kept (existing flows may depend on it), but it
        /// is reported, because it is almost always a mistake. An empty condition list is not a mistake and
        /// is not reported.
        /// </summary>
        private void ReportMissingCondition(DealFSM smc, StateTransition transition, int index)
        {
            if (transition.Conditions == null) return;
            for (var c = 0; c < transition.Conditions.Length; c++)
            {
                if (transition.Conditions[c] != null) continue;
                _reportedMissing ??= new HashSet<(int, int)>();
                if (!_reportedMissing.Add((smc != null ? smc.GetInstanceID() : 0, index))) return;
                var state = transition.OriginState != null ? transition.OriginState.name : "(none)";
                DealLogger.LogError(LogCategory.FSM,
                    $"Flow \"{name}\": a condition on the way out of state \"{state}\" is missing (transition {index}, condition slot {c}). " +
                    "Its asset was deleted or never set. The transition skips it and does not wait for it; set the condition or remove the empty slot.",
                    this);
                return;
            }
        }

        private bool HasExistingLocks(DealFSM smc)
        {
            return TweenHelper.Instance.CheckRunning() || (smc != null && smc.IsHoldingTransitions);
        }
    }
}