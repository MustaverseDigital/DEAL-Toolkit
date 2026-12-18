using System.Linq;
using Mustaverse.DEAL.EditorTools.Table;
using Mustaverse.DEAL.EditorTools.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// 牌桌視窗（開源）：牌桌描述的分組與順序、兩個時刻之間改了什麼、牌怎麼寫在小方塊上、
    /// 長牌堆收起成「+N」、輪到的座位有標記，以及沒有外掛時那一列鎖住的說明。
    /// </summary>
    public class TableWindowTests
    {
        private static DealTableCard Card(string id, int rank, string suit) => new DealTableCard { Id = id, Rank = rank, Suit = suit, Name = id };

        /// <summary>Four seats with two cards each, a board of three, a pot value, and a source with the rest of a deck.</summary>
        private static DealTable Holdem(int turn = 1)
        {
            var table = new DealTable { State = "Flop", Turn = turn };
            string[] suits = { "Spade", "Heart", "Diamond", "Club" };
            var deck = Enumerable.Range(0, 52).Select(i => Card(suits[i / 13] + "_" + (i % 13 + 1), i % 13 + 1, suits[i / 13])).ToList();
            int next = 0;
            for (int s = 0; s < 4; s++)
            {
                var hand = table.AddPile(DealTableGroupKind.Seat, s, "Hand");
                hand.Cards.Add(deck[next++]);
                hand.Cards.Add(deck[next++]);
                hand.SetValue("Chips", (200 - s * 10).ToString());
            }
            var board = table.AddPile(DealTableGroupKind.Table, -1, "Board");
            for (int i = 0; i < 3; i++) board.Cards.Add(deck[next++]);
            board.SetValue("Pot", "40");
            var source = table.AddPile(DealTableGroupKind.Sources, -1, "Deck");
            while (next < 52) source.Cards.Add(deck[next++]);
            table.Arrange();
            return table;
        }

        private static DealTable Copy(DealTable t) => JsonUtility.FromJson<DealTable>(JsonUtility.ToJson(t));

        [Test]
        public void Groups_AreInReadingOrder_TableSourcesThenSeats()
        {
            var table = new DealTable();
            table.AddPile(DealTableGroupKind.Seat, 2, "Hand");
            table.AddPile(DealTableGroupKind.Other, -1, "(between piles)");
            table.AddPile(DealTableGroupKind.Seat, 0, "Hand");
            table.AddPile(DealTableGroupKind.Sources, -1, "Deck");
            table.AddPile(DealTableGroupKind.Table, -1, "Board");
            table.Arrange();
            Assert.That(table.Groups.Select(g => g.Key), Is.EqualTo(new[] { "table", "sources", "seat0", "seat2" }),
                "an empty group of cards between piles says nothing and is dropped");
        }

        [Test]
        public void PileKeys_AreUniqueOnTheTable()
        {
            var table = new DealTable();
            var a = table.AddPile(DealTableGroupKind.Table, -1, "Board");
            var b = table.AddPile(DealTableGroupKind.Table, -1, "Board");
            var c = table.AddPile(DealTableGroupKind.Seat, 1, "Board");
            Assert.That(new[] { a.Key, b.Key, c.Key }, Is.EqualTo(new[] { "table/Board", "table/Board#2", "seat1/Board" }));
            Assert.That(table.Pile("table/Board#2"), Is.SameAs(b));
        }

        [Test]
        public void Changes_MarkMovedCards_ChangedValues_PilesThatLost_AndTheTurn()
        {
            var before = Holdem(turn: 1);
            var after = Copy(before);
            var deck = after.Pile("source/Deck");
            var turned = deck.Cards[0];
            deck.Cards.RemoveAt(0);
            after.Pile("table/Board").Cards.Add(turned);
            after.Pile("table/Board").SetValue("Pot", "60");
            after.Pile("seat1/Hand").SetValue("Chips", "170");
            after.Pile("seat1/Hand").SetValue("Bet", "20");
            after.Turn = 2;

            var marks = DealTableChanges.Between(before, after);
            Assert.That(marks.Cards, Is.EquivalentTo(new[] { turned.Id }), "only the card that moved");
            Assert.That(marks.ValueChanged("table/Board", "Pot", out var pot), Is.True);
            Assert.That(pot, Is.EqualTo("40"));
            Assert.That(marks.ValueChanged("seat1/Hand", "Chips", out var chips) && chips == "190", Is.True);
            Assert.That(marks.ValueChanged("seat1/Hand", "Bet", out var bet) && bet == null, Is.True, "a new value has no before");
            Assert.That(marks.ValueChanged("seat0/Hand", "Chips", out _), Is.False);
            Assert.That(marks.PilesThatLost, Is.EquivalentTo(new[] { "source/Deck" }));
            Assert.That(marks.TurnChanged, Is.True);
            Assert.That(marks.StateChanged, Is.False);
        }

        [Test]
        public void Changes_WithoutAnEarlierTable_MarkNothing()
        {
            Assert.That(DealTableChanges.Between(null, Holdem()).IsEmpty, Is.True);
            Assert.That(DealTableChanges.Between(Holdem(), Copy(Holdem())).IsEmpty, Is.True, "the same table twice");
        }

        [Test]
        public void Signature_ChangesWithAValue_NotWithACopy()
        {
            var a = Holdem();
            var b = Copy(a);
            Assert.That(b.Signature(), Is.EqualTo(a.Signature()));
            b.Pile("table/Board").SetValue("Pot", "41");
            Assert.That(b.Signature(), Is.Not.EqualTo(a.Signature()));
        }

        [Test]
        public void CardText_RankAndSuit_UnknownAndNamedCards()
        {
            Assert.That(DealCardText.Chip(Card("x", 10, "Heart")), Is.EqualTo("10♥"));
            Assert.That(DealCardText.Chip(Card("x", 1, "Spade")), Is.EqualTo("A♠"));
            Assert.That(DealCardText.Chip(Card("x", 13, "Club")), Is.EqualTo("K♣"));
            Assert.That(DealCardText.Chip(new DealTableCard { Id = "h", Unknown = true, Name = "HiddenCard" }), Is.EqualTo("?"));
            Assert.That(DealCardText.Chip(new DealTableCard { Id = "g", Name = "Gem_Ruby_Brilliant" }, 10), Is.EqualTo("Gem_Ruby_…"));
            Assert.That(DealCardText.IsRed("Diamond") && DealCardText.IsRed("Heart") && !DealCardText.IsRed("Club"), Is.True);
            Assert.That(DealTableView.Colour(Card("x", 5, "Diamond")), Is.EqualTo(DealCardColour.Red));
            Assert.That(DealTableView.Colour(Card("x", 5, "Spade")), Is.EqualTo(DealCardColour.Black));
        }

        [Test]
        public void View_CutsLongPiles_MarksTheTurn_AndWhatChanged()
        {
            var before = Holdem(turn: 1);
            var after = Copy(before);
            var deck = after.Pile("source/Deck");
            var turned = deck.Cards[0];
            deck.Cards.RemoveAt(0);
            after.Pile("table/Board").Cards.Add(turned);
            after.Pile("table/Board").SetValue("Pot", "60");
            var marks = DealTableChanges.Between(before, after);

            var options = new DealTableView.Options();
            var view = DealTableView.Build(after, marks, options);

            var source = view.Q("cards-source/Deck");
            Assert.That(source.Query(className: "deal-chip--card").ToList().Count, Is.EqualTo(DealTableView.ShownWhenCut));
            var more = source.Q<Button>(className: "deal-chip--more");
            Assert.That(more.text, Is.EqualTo("+" + (40 - DealTableView.ShownWhenCut)));

            options.Expanded.Add("source/Deck");
            var open = DealTableView.Build(after, marks, options).Q("cards-source/Deck");
            Assert.That(open.Query(className: "deal-chip--card").ToList().Count, Is.EqualTo(40));

            var groups = view.Query(className: "deal-table__group").ToList();
            Assert.That(groups.Count, Is.EqualTo(6), "the table, the sources and four seats");
            var marked = groups.Where(g => g.ClassListContains("deal-card--marked")).Select(g => g.name).ToList();
            Assert.That(marked, Is.EqualTo(new[] { "group-seat1" }), "only the seat whose turn it is");

            var board = view.Q("cards-table/Board").Query<Label>(className: "deal-chip--card").ToList();
            Assert.That(board.Count, Is.EqualTo(4));
            Assert.That(board.Count(c => c.ClassListContains("deal-chip--changed")), Is.EqualTo(1));
            Assert.That(board.Last().ClassListContains("deal-chip--changed"), Is.True);
            var pot = view.Q("values-table/Board").Q(className: "deal-chip--changed");
            Assert.That(pot, Is.Not.Null);
            Assert.That(pot.Q<Label>(className: "deal-chip__before").text, Is.EqualTo("40"));
            Assert.That(pot.Q<Label>(className: "deal-chip__value").text, Is.EqualTo("60"));
        }

        /// <summary>Only the given add-ons are registered while it lives; the ones before come back after.</summary>
        private sealed class OnlyAddOns : System.IDisposable
        {
            private readonly System.Collections.Generic.List<DealTableAddOn> _before;
            private readonly bool _hadView;
            private readonly string _view;

            public OnlyAddOns(params DealTableAddOn[] addOns)
            {
                _before = DealTableAddOn.All.ToList();
                foreach (var a in _before) DealTableAddOn.Unregister(a);
                foreach (var a in addOns) DealTableAddOn.Register(a);
                _hadView = UnityEditor.EditorPrefs.HasKey(DealTableWindow.ViewPrefsKey);
                _view = UnityEditor.EditorPrefs.GetString(DealTableWindow.ViewPrefsKey, "");
                UnityEditor.EditorPrefs.DeleteKey(DealTableWindow.ViewPrefsKey);
            }

            public void Dispose()
            {
                foreach (var a in DealTableAddOn.All.ToList()) DealTableAddOn.Unregister(a);
                foreach (var a in _before) DealTableAddOn.Register(a);
                if (_hadView) UnityEditor.EditorPrefs.SetString(DealTableWindow.ViewPrefsKey, _view);
                else UnityEditor.EditorPrefs.DeleteKey(DealTableWindow.ViewPrefsKey);
            }
        }

        /// <summary>An add-on that draws the table its own way and remembers what it was given.</summary>
        private sealed class DrawingAddOn : DealTableAddOn
        {
            public DealTable Given;
            public DealTableMarks GivenMarks;
            public int Draws;
            public override bool DrawsTable => true;
            public override string TableViewName(DealTableWindow window) => "Drawn";
            public override VisualElement DrawTable(DealTableWindow window, DealTable table, DealTableMarks marks)
            {
                Given = table;
                GivenMarks = marks;
                Draws++;
                return new Label("drawn") { name = "drawn-by-add-on" };
            }
        }

        private sealed class PanelAddOn : DealTableAddOn
        {
            public override int Order => -5;
            public override VisualElement CreatePanel(DealTableWindow window) => new Label("panel") { name = "panel-by-add-on" };
        }

        private sealed class TopBarAddOn : DealTableAddOn
        {
            public override VisualElement TopBar(DealTableWindow window) => new Label("switch") { name = "bar-by-add-on" };
        }

        [Test]
        public void AnAddOnsControl_GoesInTheTopBar_AndNothingWithoutOne()
        {
            var window = ScriptableObject.CreateInstance<DealTableWindow>();
            try
            {
                using (new OnlyAddOns())
                {
                    window.CreateGUI();
                    Assert.That(window.rootVisualElement.Q("bar-by-add-on"), Is.Null);
                }
                using (new OnlyAddOns(new TopBarAddOn()))
                {
                    window.CreateGUI();
                    var control = window.rootVisualElement.Q("bar-by-add-on");
                    Assert.That(control, Is.Not.Null, "the add-on's control is in the window");
                    Assert.That(control.parent.Q<Label>(className: "deal-text--title"), Is.Not.Null, "beside the window's title");
                }
            }
            finally
            {
                Object.DestroyImmediate(window);
            }
        }

        [Test]
        public void Window_ShowsALockedRow_WhenNoAddOn_AndAnAddOnsTableOnRequest()
        {
            var window = ScriptableObject.CreateInstance<DealTableWindow>();
            try
            {
                using (new OnlyAddOns())
                {
                    window.CreateGUI();
                    var root = window.rootVisualElement;
                    var locked = root.Q("table-locked-row");
                    Assert.That(locked, Is.Not.Null, "without an add-on, one locked row");
                    string said = string.Join(" ", locked.Query<Label>().ToList().Select(l => l.text));
                    Assert.That(said.ToLowerInvariant(), Does.Contain("timeline"), "the locked row names the timeline");
                    Assert.That(said.ToLowerInvariant(), Does.Contain("graphic"), "and the graphic view");
                    Assert.That(said.ToLowerInvariant(), Does.Contain("game screen"), "and the labels on the game screen");
                    Assert.That(root.Q("table-view-switch"), Is.Null, "no switch without a drawing add-on");
                    Assert.That(root.Q("table-no-game"), Is.Not.Null, "no game runs in an edit-mode test");

                    window.ShowTable(Holdem(), new DealTableMarks(), "after event 3 of 9");
                    Assert.That(window.ShowingLive, Is.False);
                    Assert.That(window.ShowingAddOnView, Is.False);
                    Assert.That(root.Q<Label>("table-caption").text, Is.EqualTo("after event 3 of 9"));
                    Assert.That(root.Q("table-no-game"), Is.Null);
                    Assert.That(root.Query(className: "deal-table__group").ToList().Count, Is.EqualTo(6));
                    Assert.That(root.Q<ScrollView>("table-page").mode, Is.EqualTo(ScrollViewMode.Vertical), "the list wraps to the window's width");

                    window.ShowLive();
                    Assert.That(window.ShowingLive, Is.True);
                    Assert.That(root.Q("table-no-game"), Is.Not.Null);
                }
            }
            finally
            {
                Object.DestroyImmediate(window);
            }
        }

        [Test]
        public void AddOns_AreKeptInAFixedOrder_AndOneOfEachType()
        {
            var drawing = new DrawingAddOn();
            var panel = new PanelAddOn();
            using (new OnlyAddOns(drawing, panel))
            {
                Assert.That(DealTableAddOn.All, Is.EqualTo(new DealTableAddOn[] { panel, drawing }), "lower Order first, whatever the order of registering");
                var second = new PanelAddOn();
                DealTableAddOn.Register(second);
                Assert.That(DealTableAddOn.All.Count, Is.EqualTo(2));
                Assert.That(DealTableAddOn.All[0], Is.SameAs(second), "a second one of a type takes the first one's place");
                Assert.That(DealTableAddOn.TableView, Is.SameAs(drawing));
                DealTableAddOn.Unregister(drawing);
                Assert.That(DealTableAddOn.TableView, Is.Null);
            }
        }

        [Test]
        public void ADrawingAddOn_GetsTheSameTableTheListWould_AndTheSwitchChoosesBetweenThem()
        {
            var drawing = new DrawingAddOn();
            var window = ScriptableObject.CreateInstance<DealTableWindow>();
            try
            {
                using (new OnlyAddOns(drawing, new PanelAddOn()))
                {
                    window.CreateGUI();
                    var root = window.rootVisualElement;
                    Assert.That(root.Q("table-view-switch"), Is.Not.Null, "the switch shows once a drawing add-on is registered");
                    Assert.That(root.Q("panel-by-add-on"), Is.Not.Null, "panels of other add-ons still show");
                    Assert.That(root.Q("table-locked-row"), Is.Null);

                    var table = Holdem();
                    var marks = new DealTableMarks();
                    window.ShowTable(table, marks, "after event 1 of 2");
                    Assert.That(window.ShowingAddOnView, Is.True, "the drawing is the first choice when nothing was chosen");
                    Assert.That(drawing.Given, Is.SameAs(table), "the drawing gets the very table the window shows");
                    Assert.That(drawing.GivenMarks, Is.SameAs(marks));
                    Assert.That(window.ShownTable, Is.SameAs(table));
                    Assert.That(root.Q("drawn-by-add-on"), Is.Not.Null);
                    Assert.That(root.Query(className: "deal-table__group").ToList().Count, Is.EqualTo(0));

                    int draws = drawing.Draws;
                    window.ShowAddOnView(false);
                    Assert.That(UnityEditor.EditorPrefs.GetString(DealTableWindow.ViewPrefsKey), Is.EqualTo("list"), "the choice is remembered");
                    Assert.That(root.Q("drawn-by-add-on"), Is.Null);
                    Assert.That(root.Query(className: "deal-table__group").ToList().Count, Is.EqualTo(6), "the list shows the same table");
                    Assert.That(drawing.Draws, Is.EqualTo(draws), "the list does not ask the add-on to draw");

                    window.ShowAddOnView(true);
                    Assert.That(root.Q("drawn-by-add-on"), Is.Not.Null);
                    Assert.That(drawing.Given, Is.SameAs(table));
                }
            }
            finally
            {
                Object.DestroyImmediate(window);
            }
        }
    }
}
