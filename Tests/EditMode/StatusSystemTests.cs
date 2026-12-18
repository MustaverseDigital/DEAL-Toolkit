using NUnit.Framework;
using Mustaverse.DEAL.Command;
using Mustaverse.DEAL.Status;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Phase 6 verification: BattleCounter and StatusInstance pure logic tests.
    /// "Status SOs persist across rounds, stack correctly, expire on schedule."
    /// </summary>
    public class StatusSystemTests
    {
        // ─── Test stub ───────────────────────────────────────────────

        /// <summary>
        /// Minimal concrete StatusSO for testing. No-op lifecycle.
        /// </summary>
        private class TestStatus : StatusSO
        {
            // All lifecycle methods are no-ops from base class
        }

        // ─── BattleCounter ───────────────────────────────────────────
        [Test]
        public void BattleCounter_StartsAtZero()
        {
            var counter = new BattleCounter();
            Assert.AreEqual(0, counter.Get("anything"));
        }
        [Test]
        public void BattleCounter_Increment_AddsValue()
        {
            var counter = new BattleCounter();
            counter.Increment("flush_count");
            Assert.AreEqual(1, counter.Get("flush_count"));
            counter.Increment("flush_count", 5);
            Assert.AreEqual(6, counter.Get("flush_count"));
        }
        [Test]
        public void BattleCounter_Set_OverridesValue()
        {
            var counter = new BattleCounter();
            counter.Increment("rounds", 10);
            counter.Set("rounds", 3);
            Assert.AreEqual(3, counter.Get("rounds"));
        }
        [Test]
        public void BattleCounter_Reset_RemovesKey()
        {
            var counter = new BattleCounter();
            counter.Increment("x", 50);
            counter.Reset("x");
            Assert.AreEqual(0, counter.Get("x"));
        }
        [Test]
        public void BattleCounter_ResetAll_ClearsEverything()
        {
            var counter = new BattleCounter();
            counter.Increment("a", 1);
            counter.Increment("b", 2);
            counter.Increment("c", 3);
            counter.ResetAll();
            Assert.AreEqual(0, counter.Get("a"));
            Assert.AreEqual(0, counter.Get("b"));
            Assert.AreEqual(0, counter.Get("c"));
        }
        [Test]
        public void BattleCounter_IndependentKeys()
        {
            var counter = new BattleCounter();
            counter.Increment("alpha", 10);
            counter.Increment("beta", 20);
            Assert.AreEqual(10, counter.Get("alpha"));
            Assert.AreEqual(20, counter.Get("beta"));
        }
        [Test]
        public void BattleCounter_All_ReturnsReadOnlyDictionary()
        {
            var counter = new BattleCounter();
            counter.Increment("key1", 100);
            var all = counter.All;
            Assert.IsNotNull(all);
            Assert.AreEqual(1, all.Count);
            Assert.AreEqual(100, all["key1"]);
        }
        // ─── StatusInstance ──────────────────────────────────────────
        [Test]
        public void StatusInstance_Tick_DecrementsDuration()
        {
            // Create a minimal StatusInstance for testing Tick logic
            // StatusInstance requires a StatusSO but we test Tick directly
            var instance = CreateTestInstance(duration: 3);
            Assert.AreEqual(3, instance.RemainingDuration);
            Assert.IsFalse(instance.Tick()); // 3 -> 2
            Assert.AreEqual(2, instance.RemainingDuration);
            Assert.IsFalse(instance.Tick()); // 2 -> 1
            Assert.AreEqual(1, instance.RemainingDuration);
            Assert.IsTrue(instance.Tick());  // 1 -> 0, expired
            Assert.AreEqual(0, instance.RemainingDuration);
        }
        [Test]
        public void StatusInstance_PermanentNeverExpires()
        {
            var instance = CreateTestInstance(duration: -1);
            instance.RemainingDuration = -1;
            for (int i = 0; i < 100; i++)
            {
                Assert.IsFalse(instance.Tick(), $"Permanent status should never expire (tick {i})");
            }
            Assert.AreEqual(-1, instance.RemainingDuration);
        }
        [Test]
        public void StatusInstance_InstantExpiresImmediately()
        {
            var instance = CreateTestInstance(duration: 0);
            instance.RemainingDuration = 0;
            Assert.IsTrue(instance.Tick(), "Instant status (duration 0) should expire on first tick");
        }
        [Test]
        public void StatusInstance_CustomData_GetSetInt()
        {
            var instance = CreateTestInstance(duration: 1);
            Assert.AreEqual(0, instance.GetInt("bonus"));
            instance.SetInt("bonus", 42);
            Assert.AreEqual(42, instance.GetInt("bonus"));
        }
        [Test]
        public void StatusInstance_CustomData_DefaultValue()
        {
            var instance = CreateTestInstance(duration: 1);
            Assert.AreEqual(99, instance.GetInt("missing", 99));
        }
        [Test]
        public void StatusInstance_Stacks_CanBeModified()
        {
            var instance = CreateTestInstance(duration: 1);
            Assert.AreEqual(1, instance.CurrentStacks);
            instance.CurrentStacks += 2;
            Assert.AreEqual(3, instance.CurrentStacks);
        }
        [Test]
        public void StatusInstance_ToString_ContainsInfo()
        {
            var instance = CreateTestInstance(duration: 5);
            instance.CurrentStacks = 3;
            instance.RemainingDuration = 5;
            string str = instance.ToString();
            Assert.IsTrue(str.Contains("stacks=3"));
            Assert.IsTrue(str.Contains("dur=5"));
        }
        // ─── StatusPhases (open string keys) ─────────────────────────
        [Test]
        public void StatusPhases_BuiltInKeys_HaveStableValues()
        {
            // These keys are matched between TriggerStatusesAction and StatusSO and serialized into
            // status assets — locking them guards against an accidental rename breaking triggers.
            Assert.AreEqual("OnRoundStart", StatusPhases.OnRoundStart);
            Assert.AreEqual("OnRoundEnd", StatusPhases.OnRoundEnd);
            Assert.AreEqual("OnBeforeScore", StatusPhases.OnBeforeScore);
            Assert.AreEqual("OnAfterScore", StatusPhases.OnAfterScore);
            Assert.AreEqual("OnCardPlayed", StatusPhases.OnCardPlayed);
            Assert.AreEqual("OnHandEvaluated", StatusPhases.OnHandEvaluated);
            Assert.AreEqual("OnDiscard", StatusPhases.OnDiscard);
            Assert.AreEqual("Passive", StatusPhases.Passive);
            Assert.AreEqual("OnPlayerTurnEnd", StatusPhases.OnPlayerTurnEnd);
            Assert.AreEqual("OnEnemyTurnEnd", StatusPhases.OnEnemyTurnEnd);
            Assert.AreEqual(10, StatusPhases.BuiltIn.Length);
        }
        [Test]
        public void StatusPersistenceMode_AllModesExist()
        {
            Assert.IsTrue(System.Enum.IsDefined(typeof(StatusPersistenceMode), StatusPersistenceMode.PerOwner));
            Assert.IsTrue(System.Enum.IsDefined(typeof(StatusPersistenceMode), StatusPersistenceMode.Global));
        }
        // ─── ComparisonOp ────────────────────────────────────────────
        [Test]
        public void ComparisonOp_AllOpsExist()
        {
            Assert.IsTrue(System.Enum.IsDefined(typeof(ComparisonOp), ComparisonOp.Equal));
            Assert.IsTrue(System.Enum.IsDefined(typeof(ComparisonOp), ComparisonOp.NotEqual));
            Assert.IsTrue(System.Enum.IsDefined(typeof(ComparisonOp), ComparisonOp.GreaterThan));
            Assert.IsTrue(System.Enum.IsDefined(typeof(ComparisonOp), ComparisonOp.GreaterThanOrEqual));
            Assert.IsTrue(System.Enum.IsDefined(typeof(ComparisonOp), ComparisonOp.LessThan));
            Assert.IsTrue(System.Enum.IsDefined(typeof(ComparisonOp), ComparisonOp.LessThanOrEqual));
        }
        // ─── StatusSO.ShouldTrigger ─────────────────────────────────
        [Test]
        public void StatusSO_ShouldTrigger_NoConditions_ReturnsTrue()
        {
            var status = ScriptableObject.CreateInstance<TestStatus>();
            var ctx = new StatusContext();
            Assert.IsTrue(status.ShouldTrigger(ctx));
        }
        // ─── Helper ──────────────────────────────────────────────────
        /// <summary>
        /// Create a StatusInstance with a real (minimal) StatusSO for testing.
        /// </summary>
        private StatusInstance CreateTestInstance(int duration)
        {
            var effect = ScriptableObject.CreateInstance<TestStatus>();
            var instance = new StatusInstance(effect, null, null, null);
            instance.RemainingDuration = duration;
            return instance;
        }
    
        // ─── Enemy-turn apply timing ─────────────────────────────────

        [Test]
        public void StatusInstance_SkipNextTick_ConsumesOneTickWithoutDecrement()
        {
            var so = ScriptableObject.CreateInstance<TestStatus>();
            SetPrivate(so, "duration", 2);
            var inst = new StatusInstance(so, null, null, null) { SkipNextTick = true };

            Assert.IsFalse(inst.Tick(), "the skipped tick must not expire the status");
            Assert.AreEqual(2, inst.RemainingDuration, "the skipped tick must not decrement");
            Assert.IsFalse(inst.SkipNextTick, "the skip is one-shot");

            Assert.IsFalse(inst.Tick());
            Assert.AreEqual(1, inst.RemainingDuration);
            Assert.IsTrue(inst.Tick(), "expires on the second real tick");
        }

        [Test]
        public void StatusManager_StatusAppliedDuringEnemyTurn_SurvivesTheRoundEndTick()
        {
            var go = new GameObject("StatusManager_Test");
            try
            {
                var mgr = go.AddComponent<StatusManager>();
                var so = ScriptableObject.CreateInstance<TestStatus>();
                SetPrivate(so, "duration", 1);
                var owner = new TestCombatant();

                // Player-turn apply: the round-end tick is this status's one round.
                var early = mgr.AddStatus(so, null, null, owner);
                mgr.TickAll();
                Assert.IsFalse(mgr.ActiveStatuses.Contains(early), "applied on the player's turn: gone after that round's tick");

                // Enemy-turn apply: OnPlayerTurnEnd has fired, so the imminent tick is not charged.
                mgr.TriggerStatuses(StatusPhases.OnPlayerTurnEnd);
                var late = mgr.AddStatus(so, null, null, owner);
                mgr.TickAll();
                Assert.IsTrue(mgr.ActiveStatuses.Contains(late), "applied on the enemy's turn: still there for the next player turn");
                Assert.AreEqual(1, late.RemainingDuration);
                mgr.TickAll();
                Assert.IsFalse(mgr.ActiveStatuses.Contains(late), "expires after the round it actually acted in");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void StatusManager_TimedStatus_StaysUntilRoundEndTick_AfterItsLastTrigger()
        {
            var go = new GameObject("StatusManager_Test");
            try
            {
                var mgr = go.AddComponent<StatusManager>();
                var so = ScriptableObject.CreateInstance<TestStatus>();
                SetPrivate(so, "duration", 1);
                var owner = new TestCombatant();
                var inst = mgr.AddStatus(so, null, null, owner);

                mgr.TriggerStatuses(StatusPhases.OnBeforeScore);
                Assert.IsTrue(mgr.ActiveStatuses.Contains(inst), "acts this round and is still shown for the rest of it");
                Assert.AreEqual(1, inst.RemainingDuration, "icon reads 1 until the round ends");

                mgr.TickAll();
                Assert.IsFalse(mgr.ActiveStatuses.Contains(inst), "leaves at the round-end tick, when it reaches 0");

                // Instant form (duration 0) is the exception: it leaves right after firing.
                var instant = ScriptableObject.CreateInstance<TestStatus>();
                SetPrivate(instant, "duration", 0);
                var one = mgr.AddStatus(instant, null, null, owner);
                mgr.TriggerStatuses(StatusPhases.OnBeforeScore);
                Assert.IsFalse(mgr.ActiveStatuses.Contains(one));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void StatusManager_DeferredUiEvent_StatusIsLiveBeforeItIsRevealed()
        {
            var go = new GameObject("StatusManager_Test");
            try
            {
                var mgr = go.AddComponent<StatusManager>();
                var so = ScriptableObject.CreateInstance<CountingStatus>();
                SetPrivate(so, "duration", 2);
                var owner = new TestCombatant();
                int applied = 0; mgr.OnStatusApplied += _ => applied++;

                var inst = mgr.AddStatus(so, null, null, owner, 1, deferUiEvent: true);
                Assert.IsTrue(inst.UiPending);
                Assert.AreEqual(0, applied, "icon not announced yet");
                Assert.IsTrue(mgr.ActiveStatuses.Contains(inst), "but the status is live");

                CountingStatus.TriggerCalls = 0;
                mgr.TriggerStatuses(StatusPhases.OnBeforeScore);
                Assert.AreEqual(1, CountingStatus.TriggerCalls, "acts in this round's scoring while still pending");

                mgr.RevealStatus(inst);
                Assert.IsFalse(inst.UiPending);
                Assert.AreEqual(1, applied, "announced exactly once");
                mgr.RevealStatus(inst);
                Assert.AreEqual(1, applied, "reveal is idempotent");

                // Lookup form, for payloads that lost the instance reference.
                var second = mgr.AddStatus(ScriptableObject.CreateInstance<CountingStatus>(), null, null, owner, 1, deferUiEvent: true);
                Assert.IsFalse(mgr.RevealPending(so, owner), "nothing pending for the first effect any more");
                Assert.IsTrue(mgr.RevealPending(second.Effect, owner));
                Assert.IsFalse(second.UiPending);
                Assert.AreEqual(2, applied);
            }
            finally { Object.DestroyImmediate(go); CountingStatus.ExpireCalls = 0; CountingStatus.TriggerCalls = 0; }
        }

        [Test]
        public void StatusManager_ReapplyAtMaxStacks_StillResetsDuration()
        {
            var go = new GameObject("StatusManager_Test");
            try
            {
                var mgr = go.AddComponent<StatusManager>();
                var so = ScriptableObject.CreateInstance<TestStatus>();
                SetPrivate(so, "duration", 3);
                SetPrivate(so, "stackable", true);
                SetPrivate(so, "maxStacks", 2);
                var owner = new TestCombatant();
                int refreshed = 0; mgr.OnStatusRefreshed += _ => refreshed++;

                var inst = mgr.AddStatus(so, null, null, owner);   // play 1
                mgr.AddStatus(so, null, null, owner);              // play 2 → 2 stacks (cap)
                mgr.TickAll(); mgr.TickAll();
                Assert.AreEqual(2, inst.CurrentStacks);
                Assert.AreEqual(1, inst.RemainingDuration, "two rounds elapsed");

                mgr.AddStatus(so, null, null, owner);              // play 3: at cap
                Assert.AreEqual(2, inst.CurrentStacks, "stacks stay capped");
                Assert.AreEqual(3, inst.RemainingDuration, "but the rounds restart");
                Assert.AreEqual(1, refreshed, "icon is told to refresh");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void StatusManager_ResetAll_RemovesThroughEventsAndExpire()
        {
            var go = new GameObject("StatusManager_Test");
            try
            {
                var mgr = go.AddComponent<StatusManager>();
                var so = ScriptableObject.CreateInstance<CountingStatus>();
                SetPrivate(so, "duration", 3);
                var owner = new TestCombatant();
                mgr.AddStatus(so, null, null, owner);
                mgr.AddStatus(ScriptableObject.CreateInstance<CountingStatus>(), null, null, owner);

                int removedEvents = 0;
                mgr.OnStatusRemoved += _ => removedEvents++;
                mgr.TriggerStatuses(StatusPhases.OnPlayerTurnEnd);

                mgr.ResetAll();

                Assert.AreEqual(0, mgr.ActiveStatuses.Count);
                Assert.AreEqual(2, removedEvents, "buff bars learn about every cleared status");
                Assert.AreEqual(2, CountingStatus.ExpireCalls, "self-reversing effects get their OnExpire");
                Assert.IsFalse(mgr.PlayerTurnEnded, "round phase resets with the battle");
            }
            finally { Object.DestroyImmediate(go); CountingStatus.ExpireCalls = 0; }
        }

        private class CountingStatus : StatusSO
        {
            public static int ExpireCalls;
            public static int TriggerCalls;
            public override void OnExpire(StatusContext ctx, List<GameCommand> commands) { ExpireCalls++; }
            public override void OnTrigger(StatusContext ctx, List<GameCommand> commands) { TriggerCalls++; }
        }

        private class TestCombatant : Mustaverse.DEAL.Combatant.ICombatant
        {
            public string RuntimeId => "test_owner";
            public int CurrentHP => 100;
            public int MaxHP => 100;
            public bool IsDead => false;
            public event System.Action<int, int> OnHPChanged { add { } remove { } }
            public event System.Action OnDeath { add { } remove { } }
            public void TakeDamage(int amount) { }
            public void Heal(int amount) { }
        }

        private static void SetPrivate(object target, string field, object value)
        {
            var f = target.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.FlattenHierarchy);
            if (f == null)
            {
                for (var t = target.GetType(); t != null && f == null; t = t.BaseType)
                    f = t.GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            }
            Assert.IsNotNull(f, $"field {field} not found");
            f.SetValue(target, value);
        }
    }
}
