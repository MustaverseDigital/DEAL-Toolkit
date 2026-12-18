using System.Collections.Generic;
using Mustaverse.DEAL.Blocks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.EditorTools.UI
{
    /// <summary>
    /// Every shared component in every state on one page, under the theme of your choice. Built only from
    /// <see cref="DealUi"/> and <see cref="DealThemes.Attach"/>, so what it shows is what a tool gets.
    /// </summary>
    public class DealUiGalleryWindow : EditorWindow
    {
        [SerializeField] private DealLanguage language = DealLanguage.English;
        [SerializeField] private float scroll;

        private ScrollView _page;

        [MenuItem("Tools/DEAL/UI Gallery")]
        public static DealUiGalleryWindow Open()
        {
            var window = GetWindow<DealUiGalleryWindow>();
            window.titleContent = new GUIContent("DEAL UI Gallery");
            window.minSize = new Vector2(480, 360);
            return window;
        }

        /// <summary>Language of the sample texts.</summary>
        public DealLanguage Language
        {
            get => language;
            set
            {
                if (language == value) return;
                language = value;
                Rebuild();
            }
        }

        public void CreateGUI()
        {
            DealThemes.Attach(rootVisualElement);
            Rebuild();
        }

        private void OnEnable() => DealThemes.Changed += OnThemeChanged;

        private void OnDisable()
        {
            DealThemes.Changed -= OnThemeChanged;
            DealThemes.Detach(rootVisualElement);
        }

        private void OnThemeChanged(string theme) => Rebuild();

        private void Rebuild()
        {
            if (rootVisualElement == null) return;
            if (_page != null) scroll = _page.scrollOffset.y;
            rootVisualElement.Clear();
            var before = DealText.Language;
            DealText.Language = language;
            try { Build(rootVisualElement); }
            finally { DealText.Language = before; }
            var page = _page;
            float y = scroll;
            page.schedule.Execute(() => page.scrollOffset = new Vector2(0, y));
        }

        private void Build(VisualElement root)
        {
            // ── top bar: theme and language ──
            var themes = new List<string>(DealThemes.Names);
            if (themes.Count == 0) themes.Add(DealThemes.DefaultTheme);
            var languages = new[] { "English", "繁體中文" };
            root.Add(DealUi.Bar(
                DealUi.Text(DealText.Pick("DEAL UI gallery", "DEAL 介面樣式表"), DealTextStyle.Title),
                DealUi.Spacer(),
                DealUi.Segmented(DealText.Pick("Theme", "主題"), themes, themes.IndexOf(DealThemes.Current),
                    i => DealThemes.Current = themes[i]),
                DealUi.Segmented(DealText.Pick("Text", "文字"), languages, (int)language,
                    i => Language = (DealLanguage)i)));

            _page = DealUi.Page();
            root.Add(_page);
            var page = _page;

            page.Add(DealUi.Text(DealText.Pick(
                "Every shared component in every state. Switch the theme above; nothing on this page is drawn any other way than a tool would draw it.",
                "所有共用元件的每一種狀態。上面可以切換主題；這一頁的每樣東西都和工具裡畫出來的一樣。"), DealTextStyle.Secondary));

            // ── buttons ──
            page.Add(DealUi.SectionLabel(DealText.Pick("Buttons", "按鈕")));
            page.Add(DealUi.Row(
                DealUi.Button(DealText.Pick("Apply plan", "套用計畫"), null, DealButtonWeight.Primary),
                DealUi.Button(DealText.Pick("Check", "檢查"), null, DealButtonWeight.Secondary),
                DealUi.Button(DealText.Pick("Cancel", "取消"), null, DealButtonWeight.Quiet)));
            page.Add(DealUi.Row(
                Disabled(DealUi.Button(DealText.Pick("Apply plan", "套用計畫"), null, DealButtonWeight.Primary)),
                Disabled(DealUi.Button(DealText.Pick("Check", "檢查"), null, DealButtonWeight.Secondary)),
                Disabled(DealUi.Button(DealText.Pick("Cancel", "取消"), null, DealButtonWeight.Quiet)),
                DealUi.Text(DealText.Pick("disabled", "停用"), DealTextStyle.Label)));
            page.Add(DealUi.Text(DealText.Pick(
                "Point at a button to see its hover look; press it to see the pressed look.",
                "滑鼠移到按鈕上可看到指著的樣子；按下去可看到按住的樣子。"), DealTextStyle.Secondary));

            // ── tags ──
            page.Add(DealUi.SectionLabel(DealText.Pick("Tags", "標籤")));
            page.Add(DealUi.Row(
                DealUi.Tag(DealText.Pick("Neutral", "一般"), DealTagKind.Neutral),
                DealUi.Tag(DealText.Pick("Open", "開源版"), DealTagKind.Open),
                DealUi.Tag(DealText.Pick("Paid", "付費版"), DealTagKind.Paid)));
            page.Add(DealUi.Row(
                DealUi.Tag(DealText.Pick("Flow", "流程"), DealTagKind.Flow),
                DealUi.Tag(DealText.Pick("Value", "數值"), DealTagKind.Value),
                DealUi.Tag(DealText.Pick("Card", "卡牌"), DealTagKind.Card),
                DealUi.Tag(DealText.Pick("Status", "狀態"), DealTagKind.Status),
                DealUi.Tag(DealText.Pick("Problem", "問題"), DealTagKind.Problem)));

            // ── value readouts ──
            page.Add(DealUi.SectionLabel(DealText.Pick("Value readouts", "數值顯示")));
            page.Add(DealUi.Row(
                DealUi.ValueReadout("ATK", "120", DealMeaning.Value),
                DealUi.ValueReadout("MULT", "×3", DealMeaning.Flow),
                DealUi.ValueReadout(DealText.Pick("Cards", "張數"), "7", DealMeaning.Card),
                DealUi.ValueReadout(DealText.Pick("Turns", "回合"), "2", DealMeaning.Status),
                DealUi.ValueReadout(DealText.Pick("Errors", "錯誤"), "1", DealMeaning.Problem),
                DealUi.ValueReadout(DealText.Pick("Paid", "付費"), "4", DealMeaning.Paid)));

            // ── notices ──
            page.Add(DealUi.SectionLabel(DealText.Pick("Notices", "提示")));
            page.Add(DealUi.Stack(
                DealUi.Notice(DealText.Pick(
                    "The plan has 12 steps; nothing has been applied yet.",
                    "這份計畫有 12 個步驟，還沒有套用。"), DealNoticeKind.Neutral),
                DealUi.Notice(DealText.Pick(
                    "Every flow state can be reached and every block has its settings.",
                    "每個流程狀態都走得到，每個區塊的設定都填好了。"), DealNoticeKind.Ok),
                DealUi.Notice(DealText.Pick(
                    "\"Deal hand\" draws from the pile \"Market\", which no step ever fills. A longer line wraps inside the row instead of running out of the window.",
                    "「發手牌」從「市場」牌堆抽牌，但沒有任何步驟會補這個牌堆。較長的一行會在列內換行，不會超出視窗。"), DealNoticeKind.Problem)));

            // ── locked rows ──
            page.Add(DealUi.SectionLabel(DealText.Pick("Locked rows", "鎖住的功能")));
            page.Add(DealUi.Stack(
                DealUi.LockedRow(
                    DealText.Pick("Screen overlay and timeline", "畫面疊層與時間軸"),
                    DealText.Pick("The paid edition shows each step on the game screen and lets you scrub back through a round.",
                        "付費版會在遊戲畫面上標出每一步，並可以拉回去看一整回合。")),
                DealUi.LockedRow(
                    DealText.Pick("Build a game from a plan", "從計畫建出整款遊戲"),
                    DealText.Pick("The paid edition creates the assets, scene and checks for you.",
                        "付費版會幫你建好資產、場景與檢查。"))));

            // ── cards ──
            page.Add(DealUi.SectionLabel(DealText.Pick("Cards", "卡片")));
            page.Add(DealUi.Card(null,
                DealUi.Text(DealText.Pick("A card without a label.", "沒有標籤的卡片。")),
                DealUi.Text(DealText.Pick("Secondary text sits under the main line.", "次要文字放在主要文字下面。"), DealTextStyle.Secondary)));

            page.Add(DealUi.Card(DealText.Pick("Flow · step 3 of 7", "流程 · 第 3 步，共 7 步"),
                DealUi.Text(DealText.Pick("Deal two cards to every player", "每位玩家發兩張牌"), DealTextStyle.Title),
                DealUi.Row(
                    DealUi.Tag(DealText.Pick("Flow", "流程"), DealTagKind.Flow),
                    DealUi.Tag(DealText.Pick("Card", "卡牌"), DealTagKind.Card),
                    DealUi.Tag(DealText.Pick("Open", "開源版"), DealTagKind.Open)),
                DealUi.Text(DealText.Pick(
                    "Runs once when the round starts. Cards come from the main pile, face down, starting with the player after the dealer.",
                    "每回合開始時執行一次。從主牌堆發牌，牌面朝下，從莊家的下一位開始。"), DealTextStyle.Secondary),
                DealUi.Row(
                    DealUi.ValueReadout("ATK", "40", DealMeaning.Value),
                    DealUi.ValueReadout("MULT", "×2", DealMeaning.Flow)),
                DealUi.Notice(DealText.Pick("Checked: no problems.", "已檢查：沒有問題。"), DealNoticeKind.Ok),
                DealUi.LockedRow(
                    DealText.Pick("Watch this step on the game screen", "在遊戲畫面上看這一步"),
                    DealText.Pick("Paid edition: overlay and timeline.", "付費版：畫面疊層與時間軸。")),
                DealUi.Row(
                    DealUi.Button(DealText.Pick("Edit", "編輯"), null, DealButtonWeight.Primary),
                    DealUi.Button(DealText.Pick("Duplicate", "複製"), null, DealButtonWeight.Secondary),
                    DealUi.Button(DealText.Pick("Remove", "移除"), null, DealButtonWeight.Quiet))));

            // ── text ──
            page.Add(DealUi.SectionLabel(DealText.Pick("Text", "文字")));
            page.Add(DealUi.Stack(
                DealUi.Text(DealText.Pick("Title text", "標題文字"), DealTextStyle.Title),
                DealUi.Text(DealText.Pick("Body text, the default for every line.", "內文，所有文字的預設樣式。")),
                DealUi.Text(DealText.Pick("Secondary text for explanations.", "次要文字，用在說明。"), DealTextStyle.Secondary),
                DealUi.Text(DealText.Pick("Small label", "小標籤"), DealTextStyle.Label)));

            page.Add(DealUi.Text(DealText.Pick(
                "Theme: " + DealThemes.Current + ". Change it here or in Preferences > DEAL.",
                "目前主題：" + DealThemes.Current + "。可在這裡或「偏好設定 > DEAL」切換。"), DealTextStyle.Secondary));
        }

        private static VisualElement Disabled(VisualElement element)
        {
            element.SetEnabled(false);
            return element;
        }
    }
}
