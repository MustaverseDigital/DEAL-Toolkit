using NUnit.Framework;
using Mustaverse.DEAL.Command;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Tests.Samples
{
    /// <summary>
    /// SAMPLE D2 — Custom command kind. A game introduces a brand-new command verb the engine never
    /// defined ("Attach", as in attaching a relic/sticker to a card), registers a handler for it, and
    /// the command dispatch routes to it — proving the anti-cheat command vocabulary is OPEN (A1).
    ///
    /// Before A1, <c>CommandType</c> was a closed enum + closed switch, so a new verb meant forking the
    /// engine. Now the discriminator is an open string and dispatch is a registry, so a game adds verbs
    /// without touching core — while the append-only, replayable command log stays the same flat shape
    /// (the determinism/anti-cheat invariant is preserved). This sample exercises the pure dispatch core
    /// (<see cref="CommandHandlerRegistry"/>); the same registry backs <c>CommandProcessor</c> at runtime.
    /// </summary>
    public class Sample_D2_CustomCommandTests
    {
        // A game-defined command kind, NOT one of the engine's built-in CommandTypes.
        private const string AttachCommand = "Attach";

        [Test]
        public void GameDefinedCommandKind_DispatchesThroughTheOpenRegistry()
        {
            var registry = new CommandHandlerRegistry();

            // The game registers a handler for its own verb — no engine edit.
            int attachedTotal = 0;
            registry.Register(AttachCommand, cmd => attachedTotal += cmd.Value);

            // A command carrying the custom discriminator (same flat, serializable GameCommand shape).
            var cmd = new GameCommand(AttachCommand, targetId: 1, key: "relicSlot",
                operation: NumberModifyType.Add, value: 3, sourceId: 9);

            Assert.AreEqual(AttachCommand, cmd.Type);
            Assert.IsTrue(registry.TryGet(cmd.Type, out var handler), "custom verb is dispatchable");
            handler(cmd);
            Assert.AreEqual(3, attachedTotal, "the game's handler ran for its own command kind");
        }

        [Test]
        public void CustomKind_CoexistsWith_BuiltInVocabulary()
        {
            var registry = new CommandHandlerRegistry();
            registry.Register(AttachCommand, _ => { });
            registry.Register(CommandTypes.ModifyProperty, _ => { });

            // Built-in and game-defined verbs live side by side in the same open registry.
            Assert.IsTrue(registry.Has(CommandTypes.ModifyProperty));
            Assert.IsTrue(registry.Has(AttachCommand));
            Assert.IsFalse(registry.Has("NeverRegistered"));
        }

        [Test]
        public void CommandLog_QueryAcceptsCustomKinds()
        {
            // The append-only log's query API is genre-agnostic: GetByType takes any string discriminator,
            // so a custom command kind is first-class for replay/audit (no closed enum to extend).
            var log = new CommandLog();
            Assert.AreEqual(0, log.GetByType(AttachCommand).Count);
            Assert.AreEqual(0, log.GetByType(CommandTypes.ModifyProperty).Count);
        }
    }
}
