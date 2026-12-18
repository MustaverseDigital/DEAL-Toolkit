using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.FSM.Action;
using Mustaverse.DEAL.FSM.Condition;
using Mustaverse.DEAL.Modifier;
using Mustaverse.DEAL.Scoring;
using Mustaverse.DEAL.Status;
using UnityEngine;
using UnityEngine.TestTools;
using EventType = Mustaverse.DEAL.EventType;
using Object = UnityEngine.Object;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Runs single FSM blocks against a small table built in memory: two seated players with one pile each
    /// and one shared pile. Each test states what a designer expects the block to do.
    /// </summary>
    public class FsmBlockBehaviourTests
    {
        /// <summary> Local-only network: everything belongs to this client; raised events are kept, not dispatched. </summary>
        private sealed class RecordingAdapter : INetworkAdapter
        {
            public readonly List<(EventType type, BasePayload payload)> Raised = new();
            /// <summary> Objects that belong to another device. Everything else is local. </summary>
            public readonly HashSet<GameObject> Remote = new();
            /// <summary> What a card source gets when it asks the network to create a card. </summary>
            public Func<GameObject> Spawn;

            public GameObject Instantiate(string prefabId, Vector3 position, Quaternion rotation) => Spawn?.Invoke();
            public void Destroy(GameObject go) { }
            public void SetCustomProperty(string key, object value) { }
            public void SetCardHolderProperty(CardHolder holder, string key, GenericProperty value) => holder.SetLocalCustomProperty(key, value);
            public void SetPlayerCustomProperty(Avatar avatar, string key, object value) { }
            public object GetCustomProperty(string key) => null;
            public GenericProperty GetCardHolderCustomProperty(CardHolder holder, string key) =>
                holder.CustomProperties.TryGetValue(key, out var value) ? value : null;
            public object GetPlayerCustomProperty(Avatar avatar, string key) => null;
            public void RaiseEvent(EventType eventType, BasePayload data) => Raised.Add((eventType, data));
            public void RPC(MonoBehaviour caller, string methodName, RpcTargetType target, object[] parameters) { }
            public GameObject FindGameObject(int uniqueId) => null;
            public int GetUniqueId(Object target) => 0;
            public bool CheckLocalView(GameObject target) => !Remote.Contains(target);
            public bool IsSameViewOwner(GameObject go1, GameObject go2) => true;
            public void TransferOwnershipToMaster(GameObject go) { }
            public void TransferOwnership(GameObject go, Avatar newOwnerAvatar) { }
            public bool IsMasterClient() => true;
            public bool IsOwnedByMasterClient(GameObject go) => true;
        }

        /// <summary> A pile that records where its cards were sent instead of moving them. </summary>
        private sealed class RecordingDeck : BaseDeck
        {
            public readonly List<(List<BaseCard> cards, CardHolder to)> Transfers = new();

            public override void TransferCards(IEnumerable<BaseCard> cards, CardHolder newOwner) =>
                Transfers.Add((new List<BaseCard>(cards), newOwner));
        }

        private readonly List<Object> _spawned = new();
        private INetworkAdapter _previousAdapter;
        private DealEngine _previousEngine;
        private RecordingAdapter _network;
        private DealEngine _engine;
        private DealFSM _fsm;
        private Avatar[] _players;
        private RecordingDeck[] _piles;
        private RecordingDeck _sharedPile;

        [SetUp]
        public void SetUp()
        {
            _previousAdapter = NetworkEventSystem.NetworkAdapter;
            _network = new RecordingAdapter();
            NetworkEventSystem.NetworkAdapter = _network;

            var engine = _engine = NewObject("Engine").AddComponent<DealEngine>();
            _previousEngine = (DealEngine)EngineInstanceField.GetValue(null);
            EngineInstanceField.SetValue(null, engine);

            _players = new[] { NewObject("Player 0").AddComponent<Avatar>(), NewObject("Player 1").AddComponent<Avatar>() };
            _piles = new[] { NewObject("Pile 0").AddComponent<RecordingDeck>(), NewObject("Pile 1").AddComponent<RecordingDeck>() };
            _sharedPile = NewObject("Shared pile").AddComponent<RecordingDeck>();

            SetField(engine, "avatarList", new List<Avatar>(_players));
            SetField(engine, "playerDeckArray", new[] { new BaseDeck[] { _piles[0] }, new BaseDeck[] { _piles[1] } });
            SetField(engine, "activeSystemDeckArray", new BaseDeck[] { _sharedPile });
            SetField(engine, "localAvatar", _players[0]);

            _fsm = NewObject("DealFSM").AddComponent<DealFSM>();
            SetField(_fsm, "_lastExecutedCards", new List<BaseCard>());
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
            EngineInstanceField.SetValue(null, _previousEngine);
            foreach (var o in _spawned) if (o) Object.DestroyImmediate(o);
            _spawned.Clear();
            // Never leave the recording adapter installed for the next fixture
            NetworkEventSystem.NetworkAdapter = _previousAdapter ?? new DefaultNetworkAdapter();
        }

        // ── Helpers ────────────────────────────────────────────────────────────────

        private static readonly FieldInfo EngineInstanceField =
            typeof(DealEngine).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);

        private GameObject NewObject(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            return go;
        }

        private T NewBlock<T>(params (string field, object value)[] fields) where T : ScriptableObject
        {
            var block = ScriptableObject.CreateInstance<T>();
            _spawned.Add(block);
            foreach (var (field, value) in fields) SetField(block, field, value);
            return block;
        }

        private static void SetField(object target, string name, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field == null) continue;
                field.SetValue(target, value);
                return;
            }
            throw new MissingFieldException(target.GetType().Name, name);
        }

        private static ActionActorParams CurrentPlayer => new ActionActorParams { type = ActionActor.CurrentPlayer };
        private static ActionActorParams OtherPlayer => new ActionActorParams { type = ActionActor.NextPlayer, indexOffset = 1 };
        private static ActionActorParams SharedPile => new ActionActorParams { type = ActionActor.SystemDeck, specificIndex = new[] { 0 } };

        private static GenericProperty Text(string value) => new GenericProperty { type = GlobalEnum.PropertyType.String, value = value };

        private static int IntOn(CardHolder holder, string key) => (int)holder.CustomProperties[key].value;

        // ── Deal Post: take from target (a draw) ───────────────────────────────────

        [Test]
        public void DealPost_TakeFromTarget_MovesThePickedCards_FromThePileThatWasDrawnFrom_ToTheDrawingPlayer()
        {
            var card = NewObject("Card").AddComponent<BaseCard>();
            _sharedPile.CardPickBuffer.Add(card);
            var block = NewBlock<DealPostAction>(("mode", CardMoveMode.TakeFromTarget), ("subjectActorParams", CurrentPlayer), ("targetActorParams", SharedPile));

            block.Execute(_fsm);

            Assert.AreEqual(1, _sharedPile.Transfers.Count, "the cards leave the pile that was drawn from");
            CollectionAssert.AreEqual(new[] { card }, _sharedPile.Transfers[0].cards);
            Assert.AreSame(_piles[0], _sharedPile.Transfers[0].to, "and arrive in the drawing player's pile");
            Assert.IsEmpty(_piles[0].Transfers, "the drawing player's own pile gives nothing away");
            Assert.IsEmpty(_sharedPile.CardPickBuffer, "the pick is used up");
        }

        [Test]
        public void DealPost_TakeFromTarget_TellsTheScreenAboutEachCardItMoved()
        {
            var first = NewObject("Card A").AddComponent<BaseCard>();
            var second = NewObject("Card B").AddComponent<BaseCard>();
            _sharedPile.CardPickBuffer.AddRange(new[] { first, second });
            var block = NewBlock<DealPostAction>(("mode", CardMoveMode.TakeFromTarget), ("subjectActorParams", CurrentPlayer), ("targetActorParams", SharedPile));

            block.Execute(_fsm);

            var shown = _network.Raised.Where(e => e.type == EventType.VIEW_EVENT && e.payload.eventKey == "Card")
                .Select(e => (CardActionData)e.payload.data).ToList();
            CollectionAssert.AreEqual(new[] { first, second }, shown.Select(d => d.card).ToList());
            Assert.IsTrue(shown.All(d => ReferenceEquals(d.targetDeck, _piles[0])), "each card is shown going to the drawing player");
        }

        // ── Compare blocks ─────────────────────────────────────────────────────────

        [Test]
        public void CompareValue_AgainstAnotherValue_IsTrue_WhenTheSelectedComparisonHolds()
        {
            _piles[0].SetCustomProperties("Points", 5);
            _piles[1].SetCustomProperties("Points", 3);
            var larger = NewBlock<CompareValueCondition>(("compareWith", ValueSource.AnotherValue), ("subjectActorParams", CurrentPlayer), ("propertyName", "Points"),
                ("compareType", ComparePatternType.PointLarger), ("controlActorParams", OtherPlayer), ("controlPropertyName", "Points"));
            var smaller = NewBlock<CompareValueCondition>(("compareWith", ValueSource.AnotherValue), ("subjectActorParams", CurrentPlayer), ("propertyName", "Points"),
                ("compareType", ComparePatternType.PointSmaller), ("controlActorParams", OtherPlayer), ("controlPropertyName", "Points"));

            Assert.IsTrue(larger.Verify(_fsm));
            Assert.IsFalse(smaller.Verify(_fsm));
        }

        [Test]
        public void CompareValue_AgainstAnotherValue_IsFalse_InsteadOfFailing_WhenItsOwnSideIsNotANumber()
        {
            LogAssert.ignoreFailingMessages = true;
            _piles[0].SetLocalCustomProperty("Points", Text("five"));
            _piles[1].SetCustomProperties("Points", 3);
            var block = NewBlock<CompareValueCondition>(("compareWith", ValueSource.AnotherValue), ("subjectActorParams", CurrentPlayer), ("propertyName", "Points"),
                ("compareType", ComparePatternType.PointLarger), ("controlActorParams", OtherPlayer), ("controlPropertyName", "Points"));

            var result = true;
            Assert.DoesNotThrow(() => result = block.Verify(_fsm));
            Assert.IsFalse(result);
        }

        [Test]
        public void CompareProperty_GivesThePointToTheLargerSide()
        {
            _piles[0].SetCustomProperties("Points", 5);
            _piles[1].SetCustomProperties("Points", 3);
            _piles[0].SetCustomProperties("Wins", 0);
            _piles[1].SetCustomProperties("Wins", 0);
            var block = NewBlock<AwardPointToWinnerAction>(("subjectActorParams", CurrentPlayer), ("subjectPropertyName", "Points"),
                ("compareType", ComparePatternType.PointLarger), ("controlActorParams", OtherPlayer), ("controlPropertyName", "Points"),
                ("outputPropertyName", "Wins"));

            block.Execute(_fsm);

            Assert.AreEqual(1, IntOn(_piles[0], "Wins"));
            Assert.AreEqual(0, IntOn(_piles[1], "Wins"));
        }

        [Test]
        public void CompareProperty_ScoresNothing_InsteadOfFailing_WhenItsOwnSideIsNotAWholeNumber()
        {
            LogAssert.ignoreFailingMessages = true;
            _piles[0].SetLocalCustomProperty("Points", Text("five"));
            _piles[1].SetCustomProperties("Points", 3);
            _piles[0].SetCustomProperties("Wins", 0);
            _piles[1].SetCustomProperties("Wins", 0);
            var block = NewBlock<AwardPointToWinnerAction>(("subjectActorParams", CurrentPlayer), ("subjectPropertyName", "Points"),
                ("compareType", ComparePatternType.PointLarger), ("controlActorParams", OtherPlayer), ("controlPropertyName", "Points"),
                ("outputPropertyName", "Wins"));

            Assert.DoesNotThrow(() => block.Execute(_fsm));
            Assert.AreEqual(0, IntOn(_piles[0], "Wins"));
            Assert.AreEqual(0, IntOn(_piles[1], "Wins"));
        }

        // ── Change Value ───────────────────────────────────────────────────────────

        private ChangeValueAction ModifyBlock(NumberModifyType how) =>
            NewBlock<ChangeValueAction>(("subjectActorParams", CurrentPlayer), ("propertyName", "Points"),
                ("valueSource", ValueSource.AnotherValue),
                ("refActor", OtherPlayer), ("refActorPropertyName", "Amount"), ("propertyValueAction", how));

        private ChangeValueAction TypedBlock(NumberModifyType how, int amount) =>
            NewBlock<ChangeValueAction>(("subjectActorParams", CurrentPlayer), ("propertyName", "Points"),
                ("propertyValueAction", how), ("propertyValue", amount));

        [TestCase(NumberModifyType.Add, 200, 30, 230)]
        [TestCase(NumberModifyType.Minus, 200, 30, 170)]
        [TestCase(NumberModifyType.Multiply, 200, 3, 600)]
        [TestCase(NumberModifyType.Divide, 200, 3, 66)]
        [TestCase(NumberModifyType.Set, 200, 30, 30)]
        [TestCase(NumberModifyType.ScalePermille, 200, 1500, 300)]
        [TestCase(NumberModifyType.ScalePermille, 5, 1500, 8)]
        public void ChangeValue_ByAnotherValue_AppliesTheSelectedOperation(NumberModifyType how, int start, int amount, int expected)
        {
            _piles[0].SetCustomProperties("Points", start);
            _piles[1].SetCustomProperties("Amount", amount);

            ModifyBlock(how).Execute(_fsm);

            Assert.AreEqual(expected, IntOn(_piles[0], "Points"));
        }

        [Test]
        public void ChangeValue_ByAnotherValue_DividingByZero_LeavesTheValueAlone()
        {
            _piles[0].SetCustomProperties("Points", 200);
            _piles[1].SetCustomProperties("Amount", 0);

            Assert.DoesNotThrow(() => ModifyBlock(NumberModifyType.Divide).Execute(_fsm));
            Assert.AreEqual(200, IntOn(_piles[0], "Points"));
        }

        [TestCase(NumberModifyType.Add, 200, 30, 230)]
        [TestCase(NumberModifyType.Minus, 200, 30, 170)]
        [TestCase(NumberModifyType.Multiply, 200, 3, 600)]
        [TestCase(NumberModifyType.Divide, 200, 3, 66)]
        [TestCase(NumberModifyType.Set, 200, 30, 30)]
        [TestCase(NumberModifyType.ScalePermille, 200, 1500, 300)]
        public void ChangeValue_ByATypedNumber_AppliesTheSelectedOperation(NumberModifyType how, int start, int amount, int expected)
        {
            _piles[0].SetCustomProperties("Points", start);

            TypedBlock(how, amount).Execute(_fsm);

            Assert.AreEqual(expected, IntOn(_piles[0], "Points"));
        }

        [Test]
        public void ChangeValue_ByATypedNumber_DividingByZero_LeavesTheValueAlone()
        {
            _piles[0].SetCustomProperties("Points", 200);

            Assert.DoesNotThrow(() => TypedBlock(NumberModifyType.Divide, 0).Execute(_fsm));
            Assert.AreEqual(200, IntOn(_piles[0], "Points"));
        }

        [Test]
        public void ChangeValue_AValueThatDoesNotExistYet_StartsAtZero_WhicheverWayTheAmountIsGiven()
        {
            _piles[1].SetCustomProperties("Amount", 30);

            TypedBlock(NumberModifyType.Add, 7).Execute(_fsm);
            Assert.AreEqual(7, IntOn(_piles[0], "Points"), "typed number");

            _piles[0].CustomProperties.Remove("Points");
            Assert.DoesNotThrow(() => ModifyBlock(NumberModifyType.Add).Execute(_fsm));
            Assert.AreEqual(30, IntOn(_piles[0], "Points"), "another value");
        }

        [Test]
        public void ChangeValue_WhenTheOtherValueIsMissing_LeavesTheValueAlone_InsteadOfFailing()
        {
            LogAssert.ignoreFailingMessages = true;
            _piles[0].SetCustomProperties("Points", 200);

            Assert.DoesNotThrow(() => ModifyBlock(NumberModifyType.Add).Execute(_fsm));
            Assert.AreEqual(200, IntOn(_piles[0], "Points"));
        }

        [Test]
        public void ChangeValue_SetFromAnotherValue_CopiesText_AndCreatesTheValue()
        {
            _piles[1].SetLocalCustomProperty("Amount", Text("hearts"));

            ModifyBlock(NumberModifyType.Set).Execute(_fsm);

            var copied = _piles[0].CustomProperties["Points"];
            Assert.AreEqual(GlobalEnum.PropertyType.String, copied.type);
            Assert.AreEqual("hearts", copied.value);
            Assert.AreNotSame(_piles[1].CustomProperties["Amount"], copied, "a copy, so later changes to one side do not reach the other");
        }

        [Test]
        public void ChangeValue_ADecimal_UsesTheTypedDecimal()
        {
            _piles[0].SetLocalCustomProperty("Time", new GenericProperty { type = GlobalEnum.PropertyType.Float, value = 10f });
            var block = NewBlock<ChangeValueAction>(("subjectActorParams", CurrentPlayer), ("propertyName", "Time"),
                ("propertyValueAction", NumberModifyType.Minus), ("numberKind", ValueNumberKind.Decimal), ("decimalValue", 2.5f));

            block.Execute(_fsm);

            Assert.AreEqual(7.5f, (float)_piles[0].CustomProperties["Time"].value);
        }

        [Test]
        public void ChangeValue_AWholeAmountOnADecimalValue_IsRefused_AndTheValueStays()
        {
            LogAssert.ignoreFailingMessages = true;
            _piles[0].SetLocalCustomProperty("Points", new GenericProperty { type = GlobalEnum.PropertyType.Float, value = 10f });

            Assert.DoesNotThrow(() => TypedBlock(NumberModifyType.Add, 5).Execute(_fsm));
            Assert.AreEqual(10f, (float)_piles[0].CustomProperties["Points"].value);
        }

        // ── Compare Value: typed number ────────────────────────────────────────────

        [Test]
        public void CompareValue_AgainstATypedNumber_ChecksEveryChosenPile_AndAMissingValueFails()
        {
            LogAssert.ignoreFailingMessages = true;
            var everyone = new ActionActorParams { type = ActionActor.AllPlayer };
            var atLeastThree = NewBlock<CompareValueCondition>(("subjectActorParams", everyone), ("propertyName", "Points"),
                ("compareType", ComparePatternType.PointLarger | ComparePatternType.PointEqual), ("propertyValue", 3));

            _piles[0].SetCustomProperties("Points", 5);
            Assert.IsFalse(atLeastThree.Verify(_fsm), "the second pile has no such value yet");

            _piles[1].SetCustomProperties("Points", 3);
            Assert.IsTrue(atLeastThree.Verify(_fsm));

            _piles[1].SetCustomProperties("Points", 2);
            Assert.IsFalse(atLeastThree.Verify(_fsm), "one pile below the number is enough to fail");
        }

        [Test]
        public void CompareValue_AgainstATypedDecimal_ComparesDecimals()
        {
            _piles[0].SetLocalCustomProperty("Time", new GenericProperty { type = GlobalEnum.PropertyType.Float, value = 0f });
            var timeIsUp = NewBlock<CompareValueCondition>(("subjectActorParams", CurrentPlayer), ("propertyName", "Time"),
                ("compareType", ComparePatternType.PointSmaller | ComparePatternType.PointEqual),
                ("numberKind", ValueNumberKind.Decimal), ("decimalValue", 0f));

            Assert.IsTrue(timeIsUp.Verify(_fsm));
        }

        [Test]
        public void CompareValue_AWholeNumberAboveSixteenMillion_IsNotRounded()
        {
            _piles[0].SetCustomProperties("Points", 16777217);
            var exactly = NewBlock<CompareValueCondition>(("subjectActorParams", CurrentPlayer), ("propertyName", "Points"),
                ("compareType", ComparePatternType.PointEqual), ("propertyValue", 16777216));

            Assert.IsFalse(exactly.Verify(_fsm), "16,777,217 is not 16,777,216");
        }

        // ── Deal Pre / Deal Post options ───────────────────────────────────────────

        [Test]
        public void DealPre_PickFromAnotherPile_PutsThePickOnThatPile_NotOnTheChoosersOwn()
        {
            var cards = new[] { NewCard(GlobalEnum.PokerSuit.Heart, 2), NewCard(GlobalEnum.PokerSuit.Club, 9) };
            PutIn(_sharedPile, cards);
            foreach (var card in cards) card.Model.SetOwner(_sharedPile, 0);
            var block = NewBlock<DealPreAction>(("subjectActorParams", CurrentPlayer), ("pickFromAnotherPile", true),
                ("targetActorParams", SharedPile), ("cardChoice", new CardChoice { rule = CardChoiceRule.All }));

            block.Execute(_fsm);

            Assert.AreSame(_players[0], _fsm.WaitTurnActor, "the chooser is the player");
            CollectionAssert.AreEquivalent(cards, _sharedPile.CardPickBuffer, "the pick is on the pile the cards come out of");
            Assert.IsEmpty(_piles[0].CardPickBuffer, "nothing is picked out of the chooser's own pile");
        }

        [Test]
        public void DealPre_ByDefault_PicksFromTheChoosersOwnPile()
        {
            var cards = new[] { NewCard(GlobalEnum.PokerSuit.Heart, 2) };
            PutIn(_piles[0], cards);
            foreach (var card in cards) card.Model.SetOwner(_piles[0], 0);
            var block = NewBlock<DealPreAction>(("subjectActorParams", CurrentPlayer), ("targetActorParams", SharedPile),
                ("cardChoice", new CardChoice { rule = CardChoiceRule.All }));

            block.Execute(_fsm);

            CollectionAssert.AreEquivalent(cards, _piles[0].CardPickBuffer);
            Assert.IsEmpty(_sharedPile.CardPickBuffer, "the other pile is ignored while the option is off");
        }

        [Test]
        public void DealPost_GiveToTarget_IsTheDefault_AndMovesTheSubjectsPick()
        {
            var card = NewObject("Card").AddComponent<BaseCard>();
            _piles[0].CardPickBuffer.Add(card);
            var block = NewBlock<DealPostAction>(("subjectActorParams", CurrentPlayer), ("targetActorParams", SharedPile));

            block.Execute(_fsm);

            Assert.AreEqual(1, _piles[0].Transfers.Count);
            Assert.AreSame(_sharedPile, _piles[0].Transfers[0].to);
            Assert.IsEmpty(_sharedPile.Transfers);
        }

        // ── Award Point To Winner: stays one action for both ways of comparing ─────

        [Test]
        public void AwardPoint_ATallyThatDoesNotExistYet_StartsAtZero()
        {
            _piles[0].SetCustomProperties("Points", 5);
            _piles[1].SetCustomProperties("Points", 3);
            var block = NewBlock<AwardPointToWinnerAction>(("subjectActorParams", CurrentPlayer), ("subjectPropertyName", "Points"),
                ("compareType", ComparePatternType.PointLarger), ("controlActorParams", OtherPlayer), ("controlPropertyName", "Points"),
                ("outputPropertyName", "Wins"));

            block.Execute(_fsm);

            Assert.AreEqual(1, IntOn(_piles[0], "Wins"));
            Assert.AreEqual(0, IntOn(_piles[1], "Wins"));
        }

        // ── Wait Event: every chosen player ────────────────────────────────────────

        [Test]
        public void WaitEvent_FromEveryChosenPlayer_NeedsEachPlayersSignal_AndThenUsesThemUp()
        {
            var everyone = new ActionActorParams { type = ActionActor.AllPlayer };
            var block = NewBlock<WaitEventCondition>(("eventName", "ready"), ("from", WaitEventFrom.EveryChosenPlayer), ("targetActorParams", everyone));
            var first = $"ready_{_players[0].ViewId}";
            var second = $"ready_{_players[1].ViewId}";

            _fsm.eventDictionary[first] = true;
            if (first != second) Assert.IsFalse(block.Verify(_fsm), "one player has not answered yet");
            _fsm.eventDictionary[second] = true;

            Assert.IsTrue(block.Verify(_fsm));
            Assert.IsFalse(_fsm.eventDictionary[first], "the signals are used up");
            Assert.IsFalse(block.Verify(_fsm));
        }

        [Test]
        public void WaitEvent_FromAnyone_IsTheDefault()
        {
            var block = NewBlock<WaitEventCondition>(("eventName", "go"));
            Assert.IsFalse(block.Verify(_fsm));

            _fsm.eventDictionary["go"] = true;

            Assert.IsTrue(block.Verify(_fsm));
            Assert.IsFalse(block.Verify(_fsm), "the signal is used up");
        }

        // ── Suit Match: every card must match ──────────────────────────────────────

        private SuitMatchCondition EveryCardOneSuit(int atLeast) =>
            NewBlock<SuitMatchCondition>(("minStack", atLeast), ("everyCardMustMatch", true));

        [Test]
        public void SuitMatch_EveryCardMustMatch_PassesOnlyWhenAllCardsShareOneSuit()
        {
            var hearts = new List<BaseCard> { NewCard(GlobalEnum.PokerSuit.Heart, 2), NewCard(GlobalEnum.PokerSuit.Heart, 5), NewCard(GlobalEnum.PokerSuit.Heart, 9) };
            Assert.IsTrue(EveryCardOneSuit(3).Verify(null, ref hearts));
            Assert.AreEqual(3, hearts.Count, "every card stays a target");

            var mixed = new List<BaseCard> { NewCard(GlobalEnum.PokerSuit.Heart, 2), NewCard(GlobalEnum.PokerSuit.Heart, 5), NewCard(GlobalEnum.PokerSuit.Club, 9) };
            Assert.IsFalse(EveryCardOneSuit(2).Verify(null, ref mixed), "two hearts are enough in number, but one card is a club");
            Assert.IsEmpty(mixed, "a failed condition leaves the effect no targets");

            var tooFew = new List<BaseCard> { NewCard(GlobalEnum.PokerSuit.Spade, 2), NewCard(GlobalEnum.PokerSuit.Spade, 5) };
            Assert.IsFalse(EveryCardOneSuit(3).Verify(null, ref tooFew));

            var withJoker = new List<BaseCard> { NewCard(GlobalEnum.PokerSuit.Heart, 2), NewCard(GlobalEnum.PokerSuit.Heart, 5), NewCard(GlobalEnum.PokerSuit.Joker, 0) };
            Assert.IsFalse(EveryCardOneSuit(2).Verify(null, ref withJoker), "a card with no suit is not of that suit");
        }

        [Test]
        public void SuitMatch_WithoutTheOption_NarrowsTheTargetsToTheMatchingCards()
        {
            var mixed = new List<BaseCard> { NewCard(GlobalEnum.PokerSuit.Heart, 2), NewCard(GlobalEnum.PokerSuit.Heart, 5), NewCard(GlobalEnum.PokerSuit.Club, 9) };
            var block = NewBlock<SuitMatchCondition>(("minStack", 2));

            Assert.IsTrue(block.Verify(null, ref mixed));
            Assert.AreEqual(2, mixed.Count);
        }

        // ── Set System Lock ────────────────────────────────────────────────────────

        [Test]
        public void SetSystemLock_TurnsTheLockOnAndOff()
        {
            NewBlock<SetSystemLockAction>(("locked", false)).Execute(_fsm);
            Assert.IsFalse(_fsm.WaitSystemLock);

            NewBlock<SetSystemLockAction>(("locked", true)).Execute(_fsm);
            Assert.IsTrue(_fsm.WaitSystemLock);
        }

        // ── Eliminate Player ───────────────────────────────────────────────────────

        [Test]
        public void EliminatePlayer_KnocksOutThePlayerTheActorFieldPicks_NotWhoeverIsTakingTheTurn()
        {
            var block = NewBlock<EliminatePlayerAction>(("actor", OtherPlayer));

            block.Execute(_fsm);

            Assert.IsFalse(_players[0].IsEliminated, "the player taking the turn stays in");
            Assert.IsTrue(_players[1].IsEliminated, "the chosen player is out at once");
            var raised = _network.Raised.Single(e => e.type == EventType.STATE_EVENT && e.payload.eventKey == "EliminatePlayer");
            Assert.AreEqual(ActionActor.NextPlayer, ((TargetActorData)raised.payload.data).actor.type);
        }

        [Test]
        public void EliminatePlayer_StillKnocksOutTheCurrentPlayer_WhenThatIsWhoWasChosen()
        {
            var block = NewBlock<EliminatePlayerAction>(("actor", CurrentPlayer));

            block.Execute(_fsm);

            Assert.IsTrue(_players[0].IsEliminated);
            Assert.IsFalse(_players[1].IsEliminated);
        }

        // ── Shared helpers for the card blocks ─────────────────────────────────────

        private BaseCard NewCard(GlobalEnum.PokerSuit suit, int number)
        {
            var suitInfo = ScriptableObject.CreateInstance<SuitTraitInfo>();
            SetTrait(suitInfo, new SuitTrait(suit));
            var numberInfo = ScriptableObject.CreateInstance<NumberTraitInfo>();
            SetTrait(numberInfo, new NumberTrait(number));
            var definition = ScriptableObject.CreateInstance<CardSO>();
            definition.Traits = new TraitInfoArray
            {
                props = new List<TraitInfoEntry>
                {
                    new TraitInfoEntry { name = "PokerSuit", traitInfo = suitInfo },
                    new TraitInfoEntry { name = "PokerNumber", traitInfo = numberInfo },
                }
            };
            _spawned.Add(suitInfo);
            _spawned.Add(numberInfo);
            _spawned.Add(definition);

            var card = NewObject($"{suit} {number}").AddComponent<BaseCard>();
            card.Model.Initialize(definition, null);
            return card;
        }

        private static void SetTrait(TraitInfo info, object trait) =>
            info.GetType().BaseType.GetField("trait", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(info, trait);

        /// <summary> Puts cards in a pile in the order they were played: the last one is the most recent. </summary>
        private static void PutIn(BaseDeck pile, params BaseCard[] cards) => SetField(pile, "cardPool", new List<BaseCard>(cards));

        /// <summary> Replaces the two-player table with one of <paramref name="count"/> seats. </summary>
        private void SeatPlayers(int count)
        {
            var players = new List<Avatar>();
            var piles = new BaseDeck[count][];
            for (var i = 0; i < count; i++)
            {
                players.Add(NewObject($"Seat {i}").AddComponent<Avatar>());
                piles[i] = new BaseDeck[] { NewObject($"Seat {i} pile").AddComponent<RecordingDeck>() };
            }
            SetField(_engine, "avatarList", players);
            SetField(_engine, "playerDeckArray", piles);
            SetField(_engine, "localAvatar", players[0]);
        }

        /// <summary> Hands every flow signal that was sent to the state machine, as the network would. </summary>
        private void DeliverFlowSignals()
        {
            foreach (var (type, payload) in _network.Raised.Where(e => e.type == EventType.STATE_EVENT).ToList())
                _fsm.OnEvent(new EventMsg { Type = type, Data = payload });
        }

        private int SeatOf(ActionActor who, int steps) =>
            _fsm.GetPlayerActorIndex(new ActionActorParams { type = who, indexOffset = steps });

        // ── Compare Card With Pile Top ─────────────────────────────────────────────

        private CompareCardWithPileTopCondition PlayRule(params (string field, object value)[] fields)
        {
            var block = NewBlock<CompareCardWithPileTopCondition>(("subjectActorParams", CurrentPlayer), ("pileActorParams", SharedPile));
            foreach (var (field, value) in fields) SetField(block, field, value);
            return block;
        }

        [TestCase(GlobalEnum.PokerSuit.Heart, 9, true, TestName = "PileTop_TakesACardOfTheSameSuit")]
        [TestCase(GlobalEnum.PokerSuit.Club, 5, true, TestName = "PileTop_TakesACardOfTheSameNumber")]
        [TestCase(GlobalEnum.PokerSuit.Club, 9, false, TestName = "PileTop_RefusesACardThatMatchesNeither")]
        public void PileTop_FollowsSuitOrNumber(GlobalEnum.PokerSuit suit, int number, bool expected)
        {
            PutIn(_sharedPile, NewCard(GlobalEnum.PokerSuit.Heart, 5));
            _piles[0].CardPickBuffer.Add(NewCard(suit, number));

            Assert.AreEqual(expected, PlayRule().Verify(_fsm));
        }

        [Test]
        public void PileTop_ComparesWithTheCardPlayedLast_NotTheOneAtTheBottom()
        {
            PutIn(_sharedPile, NewCard(GlobalEnum.PokerSuit.Spade, 2), NewCard(GlobalEnum.PokerSuit.Heart, 5));
            _piles[0].CardPickBuffer.Add(NewCard(GlobalEnum.PokerSuit.Spade, 9));

            Assert.IsFalse(PlayRule().Verify(_fsm), "the spade matches only the card underneath");
            Assert.IsTrue(PlayRule(("pileEnd", PileEnd.DrawSide)).Verify(_fsm), "a draw pile's top is the other end");
        }

        [Test]
        public void PileTop_AnyCardInTheWholePile_AnswersWhetherThePlayerCanPlayAtAll()
        {
            PutIn(_sharedPile, NewCard(GlobalEnum.PokerSuit.Heart, 5));
            var canPlay = PlayRule(("subjectCheckScale", CheckScale.WholeDeck), ("subjectScope", CardMatchScope.AnyCard));

            PutIn(_piles[0], NewCard(GlobalEnum.PokerSuit.Club, 9), NewCard(GlobalEnum.PokerSuit.Spade, 2));
            Assert.IsFalse(canPlay.Verify(_fsm), "nothing in hand fits, so the player has to draw");

            PutIn(_piles[0], NewCard(GlobalEnum.PokerSuit.Club, 9), NewCard(GlobalEnum.PokerSuit.Heart, 2));
            Assert.IsTrue(canPlay.Verify(_fsm));
        }

        [Test]
        public void PileTop_EveryPickedCardHasToFit_UnlessOneIsEnough()
        {
            PutIn(_sharedPile, NewCard(GlobalEnum.PokerSuit.Heart, 5));
            _piles[0].CardPickBuffer.Add(NewCard(GlobalEnum.PokerSuit.Heart, 9));
            _piles[0].CardPickBuffer.Add(NewCard(GlobalEnum.PokerSuit.Club, 9));

            Assert.IsFalse(PlayRule().Verify(_fsm));
            Assert.IsTrue(PlayRule(("subjectScope", CardMatchScope.AnyCard)).Verify(_fsm));
        }

        [Test]
        public void PileTop_AWildNumber_GoesOnAnything()
        {
            PutIn(_sharedPile, NewCard(GlobalEnum.PokerSuit.Heart, 5));
            _piles[0].CardPickBuffer.Add(NewCard(GlobalEnum.PokerSuit.Club, 8));

            Assert.IsFalse(PlayRule().Verify(_fsm));
            Assert.IsTrue(PlayRule(("alwaysPlayableNumbers", new[] { 8 })).Verify(_fsm));
        }

        [Test]
        public void PileTop_ASuitAPlayerNamed_ReplacesTheTopCardsSuit()
        {
            PutIn(_sharedPile, NewCard(GlobalEnum.PokerSuit.Heart, 8));
            var rule = PlayRule(("suitOverrideActorParams", SharedPile), ("suitOverrideKey", "NamedSuit"));
            var club = NewCard(GlobalEnum.PokerSuit.Club, 3);
            var heart = NewCard(GlobalEnum.PokerSuit.Heart, 3);

            _piles[0].CardPickBuffer.Add(heart);
            Assert.IsTrue(rule.Verify(_fsm), "nothing named yet: follow the top card");

            _sharedPile.SetCustomProperties("NamedSuit", (int)GlobalEnum.PokerSuit.Club);
            Assert.IsFalse(rule.Verify(_fsm), "clubs were named, a heart no longer follows");
            _piles[0].CardPickBuffer[0] = club;
            Assert.IsTrue(rule.Verify(_fsm));

            _sharedPile.SetCustomProperties("NamedSuit", -1);
            Assert.IsFalse(rule.Verify(_fsm), "a negative value clears the named suit");
        }

        [Test]
        public void PileTop_AnEmptyPile_TakesAnyCard_UnlessToldNotTo()
        {
            PutIn(_sharedPile);
            _piles[0].CardPickBuffer.Add(NewCard(GlobalEnum.PokerSuit.Club, 9));

            Assert.IsTrue(PlayRule().Verify(_fsm));
            Assert.IsFalse(PlayRule(("passWhenPileEmpty", false)).Verify(_fsm));
        }

        [Test]
        public void PileTop_Higher_ReadsThePrintedNumber_OrARankTableWhenOneIsGiven()
        {
            PutIn(_sharedPile, NewCard(GlobalEnum.PokerSuit.Heart, 13));
            _piles[0].CardPickBuffer.Add(NewCard(GlobalEnum.PokerSuit.Club, 1));
            var aceHigh = NewBlock<NumberTableCounterSO>(
                ("table", new[] { new NumberTableCounterSO.Entry { number = 1, value = 14 } }));

            Assert.IsFalse(PlayRule(("matchRules", CardMatchRule.HigherNumber)).Verify(_fsm), "a printed 1 is below a 13");
            Assert.IsTrue(PlayRule(("matchRules", CardMatchRule.HigherNumber), ("rankCounter", aceHigh)).Verify(_fsm));
        }

        [Test]
        public void PileTop_WithNoCardPicked_IsFalse()
        {
            PutIn(_sharedPile, NewCard(GlobalEnum.PokerSuit.Heart, 5));

            Assert.IsFalse(PlayRule().Verify(_fsm));
        }

        // ── Reverse Player Order, and stepping around the table ────────────────────

        [Test]
        public void ReversePlayerOrder_MakesTheNextPlayerTheOneWhoUsedToBePrevious_UntilReversedAgain()
        {
            SeatPlayers(4);
            var block = NewBlock<ReversePlayerOrderAction>();
            Assert.AreEqual(1, SeatOf(ActionActor.NextPlayer, 1));

            block.Execute(_fsm);
            Assert.AreEqual(1, _network.Raised.Count(e => e.payload.eventKey == ReversePlayerOrderAction.EventKey), "one signal for the whole table");
            DeliverFlowSignals();

            Assert.AreEqual(3, SeatOf(ActionActor.NextPlayer, 1));
            Assert.AreEqual(1, SeatOf(ActionActor.LastPlayer, 1));

            _network.Raised.Clear();
            block.Execute(_fsm);
            DeliverFlowSignals();

            Assert.AreEqual(1, SeatOf(ActionActor.NextPlayer, 1));
        }

        [TestCase(0, ActionActor.NextPlayer, 1, 1)]
        [TestCase(3, ActionActor.NextPlayer, 1, 0)]
        [TestCase(0, ActionActor.LastPlayer, 1, 3)]
        [TestCase(2, ActionActor.NextPlayer, 2, 0)]
        [TestCase(3, ActionActor.NextPlayer, 2, 1)]
        [TestCase(0, ActionActor.LastPlayer, 2, 2)]
        [TestCase(1, ActionActor.LastPlayer, 2, 3)]
        public void SteppingAroundTheTable_LandsOnTheRightSeat_HoweverManySeatsTheStepCovers(int from, ActionActor who, int steps, int expected)
        {
            SeatPlayers(4);
            SetField(_fsm, "_currentPlayerIndex", from);

            Assert.AreEqual(expected, SeatOf(who, steps));
        }

        [Test]
        public void ChangePlayer_SteppingTwoSeats_SkipsAPlayer_AlsoPastTheEndOfTheTable_AndInTheReversedDirection()
        {
            SeatPlayers(4);
            SetField(_fsm, "_currentPlayerIndex", 3);
            var skip = NewBlock<ChangePlayerAction>(("actor", new ActionActorParams { type = ActionActor.NextPlayer, indexOffset = 2 }));

            skip.Execute(_fsm);
            DeliverFlowSignals();
            Assert.AreEqual(1, SeatOf(ActionActor.CurrentPlayer, 0), "seat 0 was skipped");

            _network.Raised.Clear();
            NewBlock<ReversePlayerOrderAction>().Execute(_fsm);
            skip.Execute(_fsm);
            DeliverFlowSignals();
            Assert.AreEqual(3, SeatOf(ActionActor.CurrentPlayer, 0), "going the other way, seat 0 is skipped again");
        }

        // ── Raise Flow Signal ──────────────────────────────────────────────────────

        [Test]
        public void RaiseFlowSignal_SendsItsSignalOnce_WhateverTheCardsEffectTargets()
        {
            var effect = NewBlock<RaiseFlowSignalEffect>(("signalName", "DrawTwo"), ("value", 2));
            var targets = new[] { NewCard(GlobalEnum.PokerSuit.Heart, 2), NewCard(GlobalEnum.PokerSuit.Club, 2), NewCard(GlobalEnum.PokerSuit.Spade, 2) };

            effect.Apply(targets[0], targets, null);

            var sent = _network.Raised.Single(e => e.type == EventType.STATE_EVENT);
            Assert.AreEqual("DrawTwo", sent.payload.eventKey);
            Assert.AreEqual(2, ((StateEventPayload)sent.payload).additionalEventValue);
        }

        [Test]
        public void RaiseFlowSignal_ReachesATransitionThatWaitsForIt_AndLeavesItsNumberOnTheSendersPile()
        {
            _piles[0].avatar = _players[0];
            var effect = NewBlock<RaiseFlowSignalEffect>(("signalName", "DrawTwo"), ("value", 2));
            var waiting = NewBlock<WaitEventCondition>(("eventName", "DrawTwo"));
            Assert.IsFalse(waiting.Verify(_fsm));

            effect.Apply(null, new BaseCard[0], null);
            DeliverFlowSignals();

            Assert.IsTrue(waiting.Verify(_fsm), "the flow can now branch");
            Assert.IsFalse(waiting.Verify(_fsm), "and the signal is used up");
            Assert.AreEqual(2, IntOn(_piles[0], "DrawTwo"));
        }

        [Test]
        public void RaiseFlowSignal_WithoutAName_SendsNothing()
        {
            LogAssert.ignoreFailingMessages = true;
            var effect = NewBlock<RaiseFlowSignalEffect>();

            effect.Apply(null, new BaseCard[0], null);

            Assert.IsEmpty(_network.Raised);
        }

        // ── Holder Property (card condition) ───────────────────────────────────────

        private bool HolderHas(ComparisonOp comparison, int threshold)
        {
            SetField(_engine, "stateMachineComponent", _fsm);
            var condition = NewBlock<HolderPropertyCondition>(
                ("holder", CurrentPlayer), ("valueKey", "Energy"), ("comparison", comparison), ("threshold", threshold));
            var cards = new List<BaseCard>();
            return condition.Verify(null, ref cards);
        }

        [TestCase(3, ComparisonOp.GreaterThanOrEqual, 2, true)]
        [TestCase(2, ComparisonOp.GreaterThanOrEqual, 2, true)]
        [TestCase(1, ComparisonOp.GreaterThanOrEqual, 2, false)]
        [TestCase(0, ComparisonOp.Equal, 0, true)]
        [TestCase(5, ComparisonOp.LessThan, 5, false)]
        public void HolderProperty_ComparesTheValueItselfWithAFixedNumber(int energy, ComparisonOp comparison, int threshold, bool expected)
        {
            _piles[0].SetCustomProperties("Energy", energy);

            Assert.AreEqual(expected, HolderHas(comparison, threshold));
        }

        [Test]
        public void HolderProperty_AValueThatWasNeverSet_CountsAsZero()
        {
            Assert.IsFalse(HolderHas(ComparisonOp.GreaterThanOrEqual, 1));
            Assert.IsTrue(HolderHas(ComparisonOp.LessThanOrEqual, 0));
        }

        [Test]
        public void HolderProperty_AValueThatIsNotAWholeNumber_NeverPasses()
        {
            _piles[0].SetLocalCustomProperty("Energy", Text("plenty"));

            Assert.IsFalse(HolderHas(ComparisonOp.GreaterThanOrEqual, 0));
        }

        [Test]
        public void HolderProperty_WhenItFails_TheCardsEffectGetsNoTargets()
        {
            SetField(_engine, "stateMachineComponent", _fsm);
            var condition = NewBlock<HolderPropertyCondition>(("holder", CurrentPlayer), ("valueKey", "Energy"), ("threshold", 2));
            var cards = new List<BaseCard> { NewCard(GlobalEnum.PokerSuit.Heart, 2) };

            Assert.IsFalse(condition.Verify(null, ref cards));
            Assert.IsEmpty(cards);
        }

        // ── Number Table counter ───────────────────────────────────────────────────

        private NumberTableCounterSO TwentyOne(int limit = 21) => NewBlock<NumberTableCounterSO>(
            ("limit", limit),
            ("table", new[]
            {
                new NumberTableCounterSO.Entry { number = 1, value = 11, hasSecondValue = true, secondValue = 1 },
                new NumberTableCounterSO.Entry { number = 11, value = 10 },
                new NumberTableCounterSO.Entry { number = 12, value = 10 },
                new NumberTableCounterSO.Entry { number = 13, value = 10 },
            }));

        private BaseCard[] Hand(params int[] numbers) =>
            numbers.Select(n => NewCard(GlobalEnum.PokerSuit.Spade, n)).ToArray();

        [TestCase(new[] { 13, 7 }, 17, TestName = "NumberTable_AFaceCardCountsTen_AndAPlainCardCountsItsNumber")]
        [TestCase(new[] { 1, 13 }, 21, TestName = "NumberTable_AnAceCountsEleven_WhileTheTotalFits")]
        [TestCase(new[] { 1, 13, 5 }, 16, TestName = "NumberTable_AnAceCountsOne_WhenElevenWouldPassTheLimit")]
        [TestCase(new[] { 1, 1, 9 }, 21, TestName = "NumberTable_OnlyAsManyAcesDropAsAreNeeded")]
        [TestCase(new[] { 1, 1, 13 }, 12, TestName = "NumberTable_EveryAceDrops_WhenThatIsWhatItTakes")]
        [TestCase(new[] { 13, 12, 5 }, 25, TestName = "NumberTable_WithNothingToDrop_TheTotalSimplyPassesTheLimit")]
        public void NumberTable_ScoresTwentyOne(int[] numbers, int expected)
        {
            Assert.AreEqual(expected, TwentyOne().Count(Hand(numbers), null));
        }

        [Test]
        public void NumberTable_WithoutALimit_NeverUsesTheSecondValue()
        {
            Assert.AreEqual(32, TwentyOne(limit: 0).Count(Hand(1, 1, 13), null));
        }

        // ── Found while assembling a whole game (the Crazy Eights sample) ──────────

        private sealed class CountMovedCards : ScriptableAction
        {
            public int Seen = -1;
            public override void Execute(DealFSM smc) => Seen = smc.LastExecutedCards.Count;
        }

        [TestCase(ActionActor.NextPlayer, 1)]
        [TestCase(ActionActor.NextPlayer, 2)]
        [TestCase(ActionActor.LastPlayer, 1)]
        public void AfterAReverse_ThePlayerAndThePileOfThatPlayer_AreTheSeatTheTurnGoesTo(ActionActor who, int steps)
        {
            SeatPlayers(4);
            SetField(_fsm, "_currentPlayerIndex", 2);
            NewBlock<ReversePlayerOrderAction>().Execute(_fsm);
            DeliverFlowSignals();
            var actor = new ActionActorParams { type = who, indexOffset = steps };

            var seat = _fsm.GetPlayerActorIndex(actor);

            Assert.AreSame(DealEngine.Instance.PlayerDeckArray[seat][0], _fsm.GetActorDeck(actor)[0], "the pile");
            Assert.AreSame(DealEngine.Instance.AvatarList[seat], _fsm.GetActorAvatar(actor), "the player");
        }

        [Test]
        public void StartingTheFlow_LetsTheVeryFirstStateWorkWithMovedCards()
        {
            SetField(_fsm, "_lastExecutedCards", null);
            var probe = NewBlock<CountMovedCards>();
            var first = NewBlock<ScriptableState>(
                ("entryActions", new ScriptableAction[] { probe }),
                ("exitActions", new ScriptableAction[0]), ("updateActions", new ScriptableAction[0]));
            var flow = NewBlock<ScriptableStateMachine>(
                ("transitions", new List<StateTransition> { new StateTransition { OriginState = first } }));
            SetField(_engine, "globalInfoSO", NewBlock<GlobalInfoSO>(("stateMachine", flow)));

            _fsm.StartFSM();

            Assert.AreEqual(0, probe.Seen, "the first state's entry action ran with the moved-cards list in place");
        }

        [Test]
        public void AComputerPlayer_AskedForEveryCardOfAPile_TakesThemAll()
        {
            _players[1].AvatarType = GlobalEnum.AvatarType.Npc;
            var cards = new[] { NewCard(GlobalEnum.PokerSuit.Heart, 2), NewCard(GlobalEnum.PokerSuit.Club, 9) };
            PutIn(_sharedPile, cards);
            foreach (var card in cards) card.Model.SetOwner(_sharedPile, 0);

            _sharedPile.RegisterCardSelection(_players[1], new CardChoice { rule = CardChoiceRule.All });

            CollectionAssert.AreEquivalent(cards, _sharedPile.CardPickBuffer);
        }

        [Test]
        public void ACardWhoseDataIsHidden_ShowsItsBack_InsteadOfFailing()
        {
            var go = NewObject("Card view");
            var imageField = typeof(CardUGUI).GetField("cardSprite", BindingFlags.Instance | BindingFlags.NonPublic);
            var image = go.AddComponent(imageField.FieldType);
            var spriteProperty = imageField.FieldType.GetProperty("sprite");
            var back = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
            _spawned.Add(back);
            spriteProperty.SetValue(image, back);

            var card = go.AddComponent<CardUGUI>();
            imageField.SetValue(card, image);
            var face = new Texture2D(2, 2);
            var definition = ScriptableObject.CreateInstance<CardSO>();
            definition.PortraitF = face;
            _spawned.Add(face);
            _spawned.Add(definition);
            card.Model.Initialize(definition, null);

            card.initCard();
            Assert.AreNotSame(back, spriteProperty.GetValue(image), "face up first");

            card.HideCardData();
            Assert.AreSame(back, spriteProperty.GetValue(image), "face down once its data is hidden");
        }

        // ── One device, several seats: what the device knows, and what its screen shows ──

        private BaseCard DealTo(RecordingDeck pile, Avatar owner)
        {
            owner.PlayerId = 7;
            pile.avatar = owner;
            var card = NewCard(GlobalEnum.PokerSuit.Heart, 9);
            // A dealt card always knows the card source it came from
            card.Model.Initialize(card.CardSO, NewObject("Card source").AddComponent<BaseTile>());
            pile.ClaimOwnership(card);
            return card;
        }

        [Test]
        public void ASeatPlayedOnThisDevice_KeepsItsCards_SoTheDeviceCanPlayThem()
        {
            var card = DealTo(_piles[1], _players[1]);

            Assert.IsFalse(card.IsHidden, "a computer player or a second person on this device is not a stranger");
        }

        [Test]
        public void ASeatPlayedOnAnotherDevice_HasItsCardsHiddenHere()
        {
            _network.Remote.Add(_players[1].gameObject);

            var card = DealTo(_piles[1], _players[1]);

            Assert.IsTrue(card.IsHidden);
        }

        [TestCase(LocalHandVisibility.OwnSeatOnly, 0, true, false)]
        [TestCase(LocalHandVisibility.OwnSeatOnly, 1, true, false)]
        [TestCase(LocalHandVisibility.Open, 0, true, true)]
        [TestCase(LocalHandVisibility.CurrentPlayerOnly, 0, true, false)]
        [TestCase(LocalHandVisibility.CurrentPlayerOnly, 1, false, true)]
        public void HandsOnOneDevice_AreDrawnAsTheGameChooses(LocalHandVisibility setting, int seatToPlay, bool ownHandUp, bool otherHandUp)
        {
            var info = NewBlock<GlobalInfoSO>();
            info.LocalHands = setting;
            SetField(_engine, "globalInfoSO", info);
            SetField(_engine, "stateMachineComponent", _fsm);
            SetField(_fsm, "_currentPlayerIndex", seatToPlay);
            _piles[0].avatar = _players[0];
            _piles[1].avatar = _players[1];

            Assert.AreEqual(ownHandUp, _piles[0].ShowsFaceOnThisScreen, "the local player's hand");
            Assert.AreEqual(otherHandUp, _piles[1].ShowsFaceOnThisScreen, "the other seat's hand");
            Assert.IsTrue(_sharedPile.ShowsFaceOnThisScreen, "a pile on the table is always face up");
        }

        // ── An empty card source: the game decides ─────────────────────────────────

        private BaseTile NewCardSource(int cards, TileRefillSource whenEmpty)
        {
            var info = NewBlock<GlobalInfoSO>();
            info.cardPrefabPath = "card";
            SetField(_engine, "globalInfoSO", info);
            _network.Spawn = () => { var go = NewObject("Dealt card"); go.AddComponent<BaseCard>(); return go; };

            var template = NewBlock<TileSO>();
            template.CardPool = Enumerable.Range(1, cards).Select(n => NewCard(GlobalEnum.PokerSuit.Spade, n).CardSO).ToList();
            var source = NewObject("Card source").AddComponent<BaseTile>();
            SetField(source, "shuffleOnRefresh", false);
            SetField(source, "refillSource", whenEmpty);
            source.InitCardData(template);
            return source;
        }

        private static CardChoice TopCards(int count) => new CardChoice { count = count, rule = CardChoiceRule.FromTop };

        [Test]
        public void ACardSourceSetNotToRefill_DealsWhatIsLeft_AndThenNothing()
        {
            var source = NewCardSource(3, TileRefillSource.None);

            Assert.AreEqual(2, source.PickCards(TopCards(2)).Length, "the first draw fills the source from its template");
            Assert.AreEqual(3, source.PickCards(TopCards(2)).Length, "only one card was left to add");
            Assert.AreEqual(3, source.PickCards(TopCards(2)).Length, "and now none");
            Assert.AreEqual(0, source.GetSize());
        }

        [Test]
        public void ACardSourceSetToStartOver_DealsAFreshCopyWhenItRunsShort()
        {
            var source = NewCardSource(3, TileRefillSource.RegenerateFromTemplate);

            source.PickCards(TopCards(2));
            Assert.AreEqual(4, source.PickCards(TopCards(2)).Length, "two more cards, from a fresh copy of the template");
            Assert.AreEqual(1, source.GetSize());
        }

        [Test]
        public void RecyclingAPile_CanLeaveItsNewestCardsInPlay()
        {
            var cards = new[] { NewCard(GlobalEnum.PokerSuit.Heart, 2), NewCard(GlobalEnum.PokerSuit.Club, 9), NewCard(GlobalEnum.PokerSuit.Spade, 5) };
            PutIn(_sharedPile, cards);

            var recycled = _sharedPile.RecycleOldest(keepNewest: 1);

            CollectionAssert.AreEqual(new[] { cards[0].CardSO, cards[1].CardSO }, recycled);
            CollectionAssert.AreEqual(new[] { cards[2] }, _sharedPile.DebugVisibleCardPool);
        }

        [TestCase(CardChoiceRule.FromTop)]
        [TestCase(CardChoiceRule.Random)]
        public void ACardSourceThatTakesAPileBack_DealsItsLastCardsFirst_AndLosesNone(CardChoiceRule rule)
        {
            var source = NewCardSource(3, TileRefillSource.RecycleFromDeck);
            SetField(source, "recycleDeckSource", SharedPile);
            SetField(source, "recycleKeepNewest", 1);
            SetField(source, "regenerateWhenNothingToRecycle", false);
            SetField(_engine, "stateMachineComponent", _fsm);
            var played = new[] { NewCard(GlobalEnum.PokerSuit.Heart, 2), NewCard(GlobalEnum.PokerSuit.Club, 9), NewCard(GlobalEnum.PokerSuit.Diamond, 5) };
            PutIn(_sharedPile, played);
            var choice = new CardChoice { count = 2, rule = rule };

            var firstDraw = source.PickCards(choice).Select(c => c.CardSO).ToList();
            var lastCard = ((List<CardSO>)typeof(BaseTile).GetField("cardPool", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(source)).Single();
            var secondDraw = source.PickCards(choice).Select(c => c.CardSO).Skip(firstDraw.Count).ToList();

            Assert.AreEqual(2, secondDraw.Count, "two cards were asked for and there were enough");
            Assert.AreSame(lastCard, secondDraw[0], "the card the source still held is dealt before the pile comes back");
            CollectionAssert.Contains(new[] { played[0].CardSO, played[1].CardSO }, secondDraw[1], "the rest comes from the pile");
            CollectionAssert.AreEqual(new[] { played[2] }, _sharedPile.DebugVisibleCardPool, "the newest card stays in play");
            Assert.AreEqual(1, source.GetSize(), "one recycled card is left to draw");
            Assert.AreEqual(6, firstDraw.Count + secondDraw.Count + source.GetSize() + _sharedPile.DebugVisibleCardPool.Count, "no card is lost");
        }
    }
}
