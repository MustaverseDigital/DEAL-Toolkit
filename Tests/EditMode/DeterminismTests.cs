using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Mustaverse.DEAL.Determinism;
using Mustaverse.DEAL.Utility;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// B3 verification: the determinism seam — IRng (unified with SeededRNG), the generic
    /// BattleBarrier&lt;TResult&gt;, and the IDeterministicResolver pattern. Pure logic, no scene.
    /// </summary>
    public class DeterminismTests
    {
        // ─── SeededRNG implements IRng ───────────────────────────────
        [Test]
        public void SeededRNG_IsIRng_AndDeterministicViaNext()
        {
            IRng a = new SeededRNG(1234);
            IRng b = new SeededRNG(1234);
            for (int i = 0; i < 100; i++)
            {
                int va = a.Next(1000);
                int vb = b.Next(1000);
                Assert.AreEqual(va, vb, $"Next mismatch at {i}");
                Assert.GreaterOrEqual(va, 0);
                Assert.Less(va, 1000);
            }
        }

        [Test]
        public void IRng_StubIsInjectable()
        {
            // A test stub is a valid IRng — the whole point of the seam.
            IRng stub = new SequenceRng(new[] { 2, 0, 1 });
            Assert.AreEqual(2, stub.Next(3));
            Assert.AreEqual(0, stub.Next(3));
            Assert.AreEqual(1, stub.Next(3));
        }

        private sealed class SequenceRng : IRng
        {
            private readonly int[] _seq;
            private int _i;
            public SequenceRng(int[] seq) { _seq = seq; }
            public int Next(int maxExclusive) => _seq[_i++ % _seq.Length] % maxExclusive;
        }

        // ─── BattleBarrier<TResult> ──────────────────────────────────
        [Test]
        public void Barrier_CollectsUntilComplete()
        {
            var barrier = new BattleBarrier<int>(3);
            Assert.AreEqual(3, barrier.ExpectedCount);
            Assert.IsFalse(barrier.IsComplete);

            barrier.Submit(10);
            barrier.Submit(20);
            Assert.AreEqual(2, barrier.Collected);
            Assert.IsFalse(barrier.IsComplete);

            barrier.Submit(30);
            Assert.IsTrue(barrier.IsComplete);
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, barrier.Results);
        }

        [Test]
        public void Barrier_RejectsSubmitWhenComplete()
        {
            var barrier = new BattleBarrier<string>(1);
            barrier.Submit("a");
            Assert.IsTrue(barrier.IsComplete);
            Assert.Throws<InvalidOperationException>(() => barrier.Submit("b"));
        }

        [Test]
        public void Barrier_ZeroExpected_IsImmediatelyComplete()
        {
            var barrier = new BattleBarrier<int>(0);
            Assert.IsTrue(barrier.IsComplete);
            Assert.Throws<InvalidOperationException>(() => barrier.Submit(1));
        }

        [Test]
        public void Barrier_NegativeExpected_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BattleBarrier<int>(-1));
        }

        [Test]
        public void Barrier_Reset_ReusesForNextCycle()
        {
            var barrier = new BattleBarrier<int>(2);
            barrier.Submit(1);
            barrier.Submit(2);
            Assert.IsTrue(barrier.IsComplete);
            barrier.Reset();
            Assert.AreEqual(0, barrier.Collected);
            Assert.IsFalse(barrier.IsComplete);
            barrier.Submit(3);
            Assert.AreEqual(1, barrier.Collected);
        }

        // ─── IDeterministicResolver pattern ──────────────────────────
        // A tiny resolver: re-derive a number stream from (seed, count) via an injected IRng.
        // Proves "same input -> same event stream" — the lockstep/replay guarantee.
        private readonly struct RollInput
        {
            public readonly int Seed;
            public readonly int Count;
            public RollInput(int seed, int count) { Seed = seed; Count = count; }
        }

        private sealed class DiceResolver : IDeterministicResolver<RollInput, int>
        {
            public IEnumerable<int> Resolve(RollInput input)
            {
                IRng rng = new SeededRNG(input.Seed);
                for (int i = 0; i < input.Count; i++) yield return rng.Next(6) + 1;
            }
        }

        [Test]
        public void Resolver_SameInput_ProducesIdenticalStream()
        {
            var resolver = new DiceResolver();
            var input = new RollInput(seed: 99, count: 20);
            var first = resolver.Resolve(input).ToList();
            var second = resolver.Resolve(input).ToList();
            CollectionAssert.AreEqual(first, second);
            Assert.AreEqual(20, first.Count);
            Assert.IsTrue(first.All(v => v >= 1 && v <= 6));
        }
    }
}
