using System;
using System.Collections.Generic;

namespace Mustaverse.DEAL.FSM
{
    /// <summary>
    /// Time-boxed windows during which <see cref="DealFSM"/> evaluates no transitions — e.g. to give a
    /// verdict caption its full reading time before the next state takes over.
    /// <para/>
    /// Each hold advances on its own clock (or the clock passed to <see cref="Tick"/>), so a game-owned
    /// pause clock can freeze a hold without touching <c>Time.timeScale</c>. Holds are plain data ticked
    /// by the owner, not coroutines, so nothing can leave a hold stuck open: stopping, disabling or
    /// restarting the FSM either stops ticking (and transitions with it) or <see cref="Clear"/>s them.
    /// </summary>
    public sealed class TransitionHolds
    {
        private struct Hold
        {
            public float Remaining;
            public Func<float> DeltaTime;
        }

        private readonly List<Hold> _holds = new();

        /// <summary>True while at least one hold is open.</summary>
        public bool IsHolding => _holds.Count > 0;

        /// <summary>
        /// Opens a hold for <paramref name="seconds"/>. Non-positive durations are ignored.
        /// </summary>
        /// <param name="seconds">Hold length, measured on the hold's clock.</param>
        /// <param name="deltaTime">Per-tick clock for this hold; null uses the clock given to <see cref="Tick"/>.</param>
        public void Add(float seconds, Func<float> deltaTime = null)
        {
            if (!(seconds > 0f)) return;
            _holds.Add(new Hold { Remaining = seconds, DeltaTime = deltaTime });
        }

        /// <summary>
        /// Advances every hold by one tick and closes the ones that ran out. Negative deltas count as zero.
        /// </summary>
        /// <param name="defaultDeltaTime">Elapsed time for holds that were opened without their own clock.</param>
        public void Tick(float defaultDeltaTime)
        {
            for (int i = _holds.Count - 1; i >= 0; i--)
            {
                var hold = _holds[i];
                float delta = hold.DeltaTime?.Invoke() ?? defaultDeltaTime;
                hold.Remaining -= Math.Max(0f, delta);
                if (hold.Remaining <= 0f) _holds.RemoveAt(i);
                else _holds[i] = hold;
            }
        }

        /// <summary>Closes every open hold immediately.</summary>
        public void Clear() => _holds.Clear();
    }
}
