using System;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Notices the engine gives while a game runs, for tools that watch a game (a log, a timeline, a
    /// check) without the engine knowing them. They only tell: nothing changes how the game runs, and
    /// with nobody listening each notice costs one null check.
    ///
    /// A listener must not change the game from inside a notice. An exception a listener throws is
    /// the listener's own problem: catch it there.
    /// </summary>
    public static class DealNotices
    {
        /// <summary> Which of a state's lists a step belongs to. Update steps run every frame and give no notice. </summary>
        public enum StepList
        {
            Entry,
            Exit,
        }

        /// <summary> One step of a state has just run. </summary>
        public readonly struct Step
        {
            /// <summary> The flow the state belongs to. Null when a state was run without one (tests). </summary>
            public readonly DealFSM Flow;
            public readonly ScriptableState State;
            public readonly ScriptableAction Action;
            public readonly StepList List;
            /// <summary> Position of the step in its list, from 0. </summary>
            public readonly int Index;

            public Step(DealFSM flow, ScriptableState state, ScriptableAction action, StepList list, int index)
            {
                Flow = flow;
                State = state;
                Action = action;
                List = list;
                Index = index;
            }
        }

        /// <summary> The flow is about to leave <see cref="From"/> for <see cref="To"/>. </summary>
        public readonly struct Transition
        {
            public readonly DealFSM Flow;
            public readonly ScriptableState From;
            public readonly ScriptableState To;
            /// <summary> True when every condition was met and the flow took the transition's true side. </summary>
            public readonly bool TookTrueSide;
            /// <summary> The first condition that was not met, or null when all were met (or there were none). </summary>
            public readonly ScriptableCondition DecidingCondition;
            /// <summary> Position of <see cref="DecidingCondition"/> in the transition's list, or -1. </summary>
            public readonly int DecidingConditionIndex;
            /// <summary> Position of the transition in the state machine's list. </summary>
            public readonly int TransitionIndex;

            public Transition(DealFSM flow, ScriptableState from, ScriptableState to, bool tookTrueSide,
                ScriptableCondition decidingCondition, int decidingConditionIndex, int transitionIndex)
            {
                Flow = flow;
                From = from;
                To = to;
                TookTrueSide = tookTrueSide;
                DecidingCondition = decidingCondition;
                DecidingConditionIndex = decidingConditionIndex;
                TransitionIndex = transitionIndex;
            }
        }

        /// <summary> A flow has chosen its first state and is about to run that state's entry steps. </summary>
        public static event Action<DealFSM> FlowStarted;

        /// <summary> A flow was stopped, or destroyed while it was running. </summary>
        public static event Action<DealFSM> FlowStopped;

        /// <summary> After a state ran one of its entry or exit steps. </summary>
        public static event Action<Step> StepRun;

        /// <summary> Raised only when the flow actually leaves a state, before the state's exit steps run. </summary>
        public static event Action<Transition> TransitionTaken;

        /// <summary>
        /// Every event this device receives through <see cref="NetworkEventSystem"/> (after the check that it
        /// is meant for this device), before any listener handles it: the type, the payload and the text it
        /// arrived as. Player inputs (selections, dialog answers, picks) all arrive this way.
        /// </summary>
        public static event Action<EventType, BasePayload, string> EventReceived;

        internal static void RaiseFlowStarted(DealFSM flow) => FlowStarted?.Invoke(flow);

        internal static void RaiseFlowStopped(DealFSM flow) => FlowStopped?.Invoke(flow);

        internal static void RaiseStep(DealFSM flow, ScriptableState state, ScriptableAction action, StepList list, int index)
        {
            var listeners = StepRun;
            if (listeners != null) listeners(new Step(flow, state, action, list, index));
        }

        internal static void RaiseTransition(in Transition transition) => TransitionTaken?.Invoke(transition);

        internal static void RaiseEventReceived(EventType type, BasePayload payload, string data) =>
            EventReceived?.Invoke(type, payload, data);
    }
}
