using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools
{
    /// <summary>
    /// The Design Board: one window in which a game built on DEAL can be read and checked without
    /// opening a script.
    ///
    /// - Table: what is on the table (card sources, piles, seats) and which cards do something special.
    ///   While the game runs it shows the live card counts and whose turn it is.
    /// - Flow: the game flow as a chart. Every state lists, in plain sentences, what happens when it is
    ///   entered and where the game goes next.
    /// - Blocks: every building block there is, grouped by what a designer wants to get done, with a
    ///   search box.
    /// - Check: mistakes that are easy to make and hard to see, said in plain words.
    ///
    /// All sentences come from the blocks themselves (<see cref="IDealBlock.Describe"/> and
    /// <see cref="DealBlockAttribute"/>), so a block a game adds shows up here like the framework's own.
    ///
    /// The board only shows a game. Controls that change it come from add-ons (<see cref="DealDesignBoardAddOn"/>),
    /// which draw in the places the board leaves for them; with none registered those places stay empty.
    /// </summary>
    public class DealDesignBoardWindow : EditorWindow
    {
        private enum Tab { Table, Flow, Blocks, Check }

        private const float SidePanelWidth = 360f;
        private static readonly Vector2 NodeSize = new Vector2(144f, 44f);
        private static readonly Vector2 NodeGap = new Vector2(86f, 30f);

        [SerializeField] private GlobalInfoSO game;
        [SerializeField] private Tab tab = Tab.Flow;
        [SerializeField] private bool chinese = true;
        [SerializeField] private ScriptableState selectedState;
        [SerializeField] private string search = "";
        [SerializeField] private int intentFilter = -1;
        [SerializeField] private int kindFilter = -1;
        [SerializeField] private int originFilter = -1; // -1 all, 0 framework, 1 this game's own
        [SerializeField] private ScriptableState addStepTo;

        private Vector2 _flowScroll, _sideScroll, _blockScroll, _tableScroll, _checkScroll;
        private DealBlockCatalogData _catalog;
        private GUIStyle _title, _sentence, _small, _node, _nodeSelected, _nodeLive, _tag, _wrap;

        public static DealDesignBoardWindow Open(GlobalInfoSO game = null)
        {
            var window = GetWindow<DealDesignBoardWindow>();
            window.titleContent = new GUIContent("DEAL Design Board");
            window.minSize = new Vector2(980f, 600f);
            if (game != null) window.game = game;
            if (window.game == null) window.game = FindGameInOpenScene();
            window.Show();
            return window;
        }

        private static GlobalInfoSO FindGameInOpenScene()
        {
            var engine = UnityEngine.Object.FindFirstObjectByType<DealEngine>();
            return engine != null ? engine.GlobalInfoSO : null;
        }

        private DealLanguage Language => chinese ? DealLanguage.TraditionalChinese : DealLanguage.English;
        private string L(string english, string traditionalChinese) => chinese ? traditionalChinese : english;

        // ── What an add-on can use ─────────────────────────────────────────────────

        /// <summary> The game the board is showing. </summary>
        public GlobalInfoSO Game => game;

        /// <summary> The state an add-on asked the Blocks page to choose a block for, or null. </summary>
        public ScriptableState ChoosingFor => addStepTo;

        /// <summary> The style the board writes its sentences in. </summary>
        public GUIStyle SentenceStyle => _sentence;

        /// <summary> One of the two texts, in the language the board is set to. </summary>
        public string Say(string english, string traditionalChinese) => L(english, traditionalChinese);

        /// <summary> Opens the Blocks page on the flow steps, so that one can be chosen for the state. </summary>
        public void ChooseBlockFor(ScriptableState state)
        {
            addStepTo = state;
            kindFilter = (int)DealBlockKind.FlowAction;
            tab = Tab.Blocks;
        }

        /// <summary> Back to the Flow page; with a state, that state is the one shown. </summary>
        public void ShowFlow(ScriptableState state = null)
        {
            if (state != null) selectedState = state;
            addStepTo = null;
            tab = Tab.Flow;
        }

        private void OnEnable()
        {
            EditorApplication.update += RepaintWhilePlaying;
        }

        private void OnDisable()
        {
            EditorApplication.update -= RepaintWhilePlaying;
        }

        private void RepaintWhilePlaying()
        {
            if (EditorApplication.isPlaying) Repaint();
        }

        // ── Frame ──────────────────────────────────────────────────────────────────

        private void OnGUI()
        {
            EnsureStyles();
            DealText.In(Language, () =>
            {
                DrawHeader();
                if (game == null)
                {
                    EditorGUILayout.HelpBox(L(
                        "Pick a game definition (Global Info) above, or open a scene that has a DEAL Engine in it.",
                        "請在上方選一個遊戲定義（Global Info），或開啟一個放了 DEAL Engine 的場景。"), MessageType.Info);
                    return true;
                }
                switch (tab)
                {
                    case Tab.Table: DrawTable(); break;
                    case Tab.Flow: DrawFlow(); break;
                    case Tab.Blocks: DrawBlocks(); break;
                    case Tab.Check: DrawCheck(); break;
                }
                return true;
            });
        }

        private void DrawHeader()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(L("Game", "遊戲"), GUILayout.Width(36));
                game = (GlobalInfoSO)EditorGUILayout.ObjectField(game, typeof(GlobalInfoSO), false, GUILayout.Width(240));
                GUILayout.Space(12);
                var names = new[] { L("Table", "牌桌"), L("Flow", "流程"), L("Blocks", "積木"), L("Check", "檢查") };
                var problems = game != null ? FindProblems().Count : 0;
                if (problems > 0) names[3] += $" ({problems})";
                tab = (Tab)GUILayout.Toolbar((int)tab, names, EditorStyles.toolbarButton, GUILayout.Width(360));
                GUILayout.FlexibleSpace();
                if (EditorApplication.isPlaying) GUILayout.Label(L("● live", "● 遊戲執行中"), _tag);
                chinese = GUILayout.Toggle(chinese, "中文", EditorStyles.toolbarButton, GUILayout.Width(44));
            }
        }

        private void EnsureStyles()
        {
            if (_title != null) return;
            _title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, wordWrap = true };
            _sentence = new GUIStyle(EditorStyles.label) { wordWrap = true, fontSize = 12, richText = true };
            _small = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, richText = true };
            _wrap = new GUIStyle(EditorStyles.label) { wordWrap = true };
            _tag = new GUIStyle(EditorStyles.miniBoldLabel) { normal = { textColor = new Color(0.25f, 0.75f, 0.4f) } };
            _node = new GUIStyle(GUI.skin.button) { fontSize = 12, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _nodeSelected = new GUIStyle(_node) { fontStyle = FontStyle.Bold };
            _nodeLive = new GUIStyle(_node) { fontStyle = FontStyle.Bold };
        }

        // ── Reading the game ───────────────────────────────────────────────────────

        private static List<StateTransition> Transitions(ScriptableStateMachine flow) =>
            flow == null ? new List<StateTransition>() : (List<StateTransition>)Field(flow, "transitions") ?? new List<StateTransition>();

        private static ScriptableAction[] Steps(ScriptableState state, string list) =>
            state == null ? Array.Empty<ScriptableAction>() : (ScriptableAction[])Field(state, list) ?? Array.Empty<ScriptableAction>();

        private static object Field(object target, string name)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(target);
            }
            return null;
        }

        private List<ScriptableState> States()
        {
            var states = new List<ScriptableState>();
            foreach (var t in Transitions(game.StateMachine))
                foreach (var s in new[] { t.OriginState, t.TrueState, t.FalseState })
                    if (s != null && !states.Contains(s)) states.Add(s);
            return states;
        }

        private StateTransition? TransitionOf(ScriptableState state)
        {
            foreach (var t in Transitions(game.StateMachine))
                if (t.OriginState == state) return t;
            return null;
        }

        private static DealFSM LiveFlow => EditorApplication.isPlaying && DealEngine.Instance != null ? DealEngine.Instance.StateMachineComponent : null;

        /// <summary> True for a block that ships with the framework; false for one a game added. </summary>
        private static bool IsFrameworkBlock(Type type) =>
            type != null && type.Assembly.GetName().Name.StartsWith("Mustaverse.DEAL", StringComparison.Ordinal);

        private static readonly Color FrameworkTint = new Color(0.3f, 0.75f, 0.45f);
        private static readonly Color GameTint = new Color(0.95f, 0.68f, 0.25f);

        /// <summary> A small label saying whose block this is: shared by every game, or this game's own. </summary>
        private void OriginTag(Type type)
        {
            if (type == null) return;
            var framework = IsFrameworkBlock(type);
            var previous = GUI.contentColor;
            GUI.contentColor = framework ? FrameworkTint : GameTint;
            GUILayout.Label(framework ? L("shared", "通用") : L("this game", "遊戲自有"), EditorStyles.miniBoldLabel, GUILayout.Width(chinese ? 50 : 62));
            GUI.contentColor = previous;
        }

        /// <summary> What the block is for, in one sentence. </summary>
        private string Summary(UnityEngine.Object block)
        {
            if (block == null) return L("(missing block)", "（遺失的積木）");
            var attribute = block.GetType().GetCustomAttribute<DealBlockAttribute>(false);
            var text = attribute != null ? attribute.SummaryIn(Language) : "";
            return string.IsNullOrEmpty(text) ? DealBlockDescriber.DisplayName(block.GetType()) : text;
        }

        /// <summary> How this asset is filled in: "who = the current player, count = 5". </summary>
        private string Settings(UnityEngine.Object block)
        {
            if (block == null) return "";
            var parts = new List<string>();
            foreach (var field in DealBlockDescriber.SerializedFields(block.GetType()))
            {
                object value;
                try { value = field.GetValue(block); }
                catch (Exception) { continue; }
                parts.Add(DealBlockDescriber.Nicify(field.Name) + " = " + Format(value));
            }
            return string.Join(L(", ", "，"), parts);
        }

        private string Format(object value)
        {
            if (value is CardChoice choice)
            {
                switch (choice.rule)
                {
                    case CardChoiceRule.FromTop: return L($"{choice.count} from the top", $"從牌頂 {choice.count} 張");
                    case CardChoiceRule.Random: return L($"{choice.count} at random", $"隨機 {choice.count} 張");
                    case CardChoiceRule.All: return L("all cards", "全部的牌");
                    default: return L($"{choice.count} picked by hand", $"玩家自己挑 {choice.count} 張");
                }
            }
            return DealBlockDescriber.Format(value);
        }

        // ── Flow ───────────────────────────────────────────────────────────────────

        private void DrawFlow()
        {
            var flow = game.StateMachine;
            if (flow == null)
            {
                EditorGUILayout.HelpBox(L("This game has no flow yet.", "這個遊戲還沒有流程。"), MessageType.Info);
                return;
            }

            var layout = LayOut(flow);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (var scroll = new EditorGUILayout.ScrollViewScope(_flowScroll, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
                {
                    _flowScroll = scroll.scrollPosition;
                    var size = layout.Count == 0 ? Vector2.zero : new Vector2(layout.Values.Max(r => r.xMax) + 60f, layout.Values.Max(r => r.yMax) + 30f);
                    var canvas = GUILayoutUtility.GetRect(size.x, size.y);
                    DrawEdges(flow, layout, canvas.position);
                    DrawNodes(layout, canvas.position);
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(SidePanelWidth), GUILayout.ExpandHeight(true)))
                {
                    _sideScroll = EditorGUILayout.BeginScrollView(_sideScroll);
                    DrawStatePanel();
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        /// <summary>
        /// A flowchart that reads like a list of decisions: what happens next goes straight down, the
        /// "otherwise" of a decision steps one column to the right.
        /// </summary>
        private Dictionary<ScriptableState, Rect> LayOut(ScriptableStateMachine flow)
        {
            var cell = new Dictionary<ScriptableState, Vector2Int>();
            var taken = new HashSet<Vector2Int>();
            void Place(ScriptableState state, int column, int row)
            {
                if (state == null || cell.ContainsKey(state)) return;
                var spot = new Vector2Int(column, row);
                while (taken.Contains(spot)) spot.x++;
                taken.Add(spot);
                cell[state] = spot;
                var t = TransitionOf(state);
                if (t == null) return;
                Place(t.Value.TrueState, spot.x, spot.y + 1);
                Place(t.Value.FalseState, spot.x + 1, spot.y + 1);
            }
            Place(flow.InitialState, 0, 0);
            // States nothing leads to still deserve a place, at the bottom
            var bottom = cell.Count == 0 ? 0 : cell.Values.Max(c => c.y) + 1;
            foreach (var state in States()) Place(state, 0, bottom);

            var layout = new Dictionary<ScriptableState, Rect>();
            foreach (var pair in cell)
                layout[pair.Key] = new Rect(16f + pair.Value.x * (NodeSize.x + NodeGap.x), 12f + pair.Value.y * (NodeSize.y + NodeGap.y), NodeSize.x, NodeSize.y);
            return layout;
        }

        private static readonly Color Onward = new Color(0.66f, 0.66f, 0.66f);
        private static readonly Color Yes = new Color(0.25f, 0.72f, 0.38f);
        private static readonly Color No = new Color(0.88f, 0.38f, 0.33f);

        private void DrawEdges(ScriptableStateMachine flow, Dictionary<ScriptableState, Rect> layout, Vector2 origin)
        {
            var seen = new HashSet<ScriptableState>();
            foreach (var t in Transitions(flow))
            {
                if (t.OriginState == null || !seen.Add(t.OriginState) || !layout.ContainsKey(t.OriginState)) continue;
                var plain = t.Conditions == null || t.Conditions.Length == 0;
                DrawEdge(layout, origin, t.OriginState, t.TrueState, plain ? Onward : Yes, 0);
                if (!plain) DrawEdge(layout, origin, t.OriginState, t.FalseState, No, 1);
            }
        }

        /// <summary>
        /// An arrow to the row right below; anything further away, or back up, becomes a small signpost
        /// beside the box ("→ TurnStart") instead of a line across the whole chart.
        /// </summary>
        private void DrawEdge(Dictionary<ScriptableState, Rect> layout, Vector2 origin, ScriptableState from, ScriptableState to, Color color, int slot)
        {
            if (to == null || !layout.ContainsKey(to)) return;
            var a = layout[from];
            var b = layout[to];
            a.position += origin;
            b.position += origin;
            var rowBelow = Mathf.Abs(b.y - (a.y + NodeSize.y + NodeGap.y)) < 1f;
            var near = Mathf.Abs(b.x - a.x) <= NodeSize.x + NodeGap.x + 1f;

            if (!rowBelow || !near)
            {
                var sign = new Rect(a.xMax + 4f, a.y + 4f + slot * 19f, NodeGap.x - 8f, 17f);
                var previous = GUI.contentColor;
                GUI.contentColor = color;
                if (GUI.Button(sign, (b.y <= a.y ? "↩ " : "→ ") + to.name, EditorStyles.miniLabel)) { selectedState = to; addStepTo = null; }
                GUI.contentColor = previous;
                return;
            }

            if (UnityEngine.Event.current.type != UnityEngine.EventType.Repaint) return;

            // Down out of the box, across in the gap between the rows, down into the next box.
            // The line stops at the base of the arrowhead, so head and line always meet squarely.
            const float head = 9f;
            var sideways = Mathf.Abs(b.center.x - a.center.x) > 1f;
            var startX = a.center.x + (sideways ? Mathf.Sign(b.center.x - a.center.x) * 26f : 0f);
            var endX = b.center.x - (sideways ? Mathf.Sign(b.center.x - a.center.x) * 26f : 0f);
            var turnY = a.yMax + (b.y - a.yMax) * (slot == 0 ? 0.38f : 0.62f);
            var tip = new Vector3(endX, b.y);
            Handles.color = color;
            if (sideways)
                Handles.DrawAAPolyLine(2.5f, new Vector3(startX, a.yMax), new Vector3(startX, turnY), new Vector3(endX, turnY), new Vector3(endX, b.y - head));
            else
                Handles.DrawAAPolyLine(2.5f, new Vector3(startX, a.yMax), new Vector3(endX, b.y - head));
            Handles.DrawAAConvexPolygon(tip, tip + new Vector3(-5f, -head), tip + new Vector3(5f, -head));
            Handles.color = Color.white;
        }

        private void DrawNodes(Dictionary<ScriptableState, Rect> layout, Vector2 origin)
        {
            var live = LiveFlow != null ? LiveFlow.CurrentState : null;
            foreach (var pair in layout)
            {
                var rect = pair.Value;
                rect.position += origin;
                var entry = Steps(pair.Key, "entryActions");
                var steps = entry.Length;
                var own = entry.Count(step => step != null && !IsFrameworkBlock(step.GetType()));
                var label = pair.Key.name + (steps > 0 ? L($"\n{steps} step" + (steps > 1 ? "s" : ""), $"\n{steps} 個步驟") : "") +
                            (own > 0 ? L($" ({own} own)", $"（自有 {own}）") : "");
                var previous = GUI.backgroundColor;
                if (pair.Key == live) GUI.backgroundColor = new Color(1f, 0.82f, 0.25f);
                else if (pair.Key == selectedState) GUI.backgroundColor = new Color(0.45f, 0.7f, 1f);
                else if (pair.Key == game.StateMachine.InitialState) GUI.backgroundColor = new Color(0.7f, 0.95f, 0.75f);
                if (GUI.Button(rect, label, pair.Key == selectedState ? _nodeSelected : _node))
                {
                    selectedState = pair.Key;
                    addStepTo = null;
                }
                GUI.backgroundColor = previous;
            }
        }

        private void DrawStatePanel()
        {
            if (selectedState == null)
            {
                GUILayout.Label(L("How to read this chart", "怎麼看這張圖"), _title);
                GUILayout.Label(L(
                    "Each box is a moment in the game. The game starts in the green box and follows the arrows.\n\n" +
                    "A grey arrow: the game simply moves on.\nGreen: where it goes when the condition holds.\nRed: where it goes when it does not.\n" +
                    "A box with only green waits there until the condition holds.\n" +
                    "A small signpost beside a box (→ or ↩ and a name) is an arrow to a box further away; click it to jump there.\n\n" +
                    "Each step is tagged shared (a framework block every game can use) or this game (written for this game).\n\nClick a box to see what happens in it.",
                    "每一個方塊是遊戲裡的一個時刻。遊戲從綠色的方塊開始，沿著箭頭走。\n\n" +
                    "灰色箭頭：直接往下走。\n綠色：條件成立時去的地方。\n紅色：條件不成立時去的地方。\n" +
                    "只有綠色的方塊，會停在那裡等到條件成立。\n" +
                    "方塊旁邊的小路標（→ 或 ↩ 加上名字）代表箭頭指向比較遠的方塊，點它可以跳過去。\n\n" +
                    "每個步驟後面會標「通用」（每款遊戲都能用的框架積木）或「遊戲自有」（這款遊戲自己寫的）。\n\n點一個方塊，看它裡面發生什麼事。"), _wrap);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(selectedState.name, _title);
                if (GUILayout.Button(L("Select", "選取"), EditorStyles.miniButton, GUILayout.Width(54))) Ping(selectedState);
            }

            DrawStepList(L("When the game gets here", "進到這裡時，依序做這些事"), "entryActions", true);
            if (Steps(selectedState, "updateActions").Length > 0) DrawStepList(L("Every frame while here", "停在這裡的每一格畫面"), "updateActions", false);
            if (Steps(selectedState, "exitActions").Length > 0) DrawStepList(L("When the game leaves", "離開這裡時"), "exitActions", false);

            GUILayout.Space(10);
            GUILayout.Label(L("Then", "接下來"), EditorStyles.boldLabel);
            var transition = TransitionOf(selectedState);
            if (transition == null || (transition.Value.TrueState == null && transition.Value.FalseState == null))
            {
                GUILayout.Label(L("The game stops here.", "遊戲停在這裡。"), _sentence);
                return;
            }

            var t = transition.Value;
            var conditions = (t.Conditions ?? Array.Empty<ScriptableCondition>()).ToArray();
            if (conditions.Length == 0)
            {
                GUILayout.Label(L("Straight on to ", "直接前往 ") + Name(t.TrueState), _sentence);
            }
            else
            {
                GUILayout.Label(conditions.Length > 1 ? L("If all of these hold:", "如果下面每一項都成立：") : L("If this holds:", "如果這一項成立："), _small);
                foreach (var condition in conditions) DrawBlockLine(condition, null);
                GUILayout.Label(L("<color=#3fb861>Yes →</color> ", "<color=#3fb861>成立 →</color> ") + Name(t.TrueState), _sentence);
                GUILayout.Label(L("<color=#db5c52>No →</color> ", "<color=#db5c52>不成立 →</color> ") +
                                (t.FalseState != null ? Name(t.FalseState) : L("wait here and ask again", "留在這裡，等一下再問")), _sentence);
            }
        }

        private string Name(ScriptableState state) => state != null ? "<b>" + state.name + "</b>" : L("(nowhere)", "（沒有填）");

        private void DrawStepList(string heading, string list, bool editable)
        {
            GUILayout.Space(8);
            GUILayout.Label(heading, EditorStyles.boldLabel);
            var steps = Steps(selectedState, list);
            if (steps.Length == 0) GUILayout.Label(L("Nothing.", "什麼都不做。"), _small);
            var addOns = editable ? DealDesignBoardAddOn.All : Array.Empty<DealDesignBoardAddOn>();
            for (var i = 0; i < steps.Length; i++)
            {
                var index = i;
                DrawBlockLine(steps[i], addOns.Count > 0
                    ? () => { foreach (var addOn in addOns) addOn.BesideStep(this, selectedState, list, index, steps.Length); }
                    : (Action)null, (i + 1) + ". ");
            }

            if (!editable) return;
            foreach (var addOn in addOns) addOn.UnderSteps(this, selectedState, list);
            if (addOns.Count == 0)
                GUILayout.Label(L(
                    "To change these steps, select the state and edit it in the Inspector.",
                    "要改這些步驟，請選取這個狀態，在 Inspector 裡編輯。"), _small);
        }

        private void DrawBlockLine(UnityEngine.Object block, Action buttons, string prefix = "• ")
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(prefix + Summary(block), _sentence);
                    if (block != null) OriginTag(block.GetType());
                    if (block != null && GUILayout.Button("◎", EditorStyles.miniButton, GUILayout.Width(22))) Ping(block);
                    buttons?.Invoke();
                }
                var settings = Settings(block);
                if (!string.IsNullOrEmpty(settings)) GUILayout.Label(settings, _small);
            }
        }

        private static void Ping(UnityEngine.Object target)
        {
            Selection.activeObject = target;
            EditorGUIUtility.PingObject(target);
        }

        // ── Blocks ─────────────────────────────────────────────────────────────────

        private DealBlockCatalogData Catalog
        {
            get
            {
                if (_catalog != null) return _catalog;
                // The framework's blocks and the ones a game added: every assembly that is the framework
                // or is built on it, whatever the game called its own assemblies.
                var assemblies = AppDomain.CurrentDomain.GetAssemblies()
                    .Where(a => !a.IsDynamic && !a.GetName().Name.Contains("Tests") && !a.GetName().Name.Contains("Editor") &&
                                (a.GetName().Name.StartsWith("Mustaverse.DEAL", StringComparison.Ordinal) ||
                                 a.GetReferencedAssemblies().Any(r => r.Name == "Mustaverse.DEAL.Runtime")));
                _catalog = DealBlockCatalog.Build(assemblies);
                return _catalog;
            }
        }

        private void DrawBlocks()
        {
            var blocks = Catalog.blocks.Where(b => !b.isAbstract).ToArray();
            foreach (var addOn in DealDesignBoardAddOn.All) addOn.AboveBlocks(this);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(190)))
                {
                    GUILayout.Label(L("I want to…", "我想要…"), EditorStyles.boldLabel);
                    if (GUILayout.Toggle(intentFilter < 0, L($"Everything ({blocks.Length})", $"全部（{blocks.Length}）"), EditorStyles.radioButton)) intentFilter = -1;
                    foreach (DealBlockIntent intent in Enum.GetValues(typeof(DealBlockIntent)))
                    {
                        var count = blocks.Count(b => b.intent == intent.ToString());
                        if (count == 0) continue;
                        if (GUILayout.Toggle(intentFilter == (int)intent, $"{DealBlockCatalog.IntentTitle(intent, Language)} ({count})", EditorStyles.radioButton))
                            intentFilter = (int)intent;
                    }
                    GUILayout.Space(10);
                    GUILayout.Label(L("Whose block…", "誰的積木…"), EditorStyles.boldLabel);
                    if (GUILayout.Toggle(originFilter < 0, L("All", "全部"), EditorStyles.radioButton)) originFilter = -1;
                    if (GUILayout.Toggle(originFilter == 0, L($"Shared ({blocks.Count(IsFramework)})", $"通用（{blocks.Count(IsFramework)}）"), EditorStyles.radioButton)) originFilter = 0;
                    if (GUILayout.Toggle(originFilter == 1, L($"This game's own ({blocks.Count(b => !IsFramework(b))})", $"遊戲自有（{blocks.Count(b => !IsFramework(b))}）"), EditorStyles.radioButton)) originFilter = 1;
                    GUILayout.Space(10);
                    GUILayout.Label(L("It plugs into…", "它用在哪裡…"), EditorStyles.boldLabel);
                    if (GUILayout.Toggle(kindFilter < 0, L("Anywhere", "不限"), EditorStyles.radioButton)) kindFilter = -1;
                    foreach (DealBlockKind kind in Enum.GetValues(typeof(DealBlockKind)))
                        if (GUILayout.Toggle(kindFilter == (int)kind, DealBlockCatalog.KindTitle(kind, Language), EditorStyles.radioButton))
                            kindFilter = (int)kind;
                }

                using (new EditorGUILayout.VerticalScope())
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(L("Search", "搜尋"), GUILayout.Width(44));
                        search = EditorGUILayout.TextField(search);
                    }
                    _blockScroll = EditorGUILayout.BeginScrollView(_blockScroll);
                    var shown = 0;
                    foreach (var block in blocks)
                    {
                        if (intentFilter >= 0 && block.intent != ((DealBlockIntent)intentFilter).ToString()) continue;
                        if (kindFilter >= 0 && block.kind != ((DealBlockKind)kindFilter).ToString()) continue;
                        if (originFilter >= 0 && IsFramework(block) != (originFilter == 0)) continue;
                        if (!Matches(block)) continue;
                        DrawBlockCard(block);
                        shown++;
                    }
                    if (shown == 0) GUILayout.Label(L("No block matches. Try fewer words, or another group.", "沒有符合的積木。試試少打幾個字，或換一個分類。"), _small);
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        private static bool IsFramework(DealBlockEntry block) => block.assembly.StartsWith("Mustaverse.DEAL", StringComparison.Ordinal);

        private bool Matches(DealBlockEntry block)
        {
            if (string.IsNullOrWhiteSpace(search)) return true;
            var haystack = (block.type + " " + block.summary + " " + block.summaryZh + " " + block.notes + " " + block.notesZh).ToLowerInvariant();
            return search.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(word => haystack.Contains(word));
        }

        private void DrawBlockCard(DealBlockEntry block)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(DealBlockDescriber.Nicify(block.type), EditorStyles.boldLabel, GUILayout.Width(250));
                    Enum.TryParse(block.kind, out DealBlockKind kind);
                    GUILayout.Label(DealBlockCatalog.KindTitle(kind, Language), _tag, GUILayout.Width(110));
                    var previousColor = GUI.contentColor;
                    GUI.contentColor = IsFramework(block) ? FrameworkTint : GameTint;
                    GUILayout.Label(IsFramework(block) ? L("shared", "通用") : L("this game", "遊戲自有") + " · " + block.assembly, EditorStyles.miniBoldLabel);
                    GUI.contentColor = previousColor;
                    GUILayout.FlexibleSpace();
                    foreach (var addOn in DealDesignBoardAddOn.All) addOn.OnBlockCard(this, block);
                }
                var summary = chinese && !string.IsNullOrEmpty(block.summaryZh) ? block.summaryZh : block.summary;
                GUILayout.Label(string.IsNullOrEmpty(summary) ? L("(this block has no description yet)", "（這塊積木還沒有寫說明）") : summary, string.IsNullOrEmpty(summary) ? _small : _sentence);
                var notes = chinese && !string.IsNullOrEmpty(block.notesZh) ? block.notesZh : block.notes;
                if (!string.IsNullOrEmpty(notes)) GUILayout.Label(L("Note: ", "注意：") + notes, _small);
                if (block.fields.Length > 0)
                    GUILayout.Label(L("You fill in: ", "要填的欄位：") + string.Join(L(", ", "、"), block.fields.Select(f => DealBlockDescriber.Nicify(f.name))), _small);
            }
        }

        // ── Table ──────────────────────────────────────────────────────────────────

        private void DrawTable()
        {
            _tableScroll = EditorGUILayout.BeginScrollView(_tableScroll);
            var live = LiveFlow;
            var engine = live != null ? DealEngine.Instance : null;
            var sceneTable = UnityEngine.Object.FindFirstObjectByType<BaseTable>();

            GUILayout.Label(string.IsNullOrEmpty(game.GameName) ? game.name : game.GameName, _title);
            GUILayout.Label(L(
                $"{game.MaxPlayerCount} seat(s), {game.DeckPerPlayer} pile(s) each. {HandsSentence()}",
                $"{game.MaxPlayerCount} 個座位，每個座位 {game.DeckPerPlayer} 個牌堆。{HandsSentence()}"), _sentence);
            GUILayout.Space(6);

            // The table, seen from above: seats around the edge, the table's piles in the middle,
            // card sources on the right.
            var area = GUILayoutUtility.GetRect(1040f, 430f, GUILayout.ExpandWidth(false));
            var felt = new Rect(area.x + 180f, area.y + 60f, 680f, 300f);
            EditorGUI.DrawRect(new Rect(felt.x - 6f, felt.y - 6f, felt.width + 12f, felt.height + 12f), new Color(0.36f, 0.24f, 0.12f));
            EditorGUI.DrawRect(felt, new Color(0.16f, 0.4f, 0.24f));

            var seats = Mathf.Max(1, game.MaxPlayerCount);
            var turn = live != null ? live.GetPlayerActorIndex(new ActionActorParams { type = ActionActor.CurrentPlayer }) : -1;
            var localSeat = engine != null ? Mathf.Max(0, engine.LocalAvatarSeatIndex) : 0;
            for (var i = 0; i < seats; i++)
            {
                // The local player sits at the bottom; the others follow clockwise
                var angle = (-90f - 360f * ((i - localSeat + seats) % seats) / seats) * Mathf.Deg2Rad;
                var centre = felt.center + new Vector2(Mathf.Cos(angle) * (felt.width * 0.5f + 34f), -Mathf.Sin(angle) * (felt.height * 0.5f + 26f));
                var hand = engine != null && engine.PlayerDeckArray != null && i < engine.PlayerDeckArray.Length ? engine.PlayerDeckArray[i][0] : null;
                var who = hand != null && hand.avatar != null && hand.avatar.NameText != null ? hand.avatar.NameText.text : L($"Seat {i}", $"座位 {i}");
                Pile(new Rect(centre.x - 78f, centre.y - 30f, 156f, 60f), who,
                    i == turn ? L("their turn", "輪到這一位") : "", hand != null ? hand.GetSize() : -1, hand, i == turn, new Color(0.2f, 0.26f, 0.34f));
            }

            var piles = game.SystemDecks?.Length ?? 0;
            for (var i = 0; i < piles; i++)
            {
                var pile = engine != null && engine.ActiveSystemDeckArray != null && i < engine.ActiveSystemDeckArray.Length ? engine.ActiveSystemDeckArray[i]
                    : sceneTable != null && sceneTable.SystemDeckArray != null && i < sceneTable.SystemDeckArray.Length ? sceneTable.SystemDeckArray[i] : null;
                var top = engine != null && pile != null && pile.DebugVisibleCardPool != null && pile.DebugVisibleCardPool.Count > 0 ? pile.DebugVisibleCardPool[pile.DebugVisibleCardPool.Count - 1] : null;
                // Centred in the part of the table left of the card sources
                var x = felt.x + (felt.width - 170f) * 0.5f - piles * 85f + i * 170f + 7f;
                Pile(new Rect(x, felt.center.y - 34f, 156f, 68f), pile != null ? pile.name : L($"Table pile {i}", $"系統牌區 {i}"),
                    top != null && top.CardSO != null ? L("top: ", "最上面：") + top.CardSO.name : "", engine != null && pile != null ? pile.GetSize() : -1, pile, false, new Color(0.1f, 0.28f, 0.17f));
            }

            for (var i = 0; i < (game.Tiles?.Length ?? 0); i++)
            {
                var tile = game.Tiles[i];
                var liveCount = engine != null && engine.ActiveSystemTileArray != null && i < engine.ActiveSystemTileArray.Length ? engine.ActiveSystemTileArray[i].GetSize() : -1;
                Pile(new Rect(felt.xMax - 150f, felt.y + 10f + i * 72f, 140f, 62f), tile != null ? tile.Label : L("(empty)", "（沒有填）"),
                    tile != null ? L($"card source, {tile.CardPool?.Count ?? 0} cards", $"牌源，共 {tile.CardPool?.Count ?? 0} 張") : "", liveCount, tile, false, new Color(0.34f, 0.3f, 0.12f));
            }

            GUILayout.Space(6);
            if (live == null)
                GUILayout.Label(L("Press Play to see the card counts and whose turn it is, live.", "按下 Play 之後，這裡會即時顯示每個牌堆的張數和輪到誰。"), _small);

            GUILayout.Space(8);
            GUILayout.Label(L("Cards that do something when played", "打出時會發生事情的牌"), EditorStyles.boldLabel);
            var any = false;
            foreach (var group in SpecialCards())
            {
                any = true;
                // A block that has no sentence of its own falls back to a list of its fields, which can run long
                var what = group.Key.Length > 150 ? group.Key.Substring(0, 150) + "…" : group.Key;
                GUILayout.Label("• <b>" + string.Join(L(", ", "、"), group.Value.Take(8)) + (group.Value.Count > 8 ? " …" : "") + "</b>" + L(" : ", "：") + what, _sentence);
            }
            if (!any) GUILayout.Label(L("None: every card is a plain card.", "沒有：每一張都是普通的牌。"), _small);
            EditorGUILayout.EndScrollView();
        }

        /// <summary> One place on the table drawing: a name, what is special about it, and how many cards it holds now. </summary>
        private void Pile(Rect rect, string name, string detail, int liveCount, UnityEngine.Object target, bool highlight, Color color)
        {
            EditorGUI.DrawRect(new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f), highlight ? new Color(1f, 0.82f, 0.25f) : new Color(0f, 0f, 0f, 0.35f));
            EditorGUI.DrawRect(rect, color);
            var white = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = Color.white }, clipping = TextClipping.Clip };
            var soft = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = new Color(0.86f, 0.9f, 0.86f) }, clipping = TextClipping.Clip };
            GUI.Label(new Rect(rect.x + 6f, rect.y + 3f, rect.width - 12f, 18f), name, white);
            if (!string.IsNullOrEmpty(detail)) GUI.Label(new Rect(rect.x + 6f, rect.y + 21f, rect.width - 12f, 16f), detail, soft);
            if (liveCount >= 0)
            {
                // A little stack of card backs, one per card up to ten
                var shown = Mathf.Min(liveCount, 10);
                for (var c = 0; c < shown; c++)
                    EditorGUI.DrawRect(new Rect(rect.x + 6f + c * 7f, rect.yMax - 20f, 10f, 15f), c % 2 == 0 ? new Color(0.93f, 0.93f, 0.88f) : new Color(0.8f, 0.82f, 0.78f));
                GUI.Label(new Rect(rect.x + 12f + shown * 7f, rect.yMax - 21f, 80f, 16f), L($"{liveCount} cards", $"{liveCount} 張"), soft);
            }
            if (target != null && GUI.Button(rect, GUIContent.none, GUIStyle.none)) Ping(target);
        }

        private string HandsSentence()
        {
            switch (game.LocalHands)
            {
                case LocalHandVisibility.Open: return L("On one device every hand is face up.", "同一台裝置上，所有人的手牌都攤開。");
                case LocalHandVisibility.CurrentPlayerOnly: return L("On one device only the hand of the seat whose turn it is shows.", "同一台裝置上，只顯示輪到的那個座位的手牌。");
                default: return L("On one device only your own hand shows; computer players hold theirs face down.", "同一台裝置上只看得到自己的手牌，電腦玩家的牌是蓋著的。");
            }
        }

        /// <summary> What each kind of special card does, with the cards that do it. </summary>
        private Dictionary<string, List<string>> SpecialCards()
        {
            var result = new Dictionary<string, List<string>>();
            foreach (var tile in game.Tiles ?? Array.Empty<TileSO>())
            {
                if (tile == null || tile.CardPool == null) continue;
                foreach (var card in tile.CardPool)
                {
                    if (card == null || card.Traits?.props == null) continue;
                    foreach (var entry in card.Traits.props)
                    {
                        if (entry?.traitInfo == null || !(entry.traitInfo.BaseValue is ModifierTrait trait)) continue;
                        var sentence = trait.Describe();
                        if (string.IsNullOrEmpty(sentence)) continue;
                        if (!result.TryGetValue(sentence, out var cards)) result[sentence] = cards = new List<string>();
                        if (!cards.Contains(card.name)) cards.Add(card.name);
                    }
                }
            }
            return result;
        }

        // ── Check ──────────────────────────────────────────────────────────────────

        private struct Problem
        {
            public string Text;
            public UnityEngine.Object Target;
            public bool Serious;
        }

        private static readonly HashSet<string> WaitingConditions = new HashSet<string>
        {
            "PlayerInputDoneCondition", "EndOfSystemLockCondition"
        };

        /// <summary> A condition that is false until something happens, so its "no" side must stay empty. </summary>
        private static bool Waits(UnityEngine.Object condition) =>
            WaitingConditions.Contains(condition.GetType().Name) ||
            (condition is Mustaverse.DEAL.FSM.Condition.WaitEventCondition wait && wait.WaitsForEveryChosenPlayer);

        private List<Problem> FindProblems()
        {
            var problems = new List<Problem>();
            var flow = game.StateMachine;
            if (flow == null)
            {
                problems.Add(new Problem { Text = L("The game has no flow.", "這個遊戲沒有流程。"), Target = game, Serious = true });
                return problems;
            }

            var transitions = Transitions(flow);
            var firstOf = new Dictionary<ScriptableState, int>();
            for (var i = 0; i < transitions.Count; i++)
            {
                var t = transitions[i];
                if (t.OriginState == null)
                {
                    problems.Add(new Problem { Text = L($"Transition {i + 1} does not say which state it leaves.", $"第 {i + 1} 條轉換沒有填「從哪個狀態出發」。"), Target = flow, Serious = true });
                    continue;
                }
                if (firstOf.ContainsKey(t.OriginState))
                    problems.Add(new Problem
                    {
                        Text = L($"“{t.OriginState.name}” has more than one transition. Only the first one is ever used, so transition {i + 1} never happens. To branch, use the yes and no sides of a single transition.",
                                 $"「{t.OriginState.name}」有不只一條轉換。只有第一條會被使用，所以第 {i + 1} 條永遠不會發生。要分岔，請用同一條轉換的「成立／不成立」兩邊。"),
                        Target = t.OriginState, Serious = true
                    });
                else firstOf[t.OriginState] = i;

                if (t.Conditions != null && t.Conditions.Any(c => c == null))
                    problems.Add(new Problem { Text = L($"A condition on the way out of “{t.OriginState.name}” is missing.", $"離開「{t.OriginState.name}」的條件裡有一格是空的。"), Target = t.OriginState, Serious = true });

                var waits = t.Conditions != null && t.Conditions.Any(c => c != null && Waits(c));
                if (waits && t.FalseState != null)
                    problems.Add(new Problem
                    {
                        Text = L($"“{t.OriginState.name}” waits for something, but also says where to go when it has not happened yet. The game will leave at once instead of waiting. Leave the “no” side empty.",
                                 $"「{t.OriginState.name}」在等一件事，卻又填了「還沒等到時要去哪裡」。遊戲會立刻離開，不會等。請把「不成立」那一邊留空。"),
                        Target = t.OriginState, Serious = true
                    });
            }

            var reachable = new HashSet<ScriptableState>(LayOutReachable(flow));
            foreach (var state in States())
            {
                if (!reachable.Contains(state))
                    problems.Add(new Problem { Text = L($"Nothing leads to “{state.name}”.", $"沒有任何路徑會走到「{state.name}」。"), Target = state });
                foreach (var list in new[] { "entryActions", "exitActions", "updateActions" })
                    if (Steps(state, list).Any(s => s == null))
                        problems.Add(new Problem { Text = L($"“{state.name}” has an empty step. The game will stop with an error when it gets there.", $"「{state.name}」裡有一個步驟是空的。遊戲走到這裡會出錯停住。"), Target = state, Serious = true });
            }

            if (game.Tiles == null || game.Tiles.Length == 0 || game.Tiles.All(t => t == null || t.CardPool == null || t.CardPool.Count == 0))
                problems.Add(new Problem { Text = L("The game has no cards: no card source holds any.", "這個遊戲沒有牌：沒有任何牌源裡有牌。"), Target = game });
            if (game.MaxPlayerCount <= 0)
                problems.Add(new Problem { Text = L("The game has no seats.", "這個遊戲沒有座位。"), Target = game, Serious = true });
            if (string.IsNullOrEmpty(game.cardPrefabPath))
                problems.Add(new Problem { Text = L("No card prefab is set, so no card can appear.", "沒有設定卡片的外觀（card prefab），牌不會出現。"), Target = game, Serious = true });

            var table = UnityEngine.Object.FindFirstObjectByType<BaseTable>();
            if (table != null)
            {
                if ((table.SeatArray?.Length ?? 0) < game.MaxPlayerCount || (table.UserDeckArray?.Length ?? 0) < game.MaxPlayerCount)
                    problems.Add(new Problem { Text = L($"The table in the open scene has fewer seats than the game's {game.MaxPlayerCount}.", $"目前場景裡的牌桌，座位數比遊戲設定的 {game.MaxPlayerCount} 個少。"), Target = table, Serious = true });
                if ((table.SystemDeckArray?.Length ?? 0) < (game.SystemDecks?.Length ?? 0))
                    problems.Add(new Problem { Text = L("The table in the open scene has fewer piles than the game defines.", "目前場景裡的牌桌，牌堆數比遊戲定義的少。"), Target = table, Serious = true });
            }
            return problems;
        }

        private IEnumerable<ScriptableState> LayOutReachable(ScriptableStateMachine flow)
        {
            var seen = new HashSet<ScriptableState>();
            var queue = new Queue<ScriptableState>();
            if (flow.InitialState != null) { seen.Add(flow.InitialState); queue.Enqueue(flow.InitialState); }
            while (queue.Count > 0)
            {
                var state = queue.Dequeue();
                var t = TransitionOf(state);
                if (t == null) continue;
                foreach (var next in new[] { t.Value.TrueState, t.Value.FalseState })
                    if (next != null && seen.Add(next)) queue.Enqueue(next);
            }
            return seen;
        }

        private void DrawCheck()
        {
            _checkScroll = EditorGUILayout.BeginScrollView(_checkScroll);
            var problems = FindProblems();
            if (problems.Count == 0)
            {
                EditorGUILayout.HelpBox(L("Nothing to fix was found.", "沒有發現需要修的地方。"), MessageType.Info);
                GUILayout.Label(L(
                    "Checked: every state has at most one transition; no step or condition is empty; every state can be reached; waiting states do not leave early; the game has cards, seats and a card prefab; the open scene's table has enough seats and piles.",
                    "檢查了：每個狀態最多一條轉換；沒有空的步驟或條件；每個狀態都走得到；等待的狀態不會提早離開；遊戲有牌、有座位、有卡片外觀；目前場景的牌桌有足夠的座位和牌堆。"), _small);
            }
            foreach (var problem in problems)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label(problem.Serious ? "✖" : "•", GUILayout.Width(16));
                    GUILayout.Label(problem.Text, _sentence);
                    if (problem.Target != null && GUILayout.Button(L("Show", "帶我去"), GUILayout.Width(60)))
                    {
                        if (problem.Target is ScriptableState state) { selectedState = state; tab = Tab.Flow; }
                        Ping(problem.Target);
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }

        // ── Pictures of the window, for documents ──────────────────────────────────

        /// <summary> Shows one page of the board for a game. Used when taking pictures of the tool. </summary>
        public void Show(GlobalInfoSO definition, string page, string stateName, int origin = -1)
        {
            game = definition;
            Enum.TryParse(page, out tab);
            selectedState = States().FirstOrDefault(s => s.name == stateName);
            addStepTo = null;
            search = "";
            intentFilter = kindFilter = -1;
            originFilter = origin;
            _flowScroll = _sideScroll = _blockScroll = _tableScroll = _checkScroll = Vector2.zero;
            Repaint();
        }
    }
}
