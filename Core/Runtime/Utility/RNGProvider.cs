namespace Mustaverse.DEAL.Utility
{
    /// <summary>
    /// Singleton provider for the current battle's SeededRNG instance.
    /// Initialize at battle start with a server-provided seed.
    /// All game randomness (draws, shuffles, random discards) should use this.
    /// </summary>
    public static class RNGProvider
    {
        private static SeededRNG _instance;

        /// <summary>
        /// The current battle's RNG instance.
        /// Returns null if not initialized — callers should check or call Initialize first.
        /// </summary>
        public static SeededRNG Instance => _instance;

        /// <summary>Whether the RNG has been initialized for the current battle.</summary>
        public static bool IsInitialized => _instance != null;

        /// <summary>
        /// Initialize with a seed. Call at battle start.
        /// In PVE: server provides the seed for leaderboard verification.
        /// In offline: use any seed (e.g., time-based).
        /// </summary>
        public static void Initialize(int seed)
        {
            _instance = new SeededRNG(seed);
            DealLogger.Log(LogCategory.GameLogic, $"RNGProvider initialized with seed: {seed}");
        }

        /// <summary>
        /// Initialize with a time-based seed (for offline/non-competitive play).
        /// </summary>
        public static void InitializeWithTimeSeed()
        {
            Initialize(System.Environment.TickCount);
        }

        /// <summary>Reset the provider. Call at battle end or cleanup.</summary>
        public static void Reset()
        {
            _instance = null;
        }
    }
}
