using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.FSM.Action;
using Mustaverse.DEAL.FSM.Condition;
using Mustaverse.DEAL.UI;
using TMPro;
using UnityEngine;
using EventType = Mustaverse.DEAL.EventType;
using Object = UnityEngine.Object;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// Betting, on a small table built in memory: three seated players with one pile each, and two
    /// table piles — one holds the pot, one is the house. Chips are a whole-number value named
    /// "Chips", the pot one named "Pot". Each test states what a designer expects, and the ones
    /// that move chips also check that none were made or lost.
    /// </summary>
    public class BettingBlockTests
    {
        /// <summary> Local-only network: values are kept on the pile, events are dropped. </summary>
        private sealed class LocalAdapter : INetworkAdapter
        {
            public GameObject Instantiate(string prefabId, Vector3 position, Quaternion rotation) => null;
            public void Destroy(GameObject go) { }
            public void SetCustomProperty(string key, object value) { }
            public void SetCardHolderProperty(CardHolder holder, string key, GenericProperty value) => holder.SetLocalCustomProperty(key, value);
            public void SetPlayerCustomProperty(Avatar avatar, string key, object value) { }
            public object GetCustomProperty(string key) => null;
            public GenericProperty GetCardHolderCustomProperty(CardHolder holder, string key) =>
                holder.CustomProperties.TryGetValue(key, out var value) ? value : null;
            public object GetPlayerCustomProperty(Avatar avatar, string key) => null;
            public void RaiseEvent(EventType eventType, BasePayload data) { }
            public void RPC(MonoBehaviour caller, string methodName, RpcTargetType target, object[] parameters) { }
            public GameObject FindGameObject(int uniqueId) => null;
            public int GetUniqueId(Object target) => 0;
            public bool CheckLocalView(GameObject target) => true;
            public bool IsSameViewOwner(GameObject go1, GameObject go2) => true;
            public void TransferOwnershipToMaster(GameObject go) { }
            public void TransferOwnership(GameObject go, Avatar newOwnerAvatar) { }
            public bool IsMasterClient() => true;
            public bool IsOwnedByMasterClient(GameObject go) => true;
        }

        private const int Seats = 3;
        private readonly List<Object> _spawned = new();
        private INetworkAdapter _previousAdapter;
        private DealEngine _previousEngine;
        private DealFSM _fsm;
        private Avatar[] _players;
        private BaseDeck[] _piles;
        private BaseDeck _potPile, _housePile;

        [SetUp]
        public void SetUp()
        {
            _previousAdapter = NetworkEventSystem.NetworkAdapter;
            NetworkEventSystem.NetworkAdapter = new LocalAdapter();

            var engine = NewObject("Engine").AddComponent<DealEngine>();
            _previousEngine = (DealEngine)EngineInstanceField.GetValue(null);
            EngineInstanceField.SetValue(null, engine);

            _players = new Avatar[Seats];
            _piles = new BaseDeck[Seats];
            for (var i = 0; i < Seats; i++)
            {
                _players[i] = NewObject("Player " + i).AddComponent<Avatar>();
                _piles[i] = NewObject("Pile " + i).AddComponent<BaseDeck>();
                _piles[i].avatar = _players[i];
            }
            _potPile = NewObject("Pot pile").AddComponent<BaseDeck>();
            _housePile = NewObject("House pile").AddComponent<BaseDeck>();

            SetField(engine, "avatarList", new List<Avatar>(_players));
            SetField(engine, "playerDeckArray", _piles.Select(p => new[] { p }).ToArray());
            SetField(engine, "activeSystemDeckArray", new[] { _potPile, _housePile });
            SetField(engine, "localAvatar", _players[0]);

            _fsm = NewObject("DealFSM").AddComponent<DealFSM>();
        }

        [TearDown]
        public void TearDown()
        {
            EngineInstanceField.SetValue(null, _previousEngine);
            foreach (var o in _spawned) if (o) Object.DestroyImmediate(o);
            _spawned.Clear();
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

        private static ActionActorParams Seat(params int[] seats) => new ActionActorParams { type = ActionActor.SpecificPlayer, specificIndex = seats };
        private static ActionActorParams Everyone => new ActionActorParams { type = ActionActor.AllPlayer };
        private static ActionActorParams Pot => new ActionActorParams { type = ActionActor.SystemDeck, specificIndex = new[] { 0 } };
        private static ActionActorParams House => new ActionActorParams { type = ActionActor.SystemDeck, specificIndex = new[] { 1 } };

        private static int Value(CardHolder pile, string key) => BettingRules.Read(pile, key);
        private int Chips(int seat) => Value(_piles[seat], "Chips");
        private int Bet(int seat) => Value(_piles[seat], "Bet");
        private int PotNow => Value(_potPile, "Pot");

        /// <summary> Every chip on the table: all players, the house and the pot. </summary>
        private int ChipsOnTheTable => _piles.Sum(p => Value(p, "Chips")) + Value(_housePile, "Chips") + PotNow;

        private void GiveChips(params int[] chips)
        {
            for (var i = 0; i < chips.Length; i++) _piles[i].SetCustomProperties("Chips", chips[i]);
        }

        private PlaceBetAction Bets(ActionActorParams who, PlaceBetAction.Amount amount, int fixedAmount = 0) =>
            NewBlock<PlaceBetAction>(("bettor", who), ("pot", Pot), ("amount", amount), ("fixedAmount", fixedAmount), ("matchAgainst", Everyone));

        private BettingRoundOverCondition RoundOver(string actedProperty = "") =>
            NewBlock<BettingRoundOverCondition>(("players", Everyone), ("actedProperty", actedProperty));

        // ── Place Bet ──────────────────────────────────────────────────────────────

        [Test]
        public void PlaceBet_MovesTheChipsFromTheBettorToThePot_AndKeepsCountOfTheBet()
        {
            GiveChips(100, 100, 100);

            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 30).Execute(_fsm);

            Assert.AreEqual(70, Chips(0), "the bettor pays");
            Assert.AreEqual(30, PotNow, "the pot receives");
            Assert.AreEqual(30, Bet(0), "what the bettor has put in this round is kept");
            Assert.AreEqual(300, ChipsOnTheTable, "no chip was made or lost");
        }

        [Test]
        public void PlaceBet_ASecondBetAddsToTheFirst()
        {
            GiveChips(100);

            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 30).Execute(_fsm);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 20).Execute(_fsm);

            Assert.AreEqual(50, Chips(0));
            Assert.AreEqual(50, PotNow);
            Assert.AreEqual(50, Bet(0));
        }

        [Test]
        public void PlaceBet_NeverTakesMoreThanTheBettorHolds_ABetTooLargeIsAllIn()
        {
            GiveChips(40);

            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 100).Execute(_fsm);

            Assert.AreEqual(0, Chips(0), "the bettor is all in, not in debt");
            Assert.AreEqual(40, PotNow, "only what was held reaches the pot");
            Assert.AreEqual(40, Bet(0));
        }

        [Test]
        public void PlaceBet_Everything_IsAllIn()
        {
            GiveChips(75);

            Bets(Seat(0), PlaceBetAction.Amount.Everything).Execute(_fsm);

            Assert.AreEqual(0, Chips(0));
            Assert.AreEqual(75, PotNow);
            Assert.AreEqual(75, Bet(0));
        }

        [Test]
        public void PlaceBet_StoredValue_BetsTheAmountADialogStoredOnThePlayer()
        {
            GiveChips(100);
            _piles[0].SetCustomProperties("bet_answer", 25);
            var block = NewBlock<PlaceBetAction>(("bettor", Seat(0)), ("pot", Pot), ("amount", PlaceBetAction.Amount.StoredValue),
                ("amountFrom", Seat(0)), ("amountProperty", "bet_answer"));

            block.Execute(_fsm);

            Assert.AreEqual(75, Chips(0));
            Assert.AreEqual(25, PotNow);
        }

        [Test]
        public void PlaceBet_MatchHighestBet_IsACall_AndAShortStackCallsForWhatItHas()
        {
            GiveChips(100, 100, 15);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 40).Execute(_fsm);

            Bets(Seat(1), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);
            Bets(Seat(2), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);

            Assert.AreEqual(40, Bet(1), "the caller's bet comes up to the highest bet");
            Assert.AreEqual(60, Chips(1));
            Assert.AreEqual(15, Bet(2), "a player who cannot cover the call puts in what they have");
            Assert.AreEqual(0, Chips(2));
            Assert.AreEqual(95, PotNow);
            Assert.AreEqual(215, ChipsOnTheTable);
        }

        [Test]
        public void PlaceBet_MatchHighestBet_CostsNothing_WhenTheBetIsAlreadyMatched()
        {
            GiveChips(100, 100);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 40).Execute(_fsm);
            Bets(Seat(1), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);

            Bets(Seat(0), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);

            Assert.AreEqual(60, Chips(0));
            Assert.AreEqual(80, PotNow);
        }

        [Test]
        public void PlaceBet_TheHouseCanMatchAPlayersBet()
        {
            GiveChips(100);
            _housePile.SetCustomProperties("Chips", 500);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 25).Execute(_fsm);
            var houseMatches = NewBlock<PlaceBetAction>(("bettor", House), ("pot", Pot),
                ("amount", PlaceBetAction.Amount.MatchHighestBet), ("matchAgainst", Seat(0)));

            houseMatches.Execute(_fsm);

            Assert.AreEqual(475, Value(_housePile, "Chips"));
            Assert.AreEqual(25, Value(_housePile, "Bet"));
            Assert.AreEqual(50, PotNow);
        }

        [Test]
        public void PlaceBet_SeveralBettors_EachPayTheAmount()
        {
            GiveChips(100, 100, 3);

            Bets(Everyone, PlaceBetAction.Amount.Fixed, 5).Execute(_fsm);

            Assert.AreEqual(95, Chips(0));
            Assert.AreEqual(95, Chips(1));
            Assert.AreEqual(0, Chips(2), "the short stack pays what it has");
            Assert.AreEqual(13, PotNow);
        }

        [Test]
        public void PlaceBet_NothingMoves_ForAnAmountOfZeroOrLess_OrABettorWithoutChips()
        {
            GiveChips(100);

            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 0).Execute(_fsm);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, -20).Execute(_fsm);
            Bets(Seat(1), PlaceBetAction.Amount.Fixed, 10).Execute(_fsm); // seat 1 was never given chips

            Assert.AreEqual(100, Chips(0), "a negative bet does not pay the bettor");
            Assert.AreEqual(0, PotNow);
            Assert.AreEqual(0, Chips(1));
        }

        [Test]
        public void PlaceBet_WithoutABetValue_OnlyMovesTheChips()
        {
            GiveChips(100);
            var block = NewBlock<PlaceBetAction>(("bettor", Seat(0)), ("pot", Pot), ("amount", PlaceBetAction.Amount.Fixed),
                ("fixedAmount", 10), ("betProperty", ""));

            block.Execute(_fsm);

            Assert.AreEqual(90, Chips(0));
            Assert.AreEqual(10, PotNow);
            Assert.IsFalse(_piles[0].CustomProperties.ContainsKey("Bet"));
        }

        // ── Pay Out Pot ────────────────────────────────────────────────────────────

        private PayOutPotAction PaysTo(params ActionActorParams[] candidates) =>
            NewBlock<PayOutPotAction>(("pot", Pot), ("candidates", candidates));

        [Test]
        public void PayOutPot_OneWinner_TakesTheWholePot()
        {
            GiveChips(60, 60);
            _potPile.SetCustomProperties("Pot", 80);

            PaysTo(Seat(1)).Execute(_fsm);

            Assert.AreEqual(140, Chips(1));
            Assert.AreEqual(60, Chips(0));
            Assert.AreEqual(0, PotNow, "the pot is empty afterwards");
        }

        [Test]
        public void PayOutPot_ATie_SharesThePotEqually()
        {
            GiveChips(10, 10);
            _potPile.SetCustomProperties("Pot", 80);

            PaysTo(Seat(0, 1)).Execute(_fsm);

            Assert.AreEqual(50, Chips(0));
            Assert.AreEqual(50, Chips(1));
            Assert.AreEqual(0, PotNow);
        }

        [Test]
        public void PayOutPot_ChipsThatDoNotDivide_GoToTheFirstWinners_AndNoneIsLost()
        {
            GiveChips(0, 0, 0);
            _potPile.SetCustomProperties("Pot", 50);

            PaysTo(Everyone).Execute(_fsm);

            Assert.AreEqual(17, Chips(0));
            Assert.AreEqual(17, Chips(1));
            Assert.AreEqual(16, Chips(2));
            Assert.AreEqual(0, PotNow);
            Assert.AreEqual(50, ChipsOnTheTable);
        }

        [Test]
        public void PayOutPot_APlayerAndTheHouse_CanShareAPot()
        {
            GiveChips(75);
            _housePile.SetCustomProperties("Chips", 475);
            _potPile.SetCustomProperties("Pot", 50);

            PaysTo(Seat(0), House).Execute(_fsm);

            Assert.AreEqual(100, Chips(0));
            Assert.AreEqual(500, Value(_housePile, "Chips"));
        }

        [Test]
        public void PayOutPot_HighestValue_PaysTheBestHand_AndSharesBetweenEqualHands()
        {
            GiveChips(0, 0, 0);
            _potPile.SetCustomProperties("Pot", 90);
            _piles[0].SetCustomProperties("HandScore", 7);
            _piles[1].SetCustomProperties("HandScore", 9);
            _piles[2].SetCustomProperties("HandScore", 9);
            var block = NewBlock<PayOutPotAction>(("pot", Pot), ("candidates", new[] { Everyone }),
                ("winners", PayOutPotAction.Winners.HighestValue), ("rankProperty", "HandScore"));

            block.Execute(_fsm);

            Assert.AreEqual(0, Chips(0));
            Assert.AreEqual(45, Chips(1));
            Assert.AreEqual(45, Chips(2));
        }

        [Test]
        public void PayOutPot_LowestValue_PaysTheLowest()
        {
            GiveChips(0, 0, 0);
            _potPile.SetCustomProperties("Pot", 30);
            _piles[0].SetCustomProperties("Rank", 3);
            _piles[1].SetCustomProperties("Rank", 1);
            _piles[2].SetCustomProperties("Rank", 2);
            var block = NewBlock<PayOutPotAction>(("pot", Pot), ("candidates", new[] { Everyone }),
                ("winners", PayOutPotAction.Winners.LowestValue), ("rankProperty", "Rank"));

            block.Execute(_fsm);

            Assert.AreEqual(30, Chips(1));
        }

        [Test]
        public void PayOutPot_AFoldedOrEliminatedPlayer_NeverWins_EvenWithTheBestHand()
        {
            GiveChips(0, 0, 0);
            _potPile.SetCustomProperties("Pot", 60);
            _piles[0].SetCustomProperties("HandScore", 99);
            _piles[0].SetCustomProperties("Folded", 1);
            _piles[1].SetCustomProperties("HandScore", 50);
            _players[1].IsEliminated = true;
            _piles[2].SetCustomProperties("HandScore", 5);
            var block = NewBlock<PayOutPotAction>(("pot", Pot), ("candidates", new[] { Everyone }),
                ("winners", PayOutPotAction.Winners.HighestValue), ("rankProperty", "HandScore"), ("foldedProperty", "Folded"));

            block.Execute(_fsm);

            Assert.AreEqual(60, Chips(2), "the only player still in takes the pot");
            Assert.AreEqual(0, Chips(0));
            Assert.AreEqual(0, Chips(1));
        }

        [Test]
        public void PayOutPot_WithNobodyLeftToWin_LeavesThePotAlone()
        {
            _potPile.SetCustomProperties("Pot", 60);
            foreach (var pile in _piles) pile.SetCustomProperties("Folded", 1);
            var block = NewBlock<PayOutPotAction>(("pot", Pot), ("candidates", new[] { Everyone }), ("foldedProperty", "Folded"));

            block.Execute(_fsm);

            Assert.AreEqual(60, PotNow);
        }

        [Test]
        public void PayOutPot_APlayerListedTwice_IsPaidOnce()
        {
            GiveChips(0, 0);
            _potPile.SetCustomProperties("Pot", 40);

            PaysTo(Seat(0), Seat(0), Seat(1)).Execute(_fsm);

            Assert.AreEqual(20, Chips(0));
            Assert.AreEqual(20, Chips(1));
        }

        [Test]
        public void Split_SharesAlwaysAddUpToTheTotal()
        {
            for (var total = 0; total <= 60; total++)
            for (var shares = 1; shares <= 7; shares++)
            {
                var split = BettingRules.Split(total, shares);
                Assert.AreEqual(shares, split.Length);
                Assert.AreEqual(total, split.Sum(), $"{total} between {shares}");
                Assert.LessOrEqual(split.Max() - split.Min(), 1, $"{total} between {shares}: as even as whole chips allow");
            }
            Assert.IsEmpty(BettingRules.Split(10, 0));
        }

        // ── Betting Round Over ─────────────────────────────────────────────────────

        [Test]
        public void RoundOver_IsFalse_WhileSomeoneStillOwesChips()
        {
            GiveChips(100, 100, 100);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 20).Execute(_fsm);
            Bets(Seat(1), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);

            Assert.IsFalse(RoundOver().Verify(_fsm), "seat 2 has not matched the bet");
        }

        [Test]
        public void RoundOver_IsTrue_WhenEveryoneHasMatchedTheHighestBet()
        {
            GiveChips(100, 100, 100);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 20).Execute(_fsm);
            Bets(Seat(1), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);
            Bets(Seat(2), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);

            Assert.IsTrue(RoundOver().Verify(_fsm));
        }

        [Test]
        public void RoundOver_ARaise_ReopensTheRound()
        {
            GiveChips(100, 100, 100);
            Bets(Everyone, PlaceBetAction.Amount.Fixed, 20).Execute(_fsm);
            Assert.IsTrue(RoundOver().Verify(_fsm));

            Bets(Seat(2), PlaceBetAction.Amount.Fixed, 30).Execute(_fsm); // a raise

            Assert.IsFalse(RoundOver().Verify(_fsm), "seats 0 and 1 are behind again");
        }

        [Test]
        public void RoundOver_APlayerWhoIsAllIn_DoesNotHaveToMatch()
        {
            GiveChips(100, 100, 15);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 40).Execute(_fsm);
            Bets(Seat(1), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);
            Bets(Seat(2), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm); // all in for 15

            Assert.IsTrue(RoundOver().Verify(_fsm));
        }

        [Test]
        public void RoundOver_APlayerWhoFolded_DoesNotHaveToMatch()
        {
            GiveChips(100, 100, 100);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 40).Execute(_fsm);
            Bets(Seat(1), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);
            Assert.IsFalse(RoundOver().Verify(_fsm));

            _piles[2].SetCustomProperties("Folded", 1);

            Assert.IsTrue(RoundOver().Verify(_fsm));
        }

        [Test]
        public void RoundOver_AnEliminatedPlayer_IsNotWaitedFor()
        {
            GiveChips(100, 100, 100);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 40).Execute(_fsm);
            Bets(Seat(1), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);

            _players[2].IsEliminated = true;

            Assert.IsTrue(RoundOver().Verify(_fsm));
        }

        [Test]
        public void RoundOver_IsTrue_OnceOnlyOnePlayerIsLeftInTheHand()
        {
            GiveChips(100, 100, 100);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 40).Execute(_fsm);
            _piles[1].SetCustomProperties("Folded", 1);
            _piles[2].SetCustomProperties("Folded", 1);

            Assert.IsTrue(RoundOver().Verify(_fsm));
        }

        [Test]
        public void RoundOver_WithAnActedValue_WaitsUntilEveryoneHasHadATurn()
        {
            GiveChips(100, 100, 100);
            foreach (var pile in _piles) pile.SetCustomProperties("Acted", 0);

            Assert.IsTrue(RoundOver().Verify(_fsm), "without the acted value, a round nobody bet in is settled at once");
            Assert.IsFalse(RoundOver("Acted").Verify(_fsm), "with it, nobody has had a turn yet");

            _piles[0].SetCustomProperties("Acted", 1); // checks
            _piles[1].SetCustomProperties("Acted", 1); // checks
            Assert.IsFalse(RoundOver("Acted").Verify(_fsm), "seat 2 has not had a turn");

            _piles[2].SetCustomProperties("Acted", 1); // checks
            Assert.IsTrue(RoundOver("Acted").Verify(_fsm));
        }

        // ── A whole betting round, then a showdown ─────────────────────────────────

        [Test]
        public void AWholeRound_BetRaiseShortCallFold_ThenTheBestHandIsPaid_AndChipsAreConserved()
        {
            GiveChips(200, 120, 35);
            const int total = 355;
            var roundOver = RoundOver("Acted");
            foreach (var pile in _piles) { pile.SetCustomProperties("Acted", 0); pile.SetCustomProperties("Folded", 0); }

            void Acts(int seat, Action move)
            {
                move();
                _piles[seat].SetCustomProperties("Acted", 1);
                Assert.AreEqual(total, ChipsOnTheTable, $"after seat {seat} acted");
            }

            // Seat 0 bets 20.
            Acts(0, () => Bets(Seat(0), PlaceBetAction.Amount.Fixed, 20).Execute(_fsm));
            Assert.IsFalse(roundOver.Verify(_fsm));

            // Seat 1 raises: calls the 20, then bets 30 more.
            Acts(1, () =>
            {
                Bets(Seat(1), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm);
                Bets(Seat(1), PlaceBetAction.Amount.Fixed, 30).Execute(_fsm);
            });
            Assert.AreEqual(50, Bet(1));
            Assert.IsFalse(roundOver.Verify(_fsm));

            // Seat 2 calls with everything it has: 35 of the 50.
            Acts(2, () => Bets(Seat(2), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm));
            Assert.AreEqual(0, Chips(2));
            Assert.IsFalse(roundOver.Verify(_fsm), "seat 0 still owes 30");

            // Seat 0 calls.
            Acts(0, () => Bets(Seat(0), PlaceBetAction.Amount.MatchHighestBet).Execute(_fsm));
            Assert.AreEqual(50, Bet(0));
            Assert.IsTrue(roundOver.Verify(_fsm), "two players matched, the third is all in");
            Assert.AreEqual(135, PotNow);

            // Showdown: seats 1 and 2 hold equal best hands.
            _piles[0].SetCustomProperties("HandScore", 4);
            _piles[1].SetCustomProperties("HandScore", 8);
            _piles[2].SetCustomProperties("HandScore", 8);
            NewBlock<PayOutPotAction>(("pot", Pot), ("candidates", new[] { Everyone }),
                ("winners", PayOutPotAction.Winners.HighestValue), ("rankProperty", "HandScore"), ("foldedProperty", "Folded")).Execute(_fsm);

            Assert.AreEqual(150, Chips(0));
            Assert.AreEqual(70 + 68, Chips(1), "the odd chip goes to the first winner");
            Assert.AreEqual(67, Chips(2));
            Assert.AreEqual(0, PotNow);
            Assert.AreEqual(total, ChipsOnTheTable);
        }

        // ── The blocks say what they do ────────────────────────────────────────────

        [Test]
        public void TheBlocks_ReadAsSentences_InBothLanguages()
        {
            var bet = Bets(Seat(0), PlaceBetAction.Amount.Fixed, 25);
            Assert.AreEqual("player 0 bets 25 into the pot on system pile 0", bet.Describe());
            Assert.AreEqual("玩家 0下注 25 到系統牌區 0的底池", DealText.In(DealLanguage.TraditionalChinese, bet.Describe));

            var allIn = Bets(Seat(0), PlaceBetAction.Amount.Everything);
            StringAssert.Contains("all in", allIn.Describe());

            var pay = PaysTo(Seat(0), House);
            Assert.AreEqual("the pot on system pile 0 is paid to player 0 and system pile 1, shared equally", pay.Describe());

            StringAssert.StartsWith("the betting round is over", RoundOver().Describe());
            StringAssert.StartsWith("下注輪結束", DealText.In(DealLanguage.TraditionalChinese, RoundOver().Describe));
        }

        // ── Value Label ────────────────────────────────────────────────────────────

        [Test]
        public void APile_AnnouncesAValueWhenItIsSet()
        {
            var heard = new List<(string key, int value)>();
            _potPile.CustomPropertyChanged += (key, value) => heard.Add((key, (int)value.value));

            _potPile.SetCustomProperties("Pot", 40);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 0).Execute(_fsm); // moves nothing: nothing to announce
            BettingRules.Write(_potPile, "Pot", 55);

            CollectionAssert.AreEqual(new[] { ("Pot", 40), ("Pot", 55) }, heard);
        }

        [Test]
        public void ValueLabel_ShowsTheValue_AndFollowsItWhenItChanges()
        {
            var text = NewObject("Label").AddComponent<TextMeshProUGUI>();
            var label = text.gameObject.AddComponent<ValueLabel>();
            SetField(label, "format", "Pot {0}");
            SetField(label, "textWhenUnset", "Pot -");

            label.Bind(_potPile, "Pot");
            Assert.AreEqual("Pot -", text.text, "before the value was ever set");

            GiveChips(100);
            Bets(Seat(0), PlaceBetAction.Amount.Fixed, 30).Execute(_fsm);
            Assert.AreEqual("Pot 30", text.text, "the label follows the bet without being asked");

            _potPile.SetCustomProperties("Other", 7);
            Assert.AreEqual("Pot 30", text.text, "another value of the same pile does not disturb it");

            PaysTo(Seat(0)).Execute(_fsm);
            Assert.AreEqual("Pot 0", text.text);
        }

        [Test]
        public void ValueLabel_BoundToAnotherPile_StopsFollowingTheFirst()
        {
            var text = NewObject("Label").AddComponent<TextMeshProUGUI>();
            var label = text.gameObject.AddComponent<ValueLabel>();
            label.Bind(_piles[0], "Chips");
            GiveChips(100, 60);
            Assert.AreEqual("100", text.text);

            label.Bind(_piles[1]);
            Assert.AreEqual("60", text.text);

            _piles[0].SetCustomProperties("Chips", 1);
            Assert.AreEqual("60", text.text);
        }
    }
}
