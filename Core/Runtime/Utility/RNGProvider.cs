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

        /// <summary>
        /// A whole number in [min, max): from the game's seeded generator when it is initialized,
        /// otherwise from <c>UnityEngine.Random</c>. Use it for choices the rules make by chance — a
        /// computer player's answer, a seat picked at random — so a game with the same seed comes out
        /// the same again.
        /// </summary>
        public static int Range(int min, int max) =>
            _instance != null ? _instance.Range(min, max) : UnityEngine.Random.Range(min, max);

        /// <summary>
        /// Shuffles a list with the game's seeded generator when it is initialized, otherwise with
        /// <c>TileHelper.Shuffle</c> (not seeded).
        /// </summary>
        public static void Shuffle<T>(System.Collections.Generic.IList<T> list)
        {
            if (_instance != null) _instance.Shuffle(list);
            else Mustaverse.DEAL.Helper.TileHelper.Shuffle(list);
        }

        /// <summary>Reset the provider. Call at battle end or cleanup.</summary>
        public static void Reset()
        {
            _instance = null;
        }
    }
}
