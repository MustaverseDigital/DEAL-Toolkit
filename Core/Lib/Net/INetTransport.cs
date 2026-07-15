using System;

namespace Mustaverse.DEAL.Net
{
    /// <summary>
    /// Who arbitrates network decisions for a session. <see cref="Local"/> is the loopback / offline
    /// path (this client arbitrates locally), <see cref="Host"/> owns a room and arbitrates, and
    /// <see cref="Remote"/> is a non-authoritative peer that only sends intents.
    /// </summary>
    public enum NetAuthority
    {
        /// <summary>Loopback / offline: this client arbitrates locally.</summary>
        Local,

        /// <summary>This client owns the room/pair and arbitrates (host / master).</summary>
        Host,

        /// <summary>A remote authority arbitrates; this client only sends intents.</summary>
        Remote
    }

    /// <summary>
    /// The single transport seam every gameplay consumer depends on — a typed-intent channel. The
    /// loopback transport and any remote/Photon driver implement this identical surface, so swapping
    /// single-player, hot-seat, and online is one DI swap with no consumer changes ("loopback ↔ remote
    /// parity"). The contract carries small, serializable per-phase <em>intents</em> (never per-frame
    /// state) and surfaces them back as events from all seats — including the local echo of the
    /// sender's own intent, so every client re-derives identical state from the same intent stream.
    ///
    /// Generalized from a shipping game's phase-named verbs (its <c>SendGrabClaim</c>/<c>SendArrangeOrder</c>
    /// + matching events) to a generic <see cref="Send{TIntent}"/> / <see cref="On{TIntent}"/> channel,
    /// so DEAL bakes in no game vocabulary. A game defines its own intent types and registers handlers
    /// for them. Unity-free.
    /// </summary>
    public interface INetTransport
    {
        /// <summary>Who arbitrates: Local (loopback), Host, or Remote.</summary>
        NetAuthority Authority { get; }

        /// <summary>Stable id of the local player in the current session.</summary>
        string LocalPlayerId { get; }

        /// <summary>
        /// Broadcast a per-phase intent. It is delivered to every seat's matching
        /// <see cref="On{TIntent}"/> handler — including this sender's own (the local echo the seam
        /// guarantees). <typeparamref name="TIntent"/> should be small and serializable.
        /// </summary>
        void Send<TIntent>(TIntent intent);

        /// <summary>
        /// Subscribe to intents of type <typeparamref name="TIntent"/> arriving from any seat. Returns a
        /// handle; dispose it to unsubscribe. Multiple handlers per type are allowed.
        /// </summary>
        IDisposable On<TIntent>(Action<TIntent> handler);
    }
}
