namespace Mustaverse.DEAL.Determinism
{
    /// <summary>
    /// Minimal, Unity-free source of deterministic randomness — the seam pure rules code injects so
    /// reproducible/replayable logic (matchmaking pairings, shuffles, seeded runs) never reaches for
    /// <c>UnityEngine.Random</c>. Production wraps a seeded <see cref="System.Random"/>
    /// (DEAL's <c>SeededRNG</c> implements this); tests can supply a seeded stub so logic that consumes
    /// an <see cref="IRng"/> is reproducible under property tests.
    ///
    /// Contract mirrors <c>System.Random.Next(int)</c>: returns <c>n</c> with
    /// <c>0 &lt;= n &lt; maxExclusive</c>.
    /// </summary>
    public interface IRng
    {
        /// <summary>Non-negative int in the half-open range <c>[0, maxExclusive)</c>. <paramref name="maxExclusive"/> must be &gt; 0.</summary>
        int Next(int maxExclusive);
    }
}
