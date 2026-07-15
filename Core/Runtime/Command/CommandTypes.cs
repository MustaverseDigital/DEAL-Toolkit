namespace Mustaverse.DEAL.Command
{
    /// <summary>
    /// Discriminators for the built-in command kinds the engine ships with.
    ///
    /// A command's type is an open <see cref="string"/> key (see <see cref="GameCommand.Type"/>),
    /// not a closed enum: games extend the command vocabulary by emitting their own keys and
    /// registering matching handlers via <c>CommandProcessor.RegisterHandler</c> — no edits to
    /// engine code required. These constants are simply the keys the engine reserves for itself.
    ///
    /// String keys (rather than enum ordinals) also make the append-only CommandLog stable to
    /// serialize and replay: a key's meaning never shifts when new command kinds are added.
    /// </summary>
    public static class CommandTypes
    {
        /// <summary>Modify a custom property on a CardHolder (score changes, etc.). Handled by the engine.</summary>
        public const string ModifyProperty = "ModifyProperty";

        /// <summary>Increment a battle counter. Observed by StatusManager.BattleCounter via OnCommandExecuted; no direct mutation.</summary>
        public const string IncrementCounter = "IncrementCounter";

        /// <summary>Transfer a card between holders. Reserved built-in key (no engine handler yet).</summary>
        public const string TransferCard = "TransferCard";

        /// <summary>Draw a card from a tile/deck. Reserved built-in key (no engine handler yet).</summary>
        public const string DrawCard = "DrawCard";

        /// <summary>Discard a card. Reserved built-in key (no engine handler yet).</summary>
        public const string DiscardCard = "DiscardCard";

        /// <summary>Reveal a hidden card to specific players. Reserved built-in key (no engine handler yet).</summary>
        public const string RevealCard = "RevealCard";

        /// <summary>Apply a status effect to a target. Reserved built-in key (no engine handler yet).</summary>
        public const string ApplyStatus = "ApplyStatus";

        /// <summary>Remove a status effect. Reserved built-in key (no engine handler yet).</summary>
        public const string RemoveStatus = "RemoveStatus";
    }
}
