using System;
using System.Collections.Generic;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Command
{
    /// <summary>
    /// Central processor that executes GameCommands, applies state mutations, and logs them.
    /// All game state changes should flow through this processor for auditability.
    ///
    /// Usage:
    ///   CommandProcessor.Instance.Execute(command);
    ///   CommandProcessor.Instance.ExecuteAll(commands);
    /// </summary>
    public partial class CommandProcessor : MonoBehaviour
    {
        private static CommandProcessor _instance;
        public static CommandProcessor Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<CommandProcessor>();
                }
                return _instance;
            }
        }

        [SerializeField] private bool enableLogging = true;

        private int _sequenceCounter;
        private readonly CommandLog _log = new CommandLog();
        private readonly CommandHandlerRegistry _handlers = new CommandHandlerRegistry();
        private bool _builtInsRegistered;

        /// <summary>Read-only access to the command log for replay/verification.</summary>
        public CommandLog Log => _log;

        /// <summary>Fired after each command is executed. Useful for debug UI.</summary>
        public event Action<GameCommand> OnCommandExecuted;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
            EnsureBuiltInHandlers();
        }

        /// <summary>
        /// Register the handlers for the engine's built-in command types. Idempotent, and also
        /// invoked lazily on first Execute so the processor works even if used without Awake
        /// (e.g. in tests). Games add their own command kinds via <see cref="RegisterHandler"/>.
        /// </summary>
        private void EnsureBuiltInHandlers()
        {
            if (_builtInsRegistered) return;
            _builtInsRegistered = true;

            _handlers.Register(CommandTypes.ModifyProperty, ApplyModifyProperty);

            // IncrementCounter is observed by StatusManager.BattleCounter via OnCommandExecuted;
            // it intentionally performs no direct state mutation here (log-only, as before).
            _handlers.Register(CommandTypes.IncrementCounter, _ => { });
        }

        /// <summary>
        /// Register (or replace) the handler that applies a command type's mutation. This is how
        /// games extend the command vocabulary without editing the engine. The command is always
        /// logged regardless of whether a handler exists, so replay/audit stays complete.
        /// </summary>
        public void RegisterHandler(string commandType, Action<GameCommand> handler)
        {
            _handlers.Register(commandType, handler);
        }

        /// <summary>Remove a previously registered command handler. Returns true if one was removed.</summary>
        public bool UnregisterHandler(string commandType)
        {
            return _handlers.Unregister(commandType);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>Reset the processor for a new battle. Clears log and resets sequence.</summary>
        public void Reset()
        {
            _sequenceCounter = 0;
            _log.Clear();
        }

        /// <summary>Execute a single command: apply mutation, assign sequence number, log it.</summary>
        public GameCommand Execute(GameCommand command)
        {
            EnsureBuiltInHandlers();
            var sequenced = command.WithSequenceNumber(_sequenceCounter++);
            ApplyMutation(sequenced);
            _log.Append(sequenced);

            if (enableLogging)
            {
                DealLogger.Log(LogCategory.GameLogic, sequenced.ToString());
            }

            OnCommandExecuted?.Invoke(sequenced);
            return sequenced;
        }

        /// <summary>Execute multiple commands in order.</summary>
        public void ExecuteAll(IEnumerable<GameCommand> commands)
        {
            foreach (var cmd in commands)
            {
                Execute(cmd);
            }
        }

        /// <summary>
        /// Apply the actual state mutation described by a command by dispatching to its registered
        /// handler. This is the ONLY place where game state is mutated by commands. The command has
        /// logged unconditionally by Execute regardless of the handler set, so an unhandled type
        /// does not lose replay history — it just performs no mutation (and warns, since in an open
        /// system that usually signals a missing handler registration).
        /// </summary>
        private void ApplyMutation(GameCommand cmd)
        {
            if (_handlers.TryGet(cmd.Type, out var handler))
            {
                handler(cmd);
                return;
            }

            DealLogger.LogWarning(LogCategory.GameLogic,
                $"CommandProcessor: no handler registered for command type '{cmd.Type}'");
        }

        // ── Property floors ──────────────────────────────────────────────
        // Per-property minimum values enforced on every ModifyProperty execution
        // (e.g. the game floors "Multiplier" at 1 so stacked -MULT effects can never
        // drive the final score negative). Registered by the game layer at battle
        // init; part of command-execution semantics, so replaying the same command
        // stream with the same registration yields identical results.
        private static readonly Dictionary<string, int> _propertyFloors =
            new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Register (or update) a minimum value for an Int property.</summary>
        public static void SetPropertyFloor(string propertyName, int minValue)
            => _propertyFloors[propertyName] = minValue;

        /// <summary>Remove all registered floors (battle teardown / tests).</summary>
        public static void ClearPropertyFloors() => _propertyFloors.Clear();

        /// <summary>Clamp a value to the property's registered floor (identity when none).</summary>
        public static int ClampToFloor(string propertyName, int value)
            => _propertyFloors.TryGetValue(propertyName, out var floor) && value < floor
                ? floor : value;

        private void ApplyModifyProperty(GameCommand cmd)
        {
            var holder = FindCardHolderById(cmd.TargetId);
            if (holder == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic,
                    $"CommandProcessor: CardHolder not found for targetId={cmd.TargetId}");
                return;
            }

            var property = holder.GetCustomProperty(cmd.Key);
            if (property == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic,
                    $"CommandProcessor: Property '{cmd.Key}' not found on holder");
                return;
            }

            if (property.type != GlobalEnum.PropertyType.Int)
            {
                DealLogger.LogWarning(LogCategory.GameLogic,
                    $"CommandProcessor: Property '{cmd.Key}' is not Int type");
                return;
            }

            var current = (int)property.value;
            var newValue = NumberModifyMath.Apply(current, cmd.Operation, cmd.Value);

            int clamped = ClampToFloor(cmd.Key, newValue);
            if (clamped != newValue)
            {
                DealLogger.Log(LogCategory.GameLogic,
                    $"CommandProcessor: '{cmd.Key}' floored {newValue} -> {clamped} " +
                    $"(op {cmd.Operation} {cmd.Value} on {current})");
                newValue = clamped;
            }

            holder.SetCustomProperty(cmd.Key, new GenericProperty
            {
                type = GlobalEnum.PropertyType.Int,
                value = newValue
            });
        }

        /// <summary>
        /// Find a CardHolder by its unique network ID.
        /// Searches system decks, player decks, and tiles.
        /// </summary>
        private CardHolder FindCardHolderById(int targetId)
        {
            var engine = DealEngine.Instance;
            if (engine == null) return null;

            // Search system decks
            if (engine.ActiveSystemDeckArray != null)
            {
                foreach (var deck in engine.ActiveSystemDeckArray)
                {
                    if (deck != null && NetworkEventSystem.GetUniqueId(deck) == targetId)
                        return deck;
                }
            }

            // Search player decks
            if (engine.PlayerDeckArray != null)
            {
                foreach (var playerDecks in engine.PlayerDeckArray)
                {
                    if (playerDecks == null) continue;
                    foreach (var deck in playerDecks)
                    {
                        if (deck != null && NetworkEventSystem.GetUniqueId(deck) == targetId)
                            return deck;
                    }
                }
            }

            // Search system tiles
            if (engine.ActiveSystemTileArray != null)
            {
                foreach (var tile in engine.ActiveSystemTileArray)
                {
                    if (tile != null && NetworkEventSystem.GetUniqueId(tile) == targetId)
                        return tile;
                }
            }

            return null;
        }
    }
}
