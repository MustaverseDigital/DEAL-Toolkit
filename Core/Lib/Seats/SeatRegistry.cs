using System;
using System.Collections.Generic;

namespace Mustaverse.DEAL.Seats
{
    /// <summary>
    /// Unity-free registry mapping seat ids to <see cref="IPlayerInput"/>, extracted from a shipping
    /// game's input router. Controllers resolve a seat's input by id and drive local, bot, and remote
    /// seats identically, so swapping single-player / hot-seat / online never changes the controllers.
    ///
    /// This is the generic half of that router; the Unity pointer / Input-System adapter that feeds a
    /// local human seat stays a thin game-side component layered on top of this registry.
    /// </summary>
    public sealed class SeatRegistry
    {
        private readonly Dictionary<string, IPlayerInput> _seats =
            new Dictionary<string, IPlayerInput>(StringComparer.Ordinal);

        /// <summary>The bound seat ids.</summary>
        public IReadOnlyCollection<string> SeatIds => _seats.Keys;

        /// <summary>Number of bound seats.</summary>
        public int Count => _seats.Count;

        /// <summary>Bind (or replace) the input for a seat id.</summary>
        public void Bind(string seatId, IPlayerInput input)
        {
            if (string.IsNullOrEmpty(seatId)) throw new ArgumentException("seatId must be non-empty.", nameof(seatId));
            if (input == null) throw new ArgumentNullException(nameof(input));
            _seats[seatId] = input;
        }

        /// <summary>Remove a seat binding. Returns true if one was removed.</summary>
        public bool Unbind(string seatId) => seatId != null && _seats.Remove(seatId);

        /// <summary>The input bound to <paramref name="seatId"/>.</summary>
        /// <exception cref="KeyNotFoundException">If no seat is bound to that id.</exception>
        public IPlayerInput For(string seatId)
        {
            if (seatId != null && _seats.TryGetValue(seatId, out var input)) return input;
            throw new KeyNotFoundException($"No input seat bound for id '{seatId}'.");
        }

        /// <summary>Try to get the input bound to <paramref name="seatId"/>.</summary>
        public bool TryGet(string seatId, out IPlayerInput input)
        {
            if (seatId == null) { input = null; return false; }
            return _seats.TryGetValue(seatId, out input);
        }

        /// <summary>True if a seat is bound to <paramref name="seatId"/>.</summary>
        public bool Has(string seatId) => seatId != null && _seats.ContainsKey(seatId);

        /// <summary>Forget every bound seat (e.g. between battles).</summary>
        public void Clear() => _seats.Clear();
    }
}
