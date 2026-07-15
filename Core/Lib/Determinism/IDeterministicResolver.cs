using System.Collections.Generic;

namespace Mustaverse.DEAL.Determinism
{
    /// <summary>
    /// The deterministic-core pattern, as a seam: given a single broadcast <typeparamref name="TInput"/>
    /// (the committed inputs for a step plus a seed), re-derive the full ordered stream of
    /// <typeparamref name="TEvent"/>s locally. Every peer fed the same <typeparamref name="TInput"/>
    /// produces an identical <typeparamref name="TEvent"/> sequence, so only inputs cross the wire and
    /// the presentation layer replays events without ever recomputing gameplay values — the
    /// replay/anti-cheat backbone.
    ///
    /// Implementations MUST be pure and deterministic: the same <typeparamref name="TInput"/> always
    /// yields the same <typeparamref name="TEvent"/> sequence — no wall-clock, no
    /// <c>UnityEngine.Random</c> (inject an <see cref="IRng"/> seeded from the input instead), no
    /// per-tick state crossing the wire. DEAL ships the seam and the discipline; the concrete rules
    /// are the game's.
    /// </summary>
    public interface IDeterministicResolver<TInput, TEvent>
    {
        /// <summary>Re-derive the ordered event stream for one broadcast input. Pure: no side effects, no shared mutable state.</summary>
        IEnumerable<TEvent> Resolve(TInput input);
    }
}
