namespace Mustaverse.DEAL
{
    /// <summary>
    /// Selects the card-population strategy for a TileSO.
    /// </summary>
    public enum TilePoolMode
    {
        /// <summary>
        /// All cards in CardPool have equal draw probability (default).
        /// </summary>
        FlatList = 0,

        /// <summary>
        /// Cards are sampled proportionally by their assigned weight.
        /// </summary>
        Weighted = 1,
    }
}
