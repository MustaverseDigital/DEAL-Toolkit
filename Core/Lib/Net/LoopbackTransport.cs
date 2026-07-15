using System;
using System.Collections.Generic;

namespace Mustaverse.DEAL.Net
{
    /// <summary>
    /// An in-process channel that connects one or more <see cref="LoopbackTransport"/> endpoints. A
    /// <see cref="LoopbackTransport.Send{TIntent}"/> on any joined endpoint is delivered to the matching
    /// handlers on <em>every</em> joined endpoint (including the sender). One transport on its own bus
    /// models single-process echo; two transports on a shared bus model two networked clients with
    /// zero latency — the headless "loopback ↔ remote parity" test/DX harness.
    /// </summary>
    public sealed class LoopbackBus
    {
        private readonly List<LoopbackTransport> _endpoints = new List<LoopbackTransport>();

        internal void Join(LoopbackTransport endpoint)
        {
            if (!_endpoints.Contains(endpoint)) _endpoints.Add(endpoint);
        }

        internal void Leave(LoopbackTransport endpoint) => _endpoints.Remove(endpoint);

        /// <summary>Number of connected endpoints.</summary>
        public int EndpointCount => _endpoints.Count;

        internal void Broadcast<TIntent>(TIntent intent)
        {
            // Snapshot so a handler that joins/leaves or sends during dispatch can't mutate the loop.
            var snapshot = _endpoints.ToArray();
            foreach (var endpoint in snapshot) endpoint.Deliver(intent);
        }
    }

    /// <summary>
    /// The default <see cref="INetTransport"/>: a single-process, zero-latency, in-memory transport that
    /// lets the whole turn/round loop run offline (e.g. against bot seats) with no real networking. It is
    /// the DI sibling of any remote/Photon driver — gameplay depends only on <see cref="INetTransport"/>,
    /// so choosing single-player vs online is the single swap of which transport is constructed.
    ///
    /// Decoupled from any game types (the shipping original carried the game's matchmaker/room/clock and
    /// pairing types; those lift separately). This is the pure intent channel: <see cref="Send{TIntent}"/>
    /// broadcasts via the shared <see cref="LoopbackBus"/> to all seats' <see cref="On{TIntent}"/> handlers.
    /// Unity-free and fully headless-testable.
    /// </summary>
    public sealed class LoopbackTransport : INetTransport
    {
        private readonly LoopbackBus _bus;
        private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();

        /// <summary>
        /// Create a loopback transport. With no <paramref name="bus"/> it gets its own (single-process
        /// echo); pass a shared bus to connect multiple endpoints as in-process "clients".
        /// </summary>
        public LoopbackTransport(
            string localPlayerId = "local",
            NetAuthority authority = NetAuthority.Local,
            LoopbackBus bus = null)
        {
            LocalPlayerId = string.IsNullOrEmpty(localPlayerId) ? "local" : localPlayerId;
            Authority = authority;
            _bus = bus ?? new LoopbackBus();
            _bus.Join(this);
        }

        /// <inheritdoc />
        public NetAuthority Authority { get; }

        /// <inheritdoc />
        public string LocalPlayerId { get; }

        /// <summary>The bus this transport is connected to (shared across endpoints to simulate peers).</summary>
        public LoopbackBus Bus => _bus;

        /// <inheritdoc />
        public void Send<TIntent>(TIntent intent) => _bus.Broadcast(intent);

        /// <inheritdoc />
        public IDisposable On<TIntent>(Action<TIntent> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            var type = typeof(TIntent);
            if (!_handlers.TryGetValue(type, out var list))
            {
                list = new List<Delegate>();
                _handlers[type] = list;
            }
            list.Add(handler);
            return new Subscription(list, handler);
        }

        /// <summary>Disconnect this endpoint from its bus (e.g. between battles).</summary>
        public void Disconnect() => _bus.Leave(this);

        // Called by the bus for each broadcast intent; fires this endpoint's matching handlers.
        internal void Deliver<TIntent>(TIntent intent)
        {
            if (!_handlers.TryGetValue(typeof(TIntent), out var list) || list.Count == 0) return;
            // Snapshot so a handler that unsubscribes mid-dispatch doesn't disturb the loop.
            var snapshot = list.ToArray();
            foreach (var d in snapshot) ((Action<TIntent>)d).Invoke(intent);
        }

        private sealed class Subscription : IDisposable
        {
            private List<Delegate> _list;
            private Delegate _handler;

            public Subscription(List<Delegate> list, Delegate handler)
            {
                _list = list;
                _handler = handler;
            }

            public void Dispose()
            {
                if (_list == null) return;
                _list.Remove(_handler);
                _list = null;
                _handler = null;
            }
        }
    }
}
