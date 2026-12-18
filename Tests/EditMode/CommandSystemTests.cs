using System;
using NUnit.Framework;
using Mustaverse.DEAL.Command;
using Mustaverse.DEAL.FSM;
namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Phase 1 verification: GameCommand immutability, CommandLog, factories,
    /// and the open command-handler registry (A1 — open command vocabulary).
    /// </summary>
    public class CommandSystemTests
    {
        [Test]
        public void GameCommand_FactoryModifyProperty_SetsFields()
        {
            var cmd = GameCommand.ModifyProperty(10, "BaseScore", NumberModifyType.Add, 50, 1);
            Assert.AreEqual(CommandTypes.ModifyProperty, cmd.Type);
            Assert.AreEqual(10, cmd.TargetId);
            Assert.AreEqual("BaseScore", cmd.Key);
            Assert.AreEqual(NumberModifyType.Add, cmd.Operation);
            Assert.AreEqual(50, cmd.Value);
            Assert.AreEqual(1, cmd.SourceId);
            Assert.AreEqual(-1, cmd.SequenceNumber);
        }
        [Test]
        public void GameCommand_FactoryIncrementCounter_SetsFields()
        {
            var cmd = GameCommand.IncrementCounter("flush_count", 3, 42);
            Assert.AreEqual(CommandTypes.IncrementCounter, cmd.Type);
            Assert.AreEqual("flush_count", cmd.Key);
            Assert.AreEqual(3, cmd.Value);
            Assert.AreEqual(42, cmd.SourceId);
        }
        [Test]
        public void GameCommand_FactoryTransfer_SetsFields()
        {
            var cmd = GameCommand.Transfer(CommandTypes.DrawCard, 5, 99, 0);
            Assert.AreEqual(CommandTypes.DrawCard, cmd.Type);
            Assert.AreEqual(5, cmd.TargetId);
            Assert.AreEqual(99, cmd.Value);
        }
        [Test]
        public void GameCommand_WithSequenceNumber_PreservesFields()
        {
            var original = GameCommand.ModifyProperty(1, "Multiplier", NumberModifyType.Multiply, 2, 0);
            var sequenced = original.WithSequenceNumber(7);
            Assert.AreEqual(-1, original.SequenceNumber);
            Assert.AreEqual(7, sequenced.SequenceNumber);
            Assert.AreEqual(original.Type, sequenced.Type);
            Assert.AreEqual(original.TargetId, sequenced.TargetId);
            Assert.AreEqual(original.Key, sequenced.Key);
            Assert.AreEqual(original.Operation, sequenced.Operation);
            Assert.AreEqual(original.Value, sequenced.Value);
            Assert.AreEqual(original.SourceId, sequenced.SourceId);
        }
        [Test]
        public void GameCommand_ToString_ContainsKeyInfo()
        {
            var cmd = GameCommand.ModifyProperty(10, "BaseScore", NumberModifyType.Add, 50, 1)
                .WithSequenceNumber(3);
            string str = cmd.ToString();
            Assert.IsTrue(str.Contains("#3"));
            Assert.IsTrue(str.Contains("ModifyProperty"));
            Assert.IsTrue(str.Contains("BaseScore"));
        }
        [Test]
        public void CommandTypes_BuiltInKeys_HaveStableWireValues()
        {
            // The discriminator strings are part of the serialized CommandLog / replay format.
            // Locking them guards against an accidental rename silently breaking replay/anti-cheat.
            Assert.AreEqual("ModifyProperty", CommandTypes.ModifyProperty);
            Assert.AreEqual("IncrementCounter", CommandTypes.IncrementCounter);
            Assert.AreEqual("TransferCard", CommandTypes.TransferCard);
            Assert.AreEqual("DrawCard", CommandTypes.DrawCard);
            Assert.AreEqual("DiscardCard", CommandTypes.DiscardCard);
            Assert.AreEqual("RevealCard", CommandTypes.RevealCard);
            Assert.AreEqual("ApplyStatus", CommandTypes.ApplyStatus);
            Assert.AreEqual("RemoveStatus", CommandTypes.RemoveStatus);
        }
        [Test]
        public void CommandLog_StartsEmpty()
        {
            var log = new CommandLog();
            Assert.AreEqual(0, log.Count);
            Assert.IsNotNull(log.Entries);
        }
        [Test]
        public void CommandLog_Clear_ResetsCount()
        {
            var log = new CommandLog();
            log.Clear();
            Assert.AreEqual(0, log.Count);
        }
        [Test]
        public void CommandLog_GetByType_ReturnsEmptyForNoMatches()
        {
            var log = new CommandLog();
            Assert.AreEqual(0, log.GetByType(CommandTypes.DrawCard).Count);
            Assert.AreEqual(0, log.GetByType(CommandTypes.ModifyProperty).Count);
        }
        [Test]
        public void CommandLog_Dump_ContainsHeader()
        {
            var log = new CommandLog();
            var dump = log.Dump();
            Assert.IsTrue(dump.Contains("CommandLog"));
            Assert.IsTrue(dump.Contains("0 entries"));
        }

        // ---- CommandHandlerRegistry (A1) ----

        [Test]
        public void Registry_StartsEmpty_AndLookupMisses()
        {
            var registry = new CommandHandlerRegistry();
            Assert.AreEqual(0, registry.Count);
            Assert.IsFalse(registry.Has(CommandTypes.ModifyProperty));
            Assert.IsFalse(registry.TryGet(CommandTypes.ModifyProperty, out var handler));
            Assert.IsNull(handler);
        }
        [Test]
        public void Registry_Register_ThenTryGet_ReturnsHandler()
        {
            var registry = new CommandHandlerRegistry();
            Action<GameCommand> h = _ => { };
            registry.Register("CustomVerb", h);
            Assert.AreEqual(1, registry.Count);
            Assert.IsTrue(registry.Has("CustomVerb"));
            Assert.IsTrue(registry.TryGet("CustomVerb", out var got));
            Assert.AreSame(h, got);
        }
        [Test]
        public void Registry_RegisteredHandler_RunsOnInvoke()
        {
            var registry = new CommandHandlerRegistry();
            int observed = -1;
            registry.Register("CustomVerb", cmd => observed = cmd.Value);
            registry.TryGet("CustomVerb", out var handler);
            handler(new GameCommand("CustomVerb", 0, null, NumberModifyType.Add, 77, 0));
            Assert.AreEqual(77, observed);
        }
        [Test]
        public void Registry_Register_ReplacesExistingHandler()
        {
            var registry = new CommandHandlerRegistry();
            Action<GameCommand> first = _ => { };
            Action<GameCommand> second = _ => { };
            registry.Register("Verb", first);
            registry.Register("Verb", second);
            Assert.AreEqual(1, registry.Count);
            registry.TryGet("Verb", out var got);
            Assert.AreSame(second, got);
        }
        [Test]
        public void Registry_Unregister_RemovesHandler()
        {
            var registry = new CommandHandlerRegistry();
            registry.Register("Verb", _ => { });
            Assert.IsTrue(registry.Unregister("Verb"));
            Assert.IsFalse(registry.Has("Verb"));
            Assert.IsFalse(registry.Unregister("Verb"));
        }
        [Test]
        public void Registry_Register_RejectsNullOrEmptyKeyAndNullHandler()
        {
            var registry = new CommandHandlerRegistry();
            Assert.Throws<ArgumentException>(() => registry.Register("", _ => { }));
            Assert.Throws<ArgumentException>(() => registry.Register(null, _ => { }));
            Assert.Throws<ArgumentNullException>(() => registry.Register("Verb", null));
        }
        [Test]
        public void Registry_LookupIsOrdinal_AndNullSafe()
        {
            var registry = new CommandHandlerRegistry();
            registry.Register("Verb", _ => { });
            Assert.IsFalse(registry.Has("verb")); // case-sensitive ordinal match
            Assert.IsFalse(registry.Has(null));
            Assert.IsFalse(registry.TryGet(null, out _));
            Assert.IsFalse(registry.Unregister(null));
        }
        [Test]
        public void Registry_Clear_RemovesAll()
        {
            var registry = new CommandHandlerRegistry();
            registry.Register("A", _ => { });
            registry.Register("B", _ => { });
            registry.Clear();
            Assert.AreEqual(0, registry.Count);
        }

        // ─── Property floors (score minimums, e.g. Multiplier >= 1) ─────

        [Test]
        public void PropertyFloor_ClampsBelowFloor()
        {
            CommandProcessor.ClearPropertyFloors();
            CommandProcessor.SetPropertyFloor("Multiplier", 1);
            Assert.AreEqual(1, CommandProcessor.ClampToFloor("Multiplier", -14));
            Assert.AreEqual(1, CommandProcessor.ClampToFloor("Multiplier", 0));
            Assert.AreEqual(1, CommandProcessor.ClampToFloor("Multiplier", 1));
            Assert.AreEqual(7, CommandProcessor.ClampToFloor("Multiplier", 7));
            CommandProcessor.ClearPropertyFloors();
        }

        [Test]
        public void PropertyFloor_UnregisteredKey_Identity()
        {
            CommandProcessor.ClearPropertyFloors();
            Assert.AreEqual(-99, CommandProcessor.ClampToFloor("Multiplier", -99));
            Assert.AreEqual(-5, CommandProcessor.ClampToFloor("BaseScore", -5));
        }

        [Test]
        public void PropertyFloor_ReRegistrationOverwrites()
        {
            CommandProcessor.ClearPropertyFloors();
            CommandProcessor.SetPropertyFloor("Multiplier", 1);
            CommandProcessor.SetPropertyFloor("Multiplier", 3);
            Assert.AreEqual(3, CommandProcessor.ClampToFloor("Multiplier", 2));
            CommandProcessor.ClearPropertyFloors();
        }

    }
}
