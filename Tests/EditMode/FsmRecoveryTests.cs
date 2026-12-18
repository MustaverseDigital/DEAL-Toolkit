using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Mustaverse.DEAL.FSM;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// FSM recovery seams: <see cref="TransitionHolds"/> (time-boxed transition holds on an injectable clock),
    /// <see cref="DealFSM.HoldTransitions"/> gating <see cref="ScriptableStateMachine.CheckTransitions"/>, and
    /// <see cref="DealFSM.RestartFSMAt"/> re-entering a chosen state with FSM-local runtime state reset.
    /// </summary>
    public class FsmRecoveryTests
    {
        private sealed class RecordAction : ScriptableAction
        {
            public readonly List<string> Log = new();
            public string Label;
            public override void Execute(DealFSM smc) => Log.Add(Label);
        }

        private readonly List<Object> _spawned = new();
        private INetworkAdapter _previousAdapter;

        [SetUp]
        public void SetUp()
        {
            _previousAdapter = NetworkEventSystem.NetworkAdapter;
            if (_previousAdapter == null) NetworkEventSystem.NetworkAdapter = new DefaultNetworkAdapter();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _spawned) if (o) Object.DestroyImmediate(o);
            _spawned.Clear();
            if (_previousAdapter != null) NetworkEventSystem.NetworkAdapter = _previousAdapter;
        }

        private T Spawn<T>(T o) where T : Object { _spawned.Add(o); return o; }

        private DealFSM NewFsm() => Spawn(new GameObject("DealFSM")).AddComponent<DealFSM>();

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);

        private static T GetField<T>(object target, string name) =>
            (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target);

        private ScriptableState NewState(string name, ScriptableAction entry = null, ScriptableAction exit = null)
        {
            var state = Spawn(ScriptableObject.CreateInstance<ScriptableState>());
            state.name = name;
            SetField(state, "entryActions", entry ? new[] { entry } : Array.Empty<ScriptableAction>());
            SetField(state, "exitActions", exit ? new[] { exit } : Array.Empty<ScriptableAction>());
            SetField(state, "updateActions", Array.Empty<ScriptableAction>());
            return state;
        }

        private RecordAction NewRecord(string label)
        {
            var action = Spawn(ScriptableObject.CreateInstance<RecordAction>());
            action.Label = label;
            return action;
        }

        // ── TransitionHolds ────────────────────────────────────────────────────────

        [Test]
        public void Holds_NonPositiveDurationIsIgnored()
        {
            var holds = new TransitionHolds();
            holds.Add(0f);
            holds.Add(-1f);
            holds.Add(float.NaN);
            Assert.IsFalse(holds.IsHolding);
        }

        [Test]
        public void Holds_StayOpenUntilTheirTimeHasElapsed()
        {
            var holds = new TransitionHolds();
            holds.Add(1f);
            holds.Tick(0.6f);
            Assert.IsTrue(holds.IsHolding);
            holds.Tick(0.4f);
            Assert.IsFalse(holds.IsHolding);
        }

        [Test]
        public void Holds_OwnClockOverridesTheDefault_AndAFrozenClockKeepsTheHoldOpen()
        {
            var holds = new TransitionHolds();
            float pauseClock = 0f;
            holds.Add(1f, () => pauseClock);
            for (int i = 0; i < 100; i++) holds.Tick(1f);
            Assert.IsTrue(holds.IsHolding, "a paused game clock must freeze the hold");

            pauseClock = 1f;
            holds.Tick(0f);
            Assert.IsFalse(holds.IsHolding);
        }

        [Test]
        public void Holds_NegativeDeltaCountsAsZero()
        {
            var holds = new TransitionHolds();
            holds.Add(1f, () => -5f);
            holds.Tick(0f);
            Assert.IsTrue(holds.IsHolding);
        }

        [Test]
        public void Holds_OverlappingHoldsReleaseWhenTheLongestCloses()
        {
            var holds = new TransitionHolds();
            holds.Add(1f);
            holds.Add(3f);
            holds.Tick(2f);
            Assert.IsTrue(holds.IsHolding);
            holds.Tick(1f);
            Assert.IsFalse(holds.IsHolding);
        }

        [Test]
        public void Holds_ClearClosesEverything()
        {
            var holds = new TransitionHolds();
            holds.Add(10f);
            holds.Add(20f);
            holds.Clear();
            Assert.IsFalse(holds.IsHolding);
        }

        // ── DealFSM.HoldTransitions gates the state machine ─────────────────────────

        [Test]
        public void HoldTransitions_BlocksCheckTransitions_UntilReleased()
        {
            var a = NewState("A");
            var b = NewState("B");
            var machine = Spawn(ScriptableObject.CreateInstance<ScriptableStateMachine>());
            SetField(machine, "transitions", new List<StateTransition>
            {
                new StateTransition { OriginState = a, Conditions = Array.Empty<ScriptableCondition>(), TrueState = b, FalseState = null },
            });
            var fsm = NewFsm();

            Assert.AreSame(b, machine.CheckTransitions(fsm, a), "sanity: unconditional transition fires");

            float clock = 0f;
            fsm.HoldTransitions(1f, () => clock);
            Assert.IsTrue(fsm.IsHoldingTransitions);
            Assert.IsNull(machine.CheckTransitions(fsm, a), "an open hold blocks the transition");

            clock = 1f;
            GetField<TransitionHolds>(fsm, "_transitionHolds").Tick(0f);
            Assert.IsFalse(fsm.IsHoldingTransitions);
            Assert.AreSame(b, machine.CheckTransitions(fsm, a), "transition resumes once the hold closes");
        }

        // ── A transition whose condition is missing ────────────────────────────────

        private sealed class AlwaysTrue : ScriptableCondition
        {
            public override bool Verify(DealFSM smc) => true;
        }

        private ScriptableStateMachine NewMachine(ScriptableState from, ScriptableCondition[] conditions, ScriptableState to)
        {
            var machine = Spawn(ScriptableObject.CreateInstance<ScriptableStateMachine>());
            machine.name = "Flow";
            SetField(machine, "transitions", new List<StateTransition>
            {
                new StateTransition { OriginState = from, Conditions = conditions, TrueState = to, FalseState = null },
            });
            return machine;
        }

        [Test]
        public void AnEmptyConditionSlot_IsReportedOnce_NamingTheState_AndStillSkipped()
        {
            var a = NewState("Deal");
            var b = NewState("Play");
            var machine = NewMachine(a, new ScriptableCondition[] { null }, b);
            var fsm = NewFsm();

            LogAssert.Expect(LogType.Error, new Regex("Flow \"Flow\".*out of state \"Deal\" is missing"));
            for (var frame = 0; frame < 5; frame++)
                Assert.AreSame(b, machine.CheckTransitions(fsm, a), "unchanged: the empty slot is skipped, as before");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void AConditionWhoseAssetWasDeleted_IsReportedToo()
        {
            var a = NewState("Deal");
            var b = NewState("Play");
            var deleted = ScriptableObject.CreateInstance<AlwaysTrue>();
            Object.DestroyImmediate(deleted);
            var machine = NewMachine(a, new ScriptableCondition[] { deleted }, b);

            LogAssert.Expect(LogType.Error, new Regex("out of state \"Deal\" is missing"));
            machine.CheckTransitions(NewFsm(), a);
        }

        [Test]
        public void AnEmptyConditionList_IsNotAMistake_AndIsNotReported()
        {
            var a = NewState("Deal");
            var b = NewState("Play");
            var machine = NewMachine(a, Array.Empty<ScriptableCondition>(), b);

            Assert.AreSame(b, machine.CheckTransitions(NewFsm(), a));
            LogAssert.NoUnexpectedReceived();
        }

        // ── DealFSM.RestartFSMAt ───────────────────────────────────────────────────

        [Test]
        public void RestartFSMAt_NullStateThrows()
        {
            Assert.Throws<ArgumentNullException>(() => NewFsm().RestartFSMAt(null));
        }

        [Test]
        public void RestartFSMAt_ExitsPrevious_EntersTarget_AndReportsTheChange()
        {
            var exitA = NewRecord("exit A");
            var enterA = NewRecord("enter A");
            var enterB = NewRecord("enter B");
            var a = NewState("A", enterA, exitA);
            var b = NewState("B", enterB);
            var fsm = NewFsm();

            fsm.RestartFSMAt(a);
            ScriptableState changedFrom = null, changedTo = null;
            fsm.OnStateChanged = (from, to) => { changedFrom = from; changedTo = to; };
            fsm.RestartFSMAt(b);

            Assert.AreSame(b, fsm.CurrentState);
            Assert.AreSame(a, changedFrom);
            Assert.AreSame(b, changedTo);
            CollectionAssert.AreEqual(new[] { "enter A" }, enterA.Log);
            CollectionAssert.AreEqual(new[] { "exit A" }, exitA.Log);
            CollectionAssert.AreEqual(new[] { "enter B" }, enterB.Log);
        }

        [Test]
        public void RestartFSMAt_ResetsFsmLocalRuntimeState()
        {
            var a = NewState("A");
            var fsm = NewFsm();
            fsm.eventDictionary["showdown"] = true;
            fsm.eventValueDictionary["count"] = 3;
            fsm.WaitSystemLock = false;
            fsm.WaitDialogLock = true;
            fsm.FixedPlayerOrderStack.Push(new ActionActorParams());
            SetField(fsm, "_currentPlayerIndex", 1);
            SetField(fsm, "_nextPlayerMultiplier", -1);
            fsm.HoldTransitions(10f);

            fsm.RestartFSMAt(a);

            Assert.IsEmpty(fsm.eventDictionary);
            Assert.IsEmpty(fsm.eventValueDictionary);
            Assert.IsTrue(fsm.WaitSystemLock, "system lock re-armed as on a fresh start");
            Assert.IsFalse(fsm.WaitDialogLock);
            Assert.IsFalse(fsm.WaitTurnLock);
            Assert.IsEmpty(fsm.FixedPlayerOrderStack);
            Assert.AreEqual(0, GetField<int>(fsm, "_currentPlayerIndex"));
            Assert.AreEqual(1, fsm.NextPlayerMultiplier);
            Assert.IsFalse(fsm.IsHoldingTransitions, "holds from the abandoned state do not leak");
            Assert.IsNotNull(fsm.LastExecutedCards);
            Assert.IsEmpty(fsm.LastExecutedCards);
            Assert.AreEqual(0, NetworkEventSystem.GetCustomProperty("CurrentPlayerIndex"));
        }

        [Test]
        public void RestartFSMAt_VoidsTimedLocksRequestedBeforeTheRestart()
        {
            var fsm = NewFsm();
            int before = GetField<int>(fsm, "_runtimeGeneration");
            fsm.RestartFSMAt(NewState("A"));
            Assert.AreEqual(before + 1, GetField<int>(fsm, "_runtimeGeneration"),
                "a pending RequestTimedLock coroutine compares this generation and must not unlock the restarted state");
        }
    }
}
