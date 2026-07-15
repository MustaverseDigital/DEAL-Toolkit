using System.Collections.Generic;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Tracks battle-wide statistics that status effects can read.
    /// Examples: "flush_count", "cards_discarded", "rounds_played".
    /// Persists for the entire battle regardless of card recycling.
    /// </summary>
    public class BattleCounter
    {
        private readonly Dictionary<string, int> _counters = new Dictionary<string, int>();

        /// <summary>Increment a counter by the given amount (default 1).</summary>
        public void Increment(string key, int amount = 1)
        {
            _counters[key] = _counters.GetValueOrDefault(key, 0) + amount;
        }

        /// <summary>Get the current value of a counter (0 if not set).</summary>
        public int Get(string key)
        {
            return _counters.GetValueOrDefault(key, 0);
        }

        /// <summary>Set a counter to a specific value.</summary>
        public void Set(string key, int value)
        {
            _counters[key] = value;
        }

        /// <summary>Reset a specific counter to 0.</summary>
        public void Reset(string key)
        {
            _counters.Remove(key);
        }

        /// <summary>Reset all counters.</summary>
        public void ResetAll()
        {
            _counters.Clear();
        }

        /// <summary>Read-only access to all counters (for debugging/serialization).</summary>
        public IReadOnlyDictionary<string, int> All => _counters;
    }
}
