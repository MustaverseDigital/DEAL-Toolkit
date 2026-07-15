using System.Collections.Generic;
using Mustaverse.DEAL.Determinism;

namespace Mustaverse.DEAL.Utility
{
    /// <summary>
    /// Deterministic random number generator wrapping System.Random.
    /// Used for all game randomness (draws, shuffles, discards) to enable:
    /// - Server-side replay/verification for anti-cheat
    /// - Deterministic replays for spectator mode
    /// - Seeded PVE leaderboard runs
    ///
    /// Implements <see cref="IRng"/> so it doubles as the engine's minimal injectable randomness seam
    /// — one deterministic source for both DEAL and Unity-free pure rules code.
    /// </summary>
    public class SeededRNG : IRng
    {
        private readonly System.Random _random;
        private readonly int _seed;

        /// <summary>The seed used to initialize this RNG.</summary>
        public int Seed => _seed;

        public SeededRNG(int seed)
        {
            _seed = seed;
            _random = new System.Random(seed);
        }

        /// <summary>Returns a random int in [min, max) — same contract as UnityEngine.Random.Range(int,int).</summary>
        public int Range(int min, int max)
        {
            return _random.Next(min, max);
        }

        /// <summary><see cref="IRng"/> contract: non-negative int in [0, maxExclusive). Mirrors System.Random.Next(int).</summary>
        public int Next(int maxExclusive) => _random.Next(maxExclusive);

        /// <summary>Returns a random float in [0.0, 1.0).</summary>
        public float Value()
        {
            return (float)_random.NextDouble();
        }

        /// <summary>Returns a random float in [min, max).</summary>
        public float Range(float min, float max)
        {
            return min + (float)_random.NextDouble() * (max - min);
        }

        /// <summary>Fisher-Yates shuffle. Modifies the list in-place.</summary>
        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _random.Next(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>Pick a random element from a list.</summary>
        public T Pick<T>(IList<T> list)
        {
            if (list == null || list.Count == 0) return default;
            return list[_random.Next(0, list.Count)];
        }

        /// <summary>Pick N random elements from a list without repeats. Returns a new list.</summary>
        public List<T> PickMultiple<T>(IList<T> list, int count)
        {
            var result = new List<T>();
            if (list == null || list.Count == 0 || count <= 0) return result;

            // Copy indices, shuffle, take first N
            var indices = new List<int>(list.Count);
            for (int i = 0; i < list.Count; i++) indices.Add(i);
            Shuffle(indices);

            int take = count < list.Count ? count : list.Count;
            for (int i = 0; i < take; i++)
            {
                result.Add(list[indices[i]]);
            }
            return result;
        }
    }
}
