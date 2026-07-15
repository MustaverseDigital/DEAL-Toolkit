using System;
using NUnit.Framework;
using Mustaverse.DEAL.Net;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// B2 verification: the transport seam — INetTransport's typed-intent channel and the in-process
    /// LoopbackTransport / LoopbackBus ("loopback ↔ remote parity"). Pure, headless, no scene.
    /// </summary>
    public class NetTransportTests
    {
        // Game-defined intents (the kind DEAL no longer bakes in).
        private readonly struct ClaimIntent { public readonly int Index; public ClaimIntent(int i) { Index = i; } }
        private readonly struct ReadyIntent { public readonly string Who; public ReadyIntent(string w) { Who = w; } }

        [Test]
        public void Defaults_AreLocalAuthority()
        {
            var t = new LoopbackTransport();
            Assert.AreEqual("local", t.LocalPlayerId);
            Assert.AreEqual(NetAuthority.Local, t.Authority);
        }

        [Test]
        public void SingleTransport_EchoesSendBackToOwnHandler()
        {
            var t = new LoopbackTransport();
            int got = -1;
            t.On<ClaimIntent>(c => got = c.Index);
            t.Send(new ClaimIntent(7));
            Assert.AreEqual(7, got, "the seam guarantees a local echo of the sender's own intent");
        }

        [Test]
        public void Delivery_IsTypeRouted()
        {
            var t = new LoopbackTransport();
            int claims = 0, readies = 0;
            t.On<ClaimIntent>(_ => claims++);
            t.On<ReadyIntent>(_ => readies++);
            t.Send(new ClaimIntent(1));
            Assert.AreEqual(1, claims);
            Assert.AreEqual(0, readies, "a ReadyIntent handler must not fire for a ClaimIntent");
        }

        [Test]
        public void MultipleHandlers_SameType_AllFire()
        {
            var t = new LoopbackTransport();
            int a = 0, b = 0;
            t.On<ClaimIntent>(_ => a++);
            t.On<ClaimIntent>(_ => b++);
            t.Send(new ClaimIntent(0));
            Assert.AreEqual(1, a);
            Assert.AreEqual(1, b);
        }

        [Test]
        public void Dispose_Unsubscribes()
        {
            var t = new LoopbackTransport();
            int got = 0;
            var sub = t.On<ClaimIntent>(_ => got++);
            t.Send(new ClaimIntent(1));
            sub.Dispose();
            t.Send(new ClaimIntent(2));
            Assert.AreEqual(1, got, "no delivery after dispose");
        }

        // ─── Two endpoints on a shared bus = two in-process "clients" ────
        [Test]
        public void SharedBus_BroadcastsToAllEndpoints_IncludingSender()
        {
            var bus = new LoopbackBus();
            var clientA = new LoopbackTransport("A", NetAuthority.Host, bus);
            var clientB = new LoopbackTransport("B", NetAuthority.Remote, bus);
            Assert.AreEqual(2, bus.EndpointCount);

            int aGot = -1, bGot = -1;
            clientA.On<ClaimIntent>(c => aGot = c.Index);
            clientB.On<ClaimIntent>(c => bGot = c.Index);

            clientA.Send(new ClaimIntent(42)); // A sends; both A (echo) and B receive
            Assert.AreEqual(42, aGot);
            Assert.AreEqual(42, bGot);
        }

        [Test]
        public void SharedBus_IsBidirectional()
        {
            var bus = new LoopbackBus();
            var a = new LoopbackTransport("A", NetAuthority.Host, bus);
            var b = new LoopbackTransport("B", NetAuthority.Remote, bus);

            string heardByA = null;
            a.On<ReadyIntent>(r => heardByA = r.Who);
            b.Send(new ReadyIntent("B")); // B -> A
            Assert.AreEqual("B", heardByA);
        }

        [Test]
        public void Disconnect_StopsReceiving()
        {
            var bus = new LoopbackBus();
            var a = new LoopbackTransport("A", NetAuthority.Host, bus);
            var b = new LoopbackTransport("B", NetAuthority.Remote, bus);

            int bGot = 0;
            b.On<ClaimIntent>(_ => bGot++);
            a.Send(new ClaimIntent(1));
            Assert.AreEqual(1, bGot);

            b.Disconnect();
            Assert.AreEqual(1, bus.EndpointCount);
            a.Send(new ClaimIntent(2));
            Assert.AreEqual(1, bGot, "a disconnected endpoint receives nothing");
        }

        [Test]
        public void On_RejectsNullHandler()
        {
            var t = new LoopbackTransport();
            Assert.Throws<ArgumentNullException>(() => t.On<ClaimIntent>(null));
        }
    }
}
