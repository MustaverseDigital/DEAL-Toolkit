using NUnit.Framework;
using Mustaverse.DEAL.Command;
using Mustaverse.DEAL.Status;
using System.Collections.Generic;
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
            // These keys are matched between ProcessStatusAction and StatusSO and serialized into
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
    }
}