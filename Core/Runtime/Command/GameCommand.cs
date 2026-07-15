using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Command
{
    /// <summary>
    /// Immutable record describing a single state mutation in the game.
    /// Commands are produced by effects/statuses, executed by CommandProcessor,
    /// and logged for replay/verification.
    /// </summary>
    public readonly struct GameCommand
    {
        /// <summary>
        /// Open string discriminator for the kind of mutation this command represents.
        /// Built-in keys live in <see cref="CommandTypes"/>; games may use their own keys
        /// and register handlers for them via <c>CommandProcessor.RegisterHandler</c>.
        /// </summary>
        public readonly string Type;

        /// <summary>Unique ID of the target (CardHolder, BaseCard, or counter key hash).</summary>
        public readonly int TargetId;

        /// <summary>Property key for ModifyProperty commands (e.g., "BaseScore", "Multiplier").</summary>
        public readonly string Key;

        /// <summary>Math operation for ModifyProperty commands.</summary>
        public readonly NumberModifyType Operation;

        /// <summary>Numeric value for the operation.</summary>
        public readonly int Value;

        /// <summary>Unique ID of the source card that produced this command.</summary>
        public readonly int SourceId;

        /// <summary>Sequence number assigned by CommandProcessor on execution.</summary>
        public readonly int SequenceNumber;

        public GameCommand(
            string type,
            int targetId,
            string key,
            NumberModifyType operation,
            int value,
            int sourceId,
            int sequenceNumber = -1)
        {
            Type = type;
            TargetId = targetId;
            Key = key;
            Operation = operation;
            Value = value;
            SourceId = sourceId;
            SequenceNumber = sequenceNumber;
        }

        /// <summary>Create a copy with an assigned sequence number.</summary>
        public GameCommand WithSequenceNumber(int seq)
        {
            return new GameCommand(Type, TargetId, Key, Operation, Value, SourceId, seq);
        }

        /// <summary>Convenience factory for ModifyProperty commands.</summary>
        public static GameCommand ModifyProperty(
            int targetId, string key, NumberModifyType operation, int value, int sourceId)
        {
            return new GameCommand(CommandTypes.ModifyProperty, targetId, key, operation, value, sourceId);
        }

        /// <summary>Convenience factory for IncrementCounter commands.</summary>
        public static GameCommand IncrementCounter(string counterKey, int amount, int sourceId)
        {
            return new GameCommand(CommandTypes.IncrementCounter, 0, counterKey, NumberModifyType.Add, amount, sourceId);
        }

        /// <summary>Convenience factory for card transfer commands.</summary>
        public static GameCommand Transfer(string type, int cardId, int targetHolderId, int sourceId)
        {
            return new GameCommand(type, cardId, null, NumberModifyType.Add, targetHolderId, sourceId);
        }

        public override string ToString()
        {
            return $"[#{SequenceNumber}] {Type} target={TargetId} key={Key} op={Operation} val={Value} src={SourceId}";
        }
    }
}
