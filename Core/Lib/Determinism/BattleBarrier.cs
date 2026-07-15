using System;
using System.Collections.Generic;

namespace Mustaverse.DEAL.Determinism
{
    /// <summary>
    /// A pure, Unity-free synchronization gate: it collects one <typeparamref name="TResult"/> from
    /// each of N participants (e.g. the rounds of a turn, the table-pairs of a tournament cycle, the
    /// members of a cohort) and only reports <see cref="IsComplete"/> once <em>every</em> result is in
    /// — so the bracket/round never advances while a participant is still running. Finished
    /// participants "wait" here until the slowest reports.
    ///
    /// Generalized from a shipping real-time game's per-pair best-of-3 barrier; <typeparamref name="TResult"/>
    /// is whatever the caller collects. Deterministic and scene-free, so barrier semantics are
    /// EditMode/property-testable without a running game. The Unity-side coordinator wraps this:
    /// it receives each participant's result over the transport, submits it here, and once complete
    /// feeds the collected results to whatever resolves the next step.
    /// </summary>
    public sealed class BattleBarrier<TResult>
    {
        private readonly int _expectedCount;
        private readonly List<TResult> _results = new List<TResult>();

        /// <summary>Open a barrier expecting <paramref name="expectedCount"/> results (0 = degenerate, already complete).</summary>
        /// <exception cref="ArgumentOutOfRangeException">If negative.</exception>
        public BattleBarrier(int expectedCount)
        {
            if (expectedCount < 0) throw new ArgumentOutOfRangeException(nameof(expectedCount));
            _expectedCount = expectedCount;
        }

        /// <summary>The number of results this barrier is waiting for.</summary>
        public int ExpectedCount => _expectedCount;

        /// <summary>The number of results collected so far.</summary>
        public int Collected => _results.Count;

        /// <summary>The results collected so far, in submission order.</summary>
        public IReadOnlyList<TResult> Results => _results;

        /// <summary><c>true</c> once every expected result is in; until then the bracket/round must not advance.</summary>
        public bool IsComplete => _results.Count >= _expectedCount;

        /// <summary>Collect one result. Rejected once complete, so a cycle never gathers more than it expects.</summary>
        /// <exception cref="InvalidOperationException">If the barrier is already complete.</exception>
        public void Submit(TResult result)
        {
            if (IsComplete)
            {
                throw new InvalidOperationException(
                    "BattleBarrier already has every expected result; cannot submit more.");
            }
            _results.Add(result);
        }

        /// <summary>Clear collected results to reuse the barrier for the next cycle (expected count is unchanged).</summary>
        public void Reset() => _results.Clear();
    }
}
