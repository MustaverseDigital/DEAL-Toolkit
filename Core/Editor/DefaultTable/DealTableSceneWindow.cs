using System;
using System.IO;
using Mustaverse.DEAL.EditorTools.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.EditorTools.DefaultTable
{
    /// <summary>
    /// <c>Tools/DEAL/New Table Scene</c>: pick a game's data, click Build, get a scene with a table that can be played.
    /// The seats, piles and hands come from the game data; the number of seats, the screen orientation and the
    /// seed can be changed before building.
    /// </summary>
    public class DealTableSceneWindow : EditorWindow
    {
        [SerializeField] private bool chinese;
        [SerializeField] private GlobalInfoSO game;
        [SerializeField] private int seats = 2;
        [SerializeField] private TableOrientation orientation = TableOrientation.Landscape;
        [SerializeField] private int seed;
        [SerializeField] private string scenePath = "";

        [MenuItem("Tools/DEAL/New Table Scene")]
        public static DealTableSceneWindow Open()
        {
            var window = GetWindow<DealTableSceneWindow>();
            window.titleContent = new GUIContent("DEAL Table Scene");
            window.minSize = new Vector2(380, 300);
            if (window.game == null && Selection.activeObject is GlobalInfoSO picked) window.Pick(picked);
            return window;
        }

        private string Say(string english, string traditionalChinese) => chinese ? traditionalChinese : english;

        public void CreateGUI() => Draw();

        private void Draw()
        {
            var root = rootVisualElement;
            root.Clear();
            DealThemes.Attach(root);
            var page = DealUi.Page();
            root.Add(page);

            var language = DealUi.Button(chinese ? "English" : "中文", () => { chinese = !chinese; Draw(); });
            page.Add(DealUi.Bar(DealUi.Text(Say("New table scene", "新牌桌場景"), DealTextStyle.Title), DealUi.Spacer(), language));
            page.Add(DealUi.Text(Say(
                "A table for a game's data: a seat per player, a hand per seat, the game's shared piles and draw pile, and computer players in the other seats.",
                "依遊戲資料建一張牌桌：每位玩家一個座位、每個座位一手牌、遊戲的公用牌堆和抽牌堆，其餘座位由電腦玩家補上。")));

            var gameField = new ObjectField(Say("Game data (Global Info)", "遊戲資料（Global Info）")) { name = "game-data", objectType = typeof(GlobalInfoSO), allowSceneObjects = false, value = game };
            var seatsField = new IntegerField(Say("Seats", "座位數")) { name = "seats", value = seats };
            var orientationField = new EnumField(Say("Screen", "畫面方向"), orientation) { name = "orientation" };
            var seedField = new IntegerField(Say("Seed (0 = new deal every time)", "種子（0 = 每次不同）")) { name = "seed", value = seed };
            var pathField = new TextField(Say("Scene", "場景")) { name = "scene-path", value = scenePath };
            var status = new Label { name = "status" };
            status.style.whiteSpace = WhiteSpace.Normal;

            gameField.RegisterValueChangedCallback(e =>
            {
                Pick(e.newValue as GlobalInfoSO);
                seatsField.SetValueWithoutNotify(seats);
                pathField.SetValueWithoutNotify(scenePath);
            });
            seatsField.RegisterValueChangedCallback(e => seats = e.newValue);
            orientationField.RegisterValueChangedCallback(e => orientation = (TableOrientation)e.newValue);
            seedField.RegisterValueChangedCallback(e => seed = e.newValue);
            pathField.RegisterValueChangedCallback(e => scenePath = e.newValue);

            var build = DealUi.Button(Say("Build", "建立"), () => status.text = BuildNow(), DealButtonWeight.Primary);
            build.name = "build";
            page.Add(DealUi.Card(null, gameField, seatsField, orientationField, seedField, pathField));
            page.Add(DealUi.Row(build));
            page.Add(status);
            var upright = DealUi.Notice(Say(
                "Upright is a first draft: the background turns upright and the middle of the table shrinks, but the seats are not yet fitted to it (some lie off the felt or overlap). Check the scene before using it.",
                "直向只是初稿：背景換成直的、桌子中間縮小，但座位還沒有配合它擺好（有的落在桌布外或互相重疊）。用之前請先看過場景。"));
            upright.style.display = orientation == TableOrientation.Portrait ? DisplayStyle.Flex : DisplayStyle.None;
            orientationField.RegisterValueChangedCallback(e =>
                upright.style.display = (TableOrientation)e.newValue == TableOrientation.Portrait ? DisplayStyle.Flex : DisplayStyle.None);
            page.Add(upright);
        }

        /// <summary> Takes a game's data and the defaults that follow from it. </summary>
        private void Pick(GlobalInfoSO picked)
        {
            game = picked;
            if (picked == null) return;
            seats = Mathf.Clamp(picked.MaxPlayerCount, DealTableLayout.MinSeats, DealTableLayout.MaxSeats);
            var folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(picked))?.Replace('\\', '/');
            if (string.IsNullOrEmpty(folder) || !folder.StartsWith("Assets")) folder = "Assets";
            var name = string.IsNullOrWhiteSpace(picked.GameName) ? picked.name : picked.GameName;
            scenePath = $"{folder}/{Sanitize(name)} Table.unity";
        }

        private static string Sanitize(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Trim();
        }

        /// <summary> Builds the scene and opens it; returns what to tell the user. </summary>
        private string BuildNow()
        {
            if (game == null) return Say("Pick the game data first.", "請先選遊戲資料。");
            if (seats < game.MaxPlayerCount)
                return Say($"This game seats {game.MaxPlayerCount} players: give at least {game.MaxPlayerCount} seats.",
                    $"這個遊戲有 {game.MaxPlayerCount} 位玩家：座位至少要 {game.MaxPlayerCount} 個。");
            if (string.IsNullOrWhiteSpace(scenePath) || !scenePath.StartsWith("Assets/") || !scenePath.EndsWith(".unity"))
                return Say("The scene must be a path under Assets/ ending in .unity.", "場景路徑要在 Assets/ 底下，以 .unity 結尾。");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return Say("Not built: the open scene was not saved.", "沒有建立：目前開著的場景沒有存。");

            var layout = DealTableLayout.For(game);
            layout.seats = seats;
            layout.orientation = orientation;
            layout.seed = seed;
            try
            {
                var folder = Path.GetDirectoryName(scenePath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
                DealTableBuilder.Build(layout, game, scenePath);
                return Say($"Built {scenePath}: {seats} seats. Press Play.", $"已建立 {scenePath}：{seats} 個座位。按 Play 就能玩。");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return Say("Not built: ", "沒有建立：") + e.Message;
            }
        }
    }
}
