using System;
using System.Collections.Generic;
using NUnit.Framework;
using Mustaverse.DEAL.Seats;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// B1 verification: the input seam — IPlayerInput (generic RequestDecision), DelegatePlayerInput
    /// (policy-backed seat), and SeatRegistry (local/bot/remote treated identically). Pure, no scene.
    /// </summary>
    public class InputSeamTests
    {
        // Game-defined decision contexts (the kind DEAL no longer bakes in).
        private readonly struct PickContext
        {
            public readonly IReadOnlyList<int> Options;
            public PickContext(IReadOnlyList<int> options) { Options = options; }
        }

        // A local seat that defers its commit until the "player" acts.
        private sealed class DeferredSeat : IPlayerInput
        {
            private Action<int> _pending;
            public void RequestDecision<TContext, TResult>(TContext context, Action<TResult> commit)
            {
                // Only knows how to answer PickContext -> int; stores the commit for later.
                _pending = commit as Action<int>;
            }
            public void PlayerPicks(int index) { _pending?.Invoke(index); _pending = null; }
        }

        [Test]
        public void DelegatePlayerInput_DispatchesToRegisteredHandler()
        {
            var seat = new DelegatePlayerInput()
                .On<PickContext, int>(ctx => ctx.Options.Count - 1); // policy: pick the last option

            int chosen = -1;
            seat.RequestDecision<PickContext, int>(new PickContext(new[] { 5, 6, 7 }), r => chosen = r);
            Assert.AreEqual(2, chosen);
        }

        [Test]
        public void DelegatePlayerInput_CommitsSynchronously()
        {
            var seat = new DelegatePlayerInput().On<PickContext, int>(_ => 0);
            bool committed = false;
            seat.RequestDecision<PickContext, int>(new PickContext(new[] { 1 }), _ => committed = true);
            Assert.IsTrue(committed, "bot/remote seats commit synchronously");
        }

        [Test]
        public void DelegatePlayerInput_MissingHandler_Throws()
        {
            var seat = new DelegatePlayerInput();
            Assert.Throws<InvalidOperationException>(() =>
                seat.RequestDecision<PickContext, int>(new PickContext(new[] { 1 }), _ => { }));
        }

        [Test]
        public void DelegatePlayerInput_On_RejectsNull_AndRemoveWorks()
        {
            var seat = new DelegatePlayerInput();
            Assert.Throws<ArgumentNullException>(() => seat.On<PickContext, int>(null));
            seat.On<PickContext, int>(_ => 9);
            Assert.IsTrue(seat.Remove<PickContext>());
            Assert.IsFalse(seat.Remove<PickContext>());
        }

        [Test]
        public void DelegatePlayerInput_TryRequestDecision_TrueWhenHandled_FalseWhenNot()
        {
            var seat = new DelegatePlayerInput().On<PickContext, int>(_ => 1);

            int chosen = -1;
            bool handled = seat.TryRequestDecision<PickContext, int>(new PickContext(new[] { 0, 1 }), r => chosen = r);
            Assert.IsTrue(handled);
            Assert.AreEqual(1, chosen);

            // No handler registered for (PickContext -> string): returns false, does not throw, does not commit.
            bool committed = false;
            bool handled2 = seat.TryRequestDecision<PickContext, string>(new PickContext(new[] { 0 }), _ => committed = true);
            Assert.IsFalse(handled2);
            Assert.IsFalse(committed);
        }

        [Test]
        public void DeferredSeat_CommitsAfterInteraction()
        {
            IPlayerInput seat = new DeferredSeat();
            int chosen = -1;
            seat.RequestDecision<PickContext, int>(new PickContext(new[] { 0, 1, 2 }), r => chosen = r);
            Assert.AreEqual(-1, chosen, "local seat has not committed yet");
            ((DeferredSeat)seat).PlayerPicks(1);
            Assert.AreEqual(1, chosen, "commit arrives after the player acts");
        }

        [Test]
        public void SeatRegistry_BindLookupUnbindClear()
        {
            var registry = new SeatRegistry();
            IPlayerInput human = new DeferredSeat();
            IPlayerInput bot = new DelegatePlayerInput().On<PickContext, int>(_ => 0);

            registry.Bind("p1", human);
            registry.Bind("p2", bot);
            Assert.AreEqual(2, registry.Count);
            Assert.AreSame(human, registry.For("p1"));
            Assert.AreSame(bot, registry.For("p2"));
            Assert.IsTrue(registry.Has("p1"));
            Assert.IsTrue(registry.TryGet("p2", out var got) && ReferenceEquals(got, bot));

            Assert.IsTrue(registry.Unbind("p1"));
            Assert.IsFalse(registry.Has("p1"));
            Assert.Throws<KeyNotFoundException>(() => registry.For("p1"));

            registry.Clear();
            Assert.AreEqual(0, registry.Count);
        }

        [Test]
        public void SeatRegistry_RejectsBadBindings()
        {
            var registry = new SeatRegistry();
            Assert.Throws<ArgumentException>(() => registry.Bind("", new DeferredSeat()));
            Assert.Throws<ArgumentException>(() => registry.Bind(null, new DeferredSeat()));
            Assert.Throws<ArgumentNullException>(() => registry.Bind("p1", null));
            Assert.IsFalse(registry.TryGet(null, out _));
            Assert.IsFalse(registry.Has(null));
        }

        [Test]
        public void SeatRegistry_ControllersTreatSeatsIdentically()
        {
            // A "controller" drives any seat the same way regardless of human/bot.
            var registry = new SeatRegistry();
            registry.Bind("human", new DeferredSeat());
            registry.Bind("bot", new DelegatePlayerInput().On<PickContext, int>(c => c.Options.Count - 1));

            var ctx = new PickContext(new[] { 10, 20, 30 });
            var results = new Dictionary<string, int>();

            foreach (var id in new[] { "human", "bot" })
                registry.For(id).RequestDecision<PickContext, int>(ctx, r => results[id] = r);

            // bot committed synchronously; human is pending until it acts
            Assert.IsTrue(results.ContainsKey("bot"));
            Assert.AreEqual(2, results["bot"]);
            Assert.IsFalse(results.ContainsKey("human"));
        }
    }
}
