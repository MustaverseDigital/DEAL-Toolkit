using System;
using System.Collections.Generic;
using Mustaverse.DEAL.EditorTools.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.EditorTools.Table
{
    /// <summary>
    /// What is on the table, without any art: one block per group (the table's own piles, the card
    /// sources, each seat), cards as chips in order, stored values, whose turn it is and the flow state.
    /// While a game runs it follows the game and marks what just changed. An add-on
    /// (<see cref="DealTableAddOn"/>) can put a panel under it and show a table of its own instead.
    /// </summary>
    public class DealTableWindow : EditorWindow
    {
        /// <summary>How often the live table is read, in seconds.</summary>
        public const double ReadEvery = 0.25;

        /// <summary>The live view is built again at most this often while a game runs, in seconds.</summary>
        public const double BuildEvery = 0.5;

        [SerializeField] private bool chinese;

        // Unity keeps an editor window's private fields across a script reload (entering Play Mode); none of
        // these may come back from the last session, so all are marked [NonSerialized].
        [NonSerialized] private readonly HashSet<string> _expanded = new HashSet<string>(StringComparer.Ordinal);
        [NonSerialized] private ScrollView _page;
        [NonSerialized] private VisualElement _header;
        [NonSerialized] private VisualElement _addOnPanel;

        [NonSerialized] private DealTable _live;
        [NonSerialized] private string _liveSignature;
        [NonSerialized] private DealTableMarks _liveMarks = new DealTableMarks();
        [NonSerialized] private bool _gameRunning;

        [NonSerialized] private DealTable _own;
        [NonSerialized] private DealTableMarks _ownMarks;
        [NonSerialized] private string _ownCaption;

        [NonSerialized] private double _nextRead;
        [NonSerialized] private double _nextBuild;
        /// <summary>The live table as last shown: what changed is marked against it.</summary>
        [NonSerialized] private DealTable _liveShown;
        [NonSerialized] private string _shownSignature;
        [NonSerialized] private Vector2 _builtForArea;

        /// <summary>Where the user's choice between the list and an add-on's drawing is kept (this user's editor settings).</summary>
        public const string ViewPrefsKey = "Mustaverse.DEAL.Table.View";

        [MenuItem("Tools/DEAL/Table")]
        public static DealTableWindow Open()
        {
            var window = GetWindow<DealTableWindow>();
            window.titleContent = new GUIContent("DEAL Table");
            window.minSize = new Vector2(520, 360);
            return window;
        }

        // ── what an add-on and other tools can use ──

        /// <summary>Texts in Traditional Chinese instead of English.</summary>
        public bool Chinese
        {
            get => chinese;
            set
            {
                if (chinese == value) return;
                chinese = value;
                BuildAll();
            }
        }

        /// <summary>The English or the Chinese text, as the window reads.</summary>
        public string Say(string english, string traditionalChinese) => chinese ? traditionalChinese : english;

        /// <summary>True while a game runs in Play Mode and its flow has started.</summary>
        public bool GameRunning => _gameRunning;

        /// <summary>The table as last read from the running game, or null.</summary>
        public DealTable LiveTable => _live;

        /// <summary>True when the window shows the running game (or the notice that none runs), not an add-on's table.</summary>
        public bool ShowingLive => _own == null;

        /// <summary>The caption shown while an add-on's table is shown.</summary>
        public string Caption => _ownCaption;

        /// <summary>The table shown right now: the add-on's own, or the live one (null when no game runs).</summary>
        public DealTable ShownTable => _own ?? _live;

        /// <summary>
        /// Shows <paramref name="table"/> instead of the live table, with <paramref name="marks"/> marked as just
        /// changed and <paramref name="caption"/> in the header (e.g. "event 812 of 2836").
        /// </summary>
        public void ShowTable(DealTable table, DealTableMarks marks, string caption)
        {
            if (table == null)
            {
                ShowLive();
                return;
            }
            _own = table;
            _ownMarks = marks ?? new DealTableMarks();
            _ownCaption = caption ?? "";
            RefreshHeader();
            RefreshTable(force: true);
        }

        /// <summary>Goes back to showing the running game.</summary>
        public void ShowLive()
        {
            if (_own == null) return;
            _own = null;
            _ownMarks = null;
            _ownCaption = null;
            RefreshHeader();
            RefreshTable(force: true);
        }

        /// <summary>True when an add-on draws the table and the user chose it over the list.</summary>
        public bool ShowingAddOnView => DealTableAddOn.TableView != null && EditorPrefs.GetString(ViewPrefsKey, "addon") != "list";

        /// <summary>
        /// Switches between the list (false) and the drawing of the registered add-on (true). The choice is
        /// kept in this user's editor settings. Without such an add-on the list is always shown.
        /// </summary>
        public void ShowAddOnView(bool addOnView)
        {
            EditorPrefs.SetString(ViewPrefsKey, addOnView ? "addon" : "list");
            RefreshHeader();
            RefreshTable(force: true);
        }

        /// <summary>
        /// The size of the space the table is drawn in: the page as a whole, so a scroll bar coming or going does
        /// not change it (an add-on should leave room for one).
        /// </summary>
        public Vector2 TableArea => _page == null ? Vector2.zero : _page.layout.size;

        /// <summary>Draws the table shown now again (an add-on whose drawing changed, e.g. a card was chosen).</summary>
        public void RedrawTable() => RefreshTable(force: true);

        /// <summary>Reads the running game now instead of at the next tick.</summary>
        public void ReadNow()
        {
            _nextRead = 0;
            Tick();
        }

        // ── window ──

        public void CreateGUI()
        {
            DealThemes.Attach(rootVisualElement);
            rootVisualElement.focusable = true;
            BuildAll();
        }

        private void OnEnable()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            foreach (var addOn in DealTableAddOn.All) addOn.Closed(this);
            DealThemes.Detach(rootVisualElement);
        }

        private void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode && change != PlayModeStateChange.EnteredPlayMode) return;
            _live = null;
            _liveShown = null;
            _liveSignature = null;
            _liveMarks = new DealTableMarks();
            _gameRunning = false;
            _nextRead = 0;
            RefreshHeader();
            RefreshTable(force: true);
        }

        private void BuildAll()
        {
            var root = rootVisualElement;
            if (root == null) return;
            root.Clear();
            _header = new VisualElement();
            root.Add(_header);
            _page = DealUi.Page();
            _page.name = "table-page";
            // an add-on's drawing is laid out for the space it gets: draw it again when that space changes
            _page.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (!ShowingAddOnView || _page == null) return;
                var area = TableArea;
                if (Mathf.Abs(area.x - _builtForArea.x) < 1f && Mathf.Abs(area.y - _builtForArea.y) < 1f) return;
                RefreshTable(force: true);
            });

            _addOnPanel = null;
            var panels = new List<VisualElement>();
            foreach (var addOn in DealTableAddOn.All)
            {
                try
                {
                    var panel = addOn.CreatePanel(this);
                    if (panel != null) panels.Add(panel);
                }
                catch (Exception e)
                {
                    panels.Add(DealUi.Notice("The add-on could not build its panel: " + e.Message, DealNoticeKind.Problem));
                    Debug.LogException(e);
                }
            }
            if (panels.Count == 1) _addOnPanel = panels[0];
            else if (panels.Count > 1)
            {
                _addOnPanel = new VisualElement();
                _addOnPanel.style.flexGrow = 1;
                foreach (var panel in panels) _addOnPanel.Add(panel);
            }

            if (_addOnPanel != null)
            {
                var split = new TwoPaneSplitView(1, PanelHeight(), TwoPaneSplitViewOrientation.Vertical);
                split.name = "table-split";
                split.style.flexGrow = 1;
                split.Add(_page);
                var bottom = new VisualElement();
                bottom.name = "add-on-panel";
                bottom.AddToClassList("deal-table__add-on");
                bottom.Add(_addOnPanel);
                split.Add(bottom);
                root.Add(split);
            }
            else
            {
                root.Add(_page);
                var locked = DealUi.LockedRow(
                    Say("Timeline, graphic view and labels on the game screen", "時間軸、圖像檢視，以及遊戲畫面上的標籤"),
                    Say("Paid edition: a timeline to go back to any moment and see the table and what changed; a graphic view with seats and cards drawn as cards; labels beside each pile and seat on the game screen.",
                        "付費版：時間軸可退回任何一刻，看當時的牌桌和改了什麼；圖像檢視把座位和牌畫出來；遊戲畫面上，每個牌堆和座位旁標出張數和輪到誰。"));
                locked.name = "table-locked-row";
                var strip = DealUi.Stack(locked);
                strip.AddToClassList("deal-table__locked-strip");
                strip.style.paddingLeft = 20;
                strip.style.paddingRight = 20;
                strip.style.paddingTop = 8;
                strip.style.paddingBottom = 4;
                root.Add(strip);
            }
            RefreshHeader();
            RefreshTable(force: true);
        }

        // A drawing of the table needs more height than the list: give the panel under it a little less.
        private float PanelHeight() => ShowingAddOnView
            ? Mathf.Clamp(position.height * 0.38f, 220f, 400f)
            : Mathf.Clamp(position.height * 0.46f, 240f, 440f);

        private void RefreshHeader()
        {
            if (_header == null) return;
            _header.Clear();
            var bar = DealUi.Bar();
            bar.Add(DealUi.Text(Say("Table", "牌桌"), DealTextStyle.Title));
            if (_own != null)
            {
                bar.Add(DealUi.Badge(Say("looking back", "回看中"), DealMeaning.Value));
                var caption = DealUi.Text(_ownCaption);
                caption.name = "table-caption";
                bar.Add(caption);
            }
            else if (_gameRunning)
            {
                bar.Add(DealUi.Badge(Say("live", "即時"), DealMeaning.Status));
            }
            else
            {
                bar.Add(DealUi.Badge(Say("no game", "沒有遊戲"), DealMeaning.Problem));
            }
            bar.Add(DealUi.Spacer());
            if (_own != null && _gameRunning)
            {
                var back = DealUi.Button(Say("Back to live", "回到即時"), () =>
                {
                    ShowLive();
                    foreach (var addOn in DealTableAddOn.All) addOn.ReturnedToLive(this);
                }, DealButtonWeight.Primary);
                back.name = "table-back-to-live";
                bar.Add(back);
            }
            foreach (var addOn in DealTableAddOn.All)
            {
                VisualElement control = null;
                try { control = addOn.TopBar(this); }
                catch (Exception e) { Debug.LogException(e); }
                if (control != null) bar.Add(control);
            }
            var view = DealTableAddOn.TableView;
            if (view != null)
            {
                string name = view.TableViewName(this) ?? Say("Graphic", "圖像");
                var switcher = DealUi.Segmented(null, new[] { name, Say("List", "清單") }, ShowingAddOnView ? 0 : 1, i => ShowAddOnView(i == 0));
                switcher.name = "table-view-switch";
                bar.Add(switcher);
            }
            bar.Add(DealUi.Segmented(null, new[] { "EN", "中文" }, chinese ? 1 : 0, i => Chinese = i == 1));
            _header.Add(bar);
        }

        private void Tick()
        {
            if (EditorApplication.timeSinceStartup < _nextRead) return;
            _nextRead = EditorApplication.timeSinceStartup + ReadEvery;
            try { ReadLive(); }
            catch (Exception e)
            {
                // a game in the middle of starting or stopping; try again at the next tick
                Debug.LogWarning("DEAL Table: could not read the table: " + e.Message);
            }
            foreach (var addOn in DealTableAddOn.All)
            {
                try { addOn.Update(this); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        private void ReadLive()
        {
            var engine = DealTableReader.FindGame();
            bool running = DealTableReader.IsRunning(engine);
            if (running != _gameRunning)
            {
                _gameRunning = running;
                if (!running)
                {
                    _live = null;
                    _liveShown = null;
                    _liveSignature = null;
                    _liveMarks = new DealTableMarks();
                }
                RefreshHeader();
            }
            if (!running)
            {
                if (_own == null) RefreshTable(force: false);
                return;
            }
            var table = DealTableReader.Read(engine);
            string signature = table.Signature();
            if (signature != _liveSignature)
            {
                _live = table;
                _liveSignature = signature;
            }
            // building the view costs more than reading the table: at most every BuildEvery seconds
            if (_own == null && EditorApplication.timeSinceStartup >= _nextBuild) RefreshTable(force: false);
        }

        private void RefreshTable(bool force)
        {
            if (_page == null) return;
            DealTable table;
            DealTableMarks marks;
            string key;
            if (_own != null)
            {
                table = _own;
                marks = _ownMarks;
                key = "own:" + _ownCaption + "\n" + _own.Signature();
            }
            else
            {
                table = _live;
                key = table == null ? (Application.isPlaying ? "waiting" : "none") : "live:" + _liveSignature;
                if (key != _shownSignature && table != null)
                {
                    _liveMarks = DealTableChanges.Between(_liveShown, table);
                    _liveShown = table;
                }
                marks = _liveMarks;
            }
            if (!force && key == _shownSignature) return;
            _shownSignature = key;
            _nextBuild = EditorApplication.timeSinceStartup + BuildEvery;

            var content = _page.contentContainer;
            content.Clear();
            var drawer = ShowingAddOnView ? DealTableAddOn.TableView : null;
            // the list wraps to the window's width; a drawing laid out for a size scrolls both ways
            _page.mode = drawer != null && table != null ? ScrollViewMode.VerticalAndHorizontal : ScrollViewMode.Vertical;
            if (table == null)
            {
                string text = Application.isPlaying
                    ? Say("No DEAL game has started in this scene yet. The table shows here as soon as its flow starts.",
                          "這個場景還沒有 DEAL 遊戲開始。流程一開始，牌桌就會顯示在這裡。")
                    : Say("No game is running. Enter Play Mode with a DEAL game to follow its table here.",
                          "沒有正在進行的遊戲。用 DEAL 遊戲進入 Play Mode，就能在這裡看到牌桌。");
                var notice = DealUi.Notice(text);
                notice.name = "table-no-game";
                content.Add(notice);
                return;
            }
            if (drawer != null)
            {
                _builtForArea = TableArea;
                VisualElement drawn;
                try { drawn = drawer.DrawTable(this, table, marks); }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    drawn = DealUi.Notice("The add-on could not draw the table: " + e.Message, DealNoticeKind.Problem);
                }
                if (drawn != null)
                {
                    content.Add(drawn);
                    return;
                }
            }
            var options = new DealTableView.Options
            {
                Say = Say,
                Expanded = _expanded,
                OnExpand = (pile, open) =>
                {
                    if (open) _expanded.Add(pile);
                    else _expanded.Remove(pile);
                    RefreshTable(force: true);
                },
            };
            content.Add(DealTableView.Build(table, marks, options));
        }
    }
}
