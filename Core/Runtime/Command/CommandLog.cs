using System;
using System.Collections.Generic;
using System.Text;

namespace Mustaverse.DEAL.Command
{
    /// <summary>
    /// Append-only ordered log of executed GameCommands.
    /// Used for replay, verification, and anti-cheat:
    /// - Server can replay the log with the same RNG seed to verify final score
    /// - PVP clients can exchange logs for state synchronization
    /// - Post-game replay / spectator mode
    /// </summary>
    public class CommandLog
    {
        private readonly List<GameCommand> _entries = new List<GameCommand>();

        /// <summary>Number of commands in the log.</summary>
        public int Count => _entries.Count;

        /// <summary>Read-only access to all logged commands.</summary>
        public IReadOnlyList<GameCommand> Entries => _entries;

        /// <summary>Append a command to the log. Called by CommandProcessor after execution.</summary>
        internal void Append(GameCommand command)
        {
            _entries.Add(command);
        }

        /// <summary>Clear all entries. Called at battle start.</summary>
        public void Clear()
        {
            _entries.Clear();
        }

        /// <summary>Get all commands of a specific type (ordinal string match; see <see cref="CommandTypes"/>).</summary>
        public List<GameCommand> GetByType(string type)
        {
            var result = new List<GameCommand>();
            for (int i = 0; i < _entries.Count; i++)
            {
                if (string.Equals(_entries[i].Type, type, StringComparison.Ordinal))
                    result.Add(_entries[i]);
            }
            return result;
        }

        /// <summary>Dump the log as a human-readable string (for debugging).</summary>
        public string Dump()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"CommandLog ({_entries.Count} entries):");
            for (int i = 0; i < _entries.Count; i++)
            {
                sb.AppendLine($"  {_entries[i]}");
            }
            return sb.ToString();
        }
    }
}
