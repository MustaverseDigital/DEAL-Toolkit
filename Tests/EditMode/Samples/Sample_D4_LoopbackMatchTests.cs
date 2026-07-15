using System.Collections.Generic;
using NUnit.Framework;
using Mustaverse.DEAL.Net;
using Mustaverse.DEAL.Seats;
using Mustaverse.DEAL.Determinism;
using Mustaverse.DEAL.Utility;

namespace Mustaverse.DEAL.Tests.Samples
{
    /// <summary>
    /// SAMPLE D4 — Loopback multiplayer with bot + human seats. A deliberately tiny "higher number
    /// wins" 1-round duel, run over the in-process loopback transport with NO real networking, that
    /// proves the whole B workstream composes into a working, deterministic, lockstep MP loop:
    ///
    ///   • B2 transport  — two <see cref="LoopbackTransport"/> endpoints on one <see cref="LoopbackBus"/>
    ///                      behave like two networked clients (intents broadcast to both, incl. sender).
    ///   • B1 input      — each seat is an <see cref="IPlayerInput"/> resolved from a <see cref="SeatRegistry"/>;
    ///                      a bot is a <see cref="DelegatePlayerInput"/> policy, a human a scripted seat —
    ///                      the match loop treats them identically.
    ///   • B3 determinism— bot decisions are seeded via <see cref="IRng"/> (reproducible), and both
    ///                      clients re-derive the SAME outcome from the SAME broadcast intents using a
    ///                      <see cref="BattleBarrier{TResult}"/> to wait for all moves (lockstep).
    ///
    /// This is the artifact a skeptic reads to confirm DEAL's networking/determinism story — headless,
    /// CI-runnable, and built only on the public open seams (no engine fork).
    /// </summary>
    public class Sample_D4_LoopbackMatchTests
    {
        // A per-phase intent broadcast over the transport (small + serializable, as the seam requires).
        private readonly struct MoveIntent
        {
            public readonly string PlayerId;
            public readonly int Value;
            public MoveIntent(string playerId, int value) { PlayerId = playerId; Value = value; }
        }

        // The decision context a seat is handed for its turn (game-defined; DEAL bakes in none).
        private readonly struct TurnContext
        {
            public readonly int Seed;
            public TurnContext(int seed) { Seed = seed; }
        }

        // Pure, deterministic resolution: highest value wins; ties broken by ordinal player id.
        // Identical inputs -> identical winner on every client (the lockstep guarantee).
        private static string ResolveWinner(IReadOnlyList<MoveIntent> moves)
        {
            string winner = null;
            int best = int.MinValue;
            foreach (var m in moves)
            {
                if (m.Value > best || (m.Value == best && string.CompareOrdinal(m.PlayerId, winner) < 0))
                {
                    best = m.Value;
                    winner = m.PlayerId;
                }
            }
            return winner;
        }

        [Test]
        public void TwoClients_OverSharedBus_ReachIdenticalLockstepResult()
        {
            // Two in-process "clients" sharing one bus = loopback ↔ remote parity, zero latency.
            var bus = new LoopbackBus();
            var clientA = new LoopbackTransport("A", NetAuthority.Host, bus);
            var clientB = new LoopbackTransport("B", NetAuthority.Remote, bus);
            Assert.AreEqual(2, bus.EndpointCount);

            // Each client independently collects every broadcast move into its own barrier.
            var barrierA = new BattleBarrier<MoveIntent>(2);
            var barrierB = new BattleBarrier<MoveIntent>(2);
            clientA.On<MoveIntent>(m => barrierA.Submit(m));
            clientB.On<MoveIntent>(m => barrierB.Submit(m));

            const int seed = 12345;

            // Seat A is a seeded bot; seat B is a scripted "human". Both are just IPlayerInput.
            IPlayerInput botSeat = new DelegatePlayerInput()
                .On<TurnContext, int>(ctx => new SeededRNG(ctx.Seed).Next(100));
            IPlayerInput humanSeat = new DelegatePlayerInput()
                .On<TurnContext, int>(_ => 50);

            var seats = new SeatRegistry();
            seats.Bind("A", botSeat);
            seats.Bind("B", humanSeat);

            // Each seat decides, then its client broadcasts the move as an intent.
            seats.For("A").RequestDecision<TurnContext, int>(new TurnContext(seed), v => clientA.Send(new MoveIntent("A", v)));
            seats.For("B").RequestDecision<TurnContext, int>(new TurnContext(seed), v => clientB.Send(new MoveIntent("B", v)));

            // Broadcast delivered both moves to both clients → both barriers complete.
            Assert.IsTrue(barrierA.IsComplete, "client A received both moves");
            Assert.IsTrue(barrierB.IsComplete, "client B received both moves");

            // Both clients independently resolve the SAME winner from the SAME inputs — lockstep.
            string winnerA = ResolveWinner(barrierA.Results);
            string winnerB = ResolveWinner(barrierB.Results);
            Assert.AreEqual(winnerA, winnerB, "both clients agree on the outcome with no per-frame state on the wire");
        }

        [Test]
        public void BotSeat_IsReproducibleFromSeed()
        {
            int DecideWithSeed(int seed)
            {
                int picked = -1;
                new DelegatePlayerInput()
                    .On<TurnContext, int>(ctx => new SeededRNG(ctx.Seed).Next(100))
                    .RequestDecision<TurnContext, int>(new TurnContext(seed), v => picked = v);
                return picked;
            }

            Assert.AreEqual(DecideWithSeed(7), DecideWithSeed(7), "same seed → same bot move (replayable)");
        }

        [Test]
        public void EachClient_SeesEveryMove_InTheSameOrder()
        {
            var bus = new LoopbackBus();
            var a = new LoopbackTransport("A", NetAuthority.Host, bus);
            var b = new LoopbackTransport("B", NetAuthority.Remote, bus);

            var seenByA = new List<string>();
            var seenByB = new List<string>();
            a.On<MoveIntent>(m => seenByA.Add(m.PlayerId));
            b.On<MoveIntent>(m => seenByB.Add(m.PlayerId));

            a.Send(new MoveIntent("A", 1));
            b.Send(new MoveIntent("B", 2));

            CollectionAssert.AreEqual(new[] { "A", "B" }, seenByA);
            CollectionAssert.AreEqual(seenByA, seenByB, "identical intent stream on both clients");
        }
    }
}
