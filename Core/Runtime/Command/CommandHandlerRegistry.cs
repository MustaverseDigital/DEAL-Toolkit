using System;
using System.Collections.Generic;

namespace Mustaverse.DEAL.Command
{
    /// <summary>
    /// Open registry mapping a command-type discriminator (<see cref="GameCommand.Type"/>) to the
    /// handler that applies that command's state mutation.
    ///
    /// This is the extension seam for the command vocabulary: the engine registers handlers for
    /// its built-in <see cref="CommandTypes"/>, and games register handlers for their own command
    /// keys — without editing engine code or a closed switch.
    ///
    /// The registry only governs *how* a command mutates state. The append-only CommandLog,
    /// sequence numbering, and execution order are owned by <c>CommandProcessor</c> and are
    /// independent of which handlers are registered — so deterministic replay of the log is
    /// unaffected by the handler set. Lookups use ordinal (culture-invariant) string comparison
    /// for determinism.
    /// </summary>
    public sealed class CommandHandlerRegistry
    {
        private readonly Dictionary<string, Action<GameCommand>> _handlers =
            new Dictionary<string, Action<GameCommand>>(StringComparer.Ordinal);

        /// <summary>Number of registered handlers.</summary>
        public int Count => _handlers.Count;

        /// <summary>
        /// Register (or replace) the handler for a command type. Replacing is allowed so games can
        /// override a built-in handler if they need different semantics.
        /// </summary>
        public void Register(string commandType, Action<GameCommand> handler)
        {
            if (string.IsNullOrEmpty(commandType))
                throw new ArgumentException("commandType must be non-empty", nameof(commandType));
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));
            _handlers[commandType] = handler;
        }

        /// <summary>Remove the handler for a command type. Returns true if one was removed.</summary>
        public bool Unregister(string commandType)
        {
            return commandType != null && _handlers.Remove(commandType);
        }

        /// <summary>True if a handler is registered for the command type.</summary>
        public bool Has(string commandType)
        {
            return commandType != null && _handlers.ContainsKey(commandType);
        }

        /// <summary>Look up the handler for a command type.</summary>
        public bool TryGet(string commandType, out Action<GameCommand> handler)
        {
            if (commandType == null)
            {
                handler = null;
                return false;
            }
            return _handlers.TryGetValue(commandType, out handler);
        }

        /// <summary>Remove all handlers. Used when tearing down / re-initialising a processor.</summary>
        public void Clear()
        {
            _handlers.Clear();
        }
    }
}
