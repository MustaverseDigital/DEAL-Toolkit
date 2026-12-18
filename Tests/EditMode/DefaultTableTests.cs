using System.Collections.Generic;
using System.Linq;
using System.Text;
using Mustaverse.DEAL.EditorTools.DefaultTable;
using Mustaverse.DEAL.Status;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// 預設牌桌（開源）：牌桌資料能寫成 JSON 再讀回來；同一份資料建兩次，物件名稱和層級一樣；
    /// 2 到 8 個座位都建得出來，座位、手牌、公用牌堆和牌桌美術的牌子彼此不重疊，也都在 1920 x 1080 的畫面裡。
    /// </summary>
    public class DefaultTableTests
    {
        private const string Folder = "Assets/DealDefaultTableTests";
        private static readonly Rect Screen = new Rect(-960, -540, 1920, 1080);

        /// <summary> The hand size the placement is checked for: five cards side by side. </summary>
        private const int HandCards = 5;

        [TearDown]
        public void CleanUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(Folder);
        }

        /// <summary>
        /// The table art has text. When TextMesh Pro finds no settings asset, or one older than it expects (the copy
        /// under the framework's Art/TextMesh Pro is older), it opens its own import prompt as soon as a scene with
        /// text is built; in a batch run without graphics that prompt logs an error and fails the test. So the tests
        /// that build a scene are skipped, with this reason, until the Essential Resources are imported. The check
        /// asks the same question TextMesh Pro asks.
        /// </summary>
        private static void RequireTextResources()
        {
            var settings = Resources.Load<TMPro.TMP_Settings>("TMP Settings");
            var current = typeof(TMPro.TMP_Settings).GetField("s_CurrentAssetVersion",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) as string;
            var version = settings != null ? new SerializedObject(settings).FindProperty("assetVersion")?.stringValue : null;
            if (settings == null || (current != null && version != current))
                Assert.Ignore("Needs the TextMesh Pro Essential Resources (Tools → DEAL → Project Setup, or Window → TextMeshPro → " +
                              "Import TMP Essential Resources): the table art has text, and without them TextMesh Pro opens its import " +
                              "prompt while the scene is built.");
        }

        private static DealTableLayout Everything() => new DealTableLayout
        {
            orientation = TableOrientation.Portrait,
            seats = 3,
            handsPerSeat = 2,
            seed = 42,
            piles = new[]
            {
                new TablePileLayout { name = "Discard", role = TablePileRole.Shared, place = TablePilePlace.FirstPad, spacing = -150f },
                new TablePileLayout { name = "Board", role = TablePileRole.Shared, place = TablePilePlace.At, position = new Vector2(45, -228), scale = 0.55f, spacing = 10f, cardsAcross = 5 },
                new TablePileLayout { name = "Shoe", role = TablePileRole.Draw, place = TablePilePlace.Auto },
            },
            seatPlaces = new[]
            {
                new SeatLayout { position = new Vector2(-560, -250), handOffset = new Vector2(165, 5), handScale = 0.9f, handSpacing = -112f },
                new SeatLayout { position = new Vector2(-560, 130), handOffset = new Vector2(-35, -85), handScale = 0.5f, handSpacing = -138f },
                new SeatLayout { position = new Vector2(420, 130), handOffset = new Vector2(-35, -85), handScale = 0.5f, handSpacing = -138f },
            },
        };

        [Test]
        public void Layout_WritesToJsonAndReadsBackTheSame()
        {
            var layout = Everything();
            var json = layout.ToJson();
            var back = DealTableLayout.FromJson(json);

            Assert.AreEqual(json, back.ToJson());
            Assert.AreEqual(TableOrientation.Portrait, back.orientation);
            Assert.AreEqual(3, back.seats);
            Assert.AreEqual(2, back.handsPerSeat);
            Assert.AreEqual(42, back.seed);
            Assert.AreEqual(3, back.piles.Length);
            Assert.AreEqual("Board", back.piles[1].name);
            Assert.AreEqual(TablePilePlace.At, back.piles[1].place);
            Assert.AreEqual(new Vector2(45, -228), back.piles[1].position);
            Assert.AreEqual(5, back.piles[1].cardsAcross);
            Assert.AreEqual(TablePileRole.Draw, back.piles[2].role);
            Assert.AreEqual(new Vector2(-35, -85), back.seatPlaces[2].handOffset);
            StringAssert.Contains("\"orientation\": 1", json, "plain values only: the orientation is written as a number");
        }

        [Test]
        public void Layout_FromJsonWithoutListsHasEmptyLists()
        {
            var back = DealTableLayout.FromJson("{\"seats\": 4}");
            Assert.AreEqual(4, back.seats);
            Assert.IsNotNull(back.piles);
            Assert.IsNotNull(back.seatPlaces);
            CollectionAssert.IsEmpty(back.Problems());
        }

        [Test]
        public void Layout_ForGameData_HasASeatPerPlayerAndAPilePerDeckAndTile()
        {
            var game = Game(players: 3, decks: 2, tiles: 1);
            var layout = DealTableLayout.For(game);
            Assert.AreEqual(3, layout.seats);
            Assert.AreEqual(1, layout.handsPerSeat);
            Assert.AreEqual(2, layout.piles.Count(p => p.role == TablePileRole.Shared));
            Assert.AreEqual(1, layout.piles.Count(p => p.role == TablePileRole.Draw));
            Assert.AreEqual("Deck 0", layout.piles[0].name);
            Object.DestroyImmediate(game);
        }

        [Test]
        public void Layout_ForGameData_OneDeckForTwoPiles_NumbersThem()
        {
            var game = Game(players: 2, decks: 1, tiles: 1);
            game.SystemDecks = new[] { game.SystemDecks[0], game.SystemDecks[0], ScriptableObject.CreateInstance<DeckSO>() };
            game.SystemDecks[2].name = "Other";
            var layout = DealTableLayout.For(game);
            CollectionAssert.AreEqual(new[] { "Deck 0 1", "Deck 0 2", "Other" }, layout.piles.Where(p => p.role == TablePileRole.Shared).Select(p => p.name));
            CollectionAssert.IsEmpty(layout.Problems());
            Object.DestroyImmediate(game);
        }

        [Test]
        public void Layout_Problems_NameWhatCannotBeBuilt()
        {
            Assert.IsNotEmpty(new DealTableLayout { seats = 0 }.Problems());
            Assert.IsNotEmpty(new DealTableLayout { seats = 9 }.Problems());
            Assert.IsNotEmpty(new DealTableLayout { seats = 2, seatPlaces = new[] { new SeatLayout() } }.Problems());
            Assert.IsNotEmpty(new DealTableLayout
            {
                piles = new[]
                {
                    new TablePileLayout { name = "A", place = TablePilePlace.FirstPad },
                    new TablePileLayout { name = "B", place = TablePilePlace.FirstPad },
                },
            }.Problems());
            Assert.IsNotEmpty(new DealTableLayout { piles = new[] { new TablePileLayout { role = TablePileRole.Draw, place = TablePilePlace.SecondPad } } }.Problems());
            Assert.Throws<System.ArgumentException>(() => DealTableBuilder.Build(new DealTableLayout { seats = 9 }, null, Folder + "/Bad.unity"));
        }

        [Test]
        public void Build_SameDataTwice_SameNamesAndHierarchy()
        {
            RequireTextResources();
            AssetDatabase.CreateFolder("Assets", "DealDefaultTableTests");
            var game = GameAsset(players: 4, decks: 2, tiles: 1);
            var layout = DealTableLayout.For(game);

            DealTableBuilder.Build(layout, game, Folder + "/A.unity");
            var first = Hierarchy();
            DealTableBuilder.Build(DealTableLayout.FromJson(layout.ToJson()), game, Folder + "/B.unity");
            var second = Hierarchy();

            Assert.AreEqual(first, second);
            foreach (var name in new[] { "Camera", "DEAL Engine", "PlayerCanvas", "TableCanvas", "EventSystem", "Local Seats" })
                StringAssert.Contains("\n" + name + " [", "\n" + first, $"root '{name}'");
            for (var i = 0; i < 4; i++)
            {
                StringAssert.Contains($"  Seat {i} [RectTransform, BaseSeat]", first);
                StringAssert.Contains($"    Hand {i} [RectTransform, HorizontalLayoutGroup, TablePile]", first);
            }
            Assert.IsFalse(first.Contains("<missing>"), "no missing scripts");
        }

        [Test]
        public void Build_PutsOneStatusManagerInTheScene_SoStatusBlocksWork()
        {
            RequireTextResources();
            AssetDatabase.CreateFolder("Assets", "DealDefaultTableTests");
            var built = DealTableBuilder.Build(new DealTableLayout { seats = 2 }, null, Folder + "/Statuses.unity");

            Assert.IsNotNull(built.Statuses, "the table has a status manager");
            Assert.AreEqual(1, Object.FindObjectsByType<StatusManager>(FindObjectsSortMode.None).Length, "exactly one");
            Assert.AreEqual(built.Scene, built.Statuses.gameObject.scene, "in the table's own scene");
        }

        [Test]
        public void Build_APlateShowsItsPilesName_AnUnusedPlateIsHidden()
        {
            RequireTextResources();
            AssetDatabase.CreateFolder("Assets", "DealDefaultTableTests");
            var layout = new DealTableLayout
            {
                seats = 2,
                piles = new[]
                {
                    new TablePileLayout { name = "Discard", role = TablePileRole.Shared, place = TablePilePlace.FirstPad },
                    new TablePileLayout { name = "Board", role = TablePileRole.Shared, place = TablePilePlace.At, position = new Vector2(45, -228) },
                },
            };
            var built = DealTableBuilder.Build(layout, null, Folder + "/Plates.unity");

            Assert.AreEqual(2, built.Signs.Length);
            Assert.IsTrue(built.Signs[0].activeSelf);
            Assert.AreEqual("Discard", built.SignLabels[0].text, "the plate names the pile lying on it");
            Assert.IsFalse(built.Signs[1].activeSelf, "no pile on the second plate: it is hidden");
            Assert.AreNotEqual("PLAYER", built.SignLabels[0].text);

            built.ShowSign(1, "HOLD'EM");
            Assert.IsTrue(built.Signs[1].activeSelf, "a game can show a plate with its own word");
            Assert.AreEqual("HOLD'EM", built.SignLabels[1].text);
        }

        [Test]
        public void Build_TwoToEightSeats_NothingOverlapsAndAllOnScreen()
        {
            RequireTextResources();
            AssetDatabase.CreateFolder("Assets", "DealDefaultTableTests");
            var report = new StringBuilder();
            var faults = new List<string>();
            for (var seats = 2; seats <= 8; seats++)
            {
                var game = GameAsset(players: seats, decks: 2, tiles: 1, name: "Game" + seats);
                var built = DealTableBuilder.Build(DealTableLayout.For(game), game, $"{Folder}/Seats{seats}.unity");
                Assert.AreEqual(seats, built.Seats.Length);
                Assert.AreEqual(seats, built.Table.UserDeckArray.Length);

                var root = (RectTransform)built.TableRoot;
                root.anchorMin = root.anchorMax = Vector2.zero;
                root.pivot = new Vector2(0.5f, 0.5f);
                root.sizeDelta = new Vector2(1920, 1080);
                root.localScale = Vector3.one;

                var seatRects = new List<(string what, Rect rect)>();
                for (var i = 0; i < seats; i++)
                {
                    seatRects.Add(($"seat {i}", RectOf(root, (RectTransform)built.Seats[i].transform)));
                    var hand = (RectTransform)built.Hands[i][0].transform;
                    var stack = hand.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                    var cards = i == 0 ? 10 : HandCards;
                    var width = (DealTableBuilder.CardSize.x + (cards - 1) * (DealTableBuilder.CardSize.x + stack.spacing)) * hand.localScale.x;
                    var r = RectOf(root, hand);
                    seatRects.Add(($"hand {i}", new Rect(r.xMin, r.yMin, width, r.height)));
                }
                var fixedRects = new List<(string what, Rect rect)>();
                foreach (var pile in built.SharedPiles) fixedRects.Add(("pile " + pile.name, RectOf(root, (RectTransform)pile.transform)));
                foreach (var tile in built.DrawPiles) fixedRects.Add(("draw " + tile.name, RectOf(root, (RectTransform)tile.transform)));
                foreach (var sign in root.GetComponentsInChildren<RectTransform>(true).Where(t => t.name.StartsWith("item_Section")))
                    fixedRects.Add(("sign " + sign.name, RectOf(root, sign)));
                Assert.GreaterOrEqual(fixedRects.Count(f => f.what.StartsWith("sign ")), 2, "the two pads of the table art");

                for (var a = 0; a < seatRects.Count; a++)
                {
                    if (!(Screen.Contains(seatRects[a].rect.min) && Screen.Contains(seatRects[a].rect.max)))
                        faults.Add($"{seats} seats: {seatRects[a].what} {seatRects[a].rect} leaves the screen");
                    for (var b = a + 1; b < seatRects.Count; b++)
                        if (!(seatRects[a].what.EndsWith(" 0") && seatRects[b].what.EndsWith(" 0")) && Overlaps(seatRects[a].rect, seatRects[b].rect))
                            faults.Add($"{seats} seats: {seatRects[a].what} {seatRects[a].rect} overlaps {seatRects[b].what} {seatRects[b].rect}");
                    foreach (var f in fixedRects)
                        if (Overlaps(seatRects[a].rect, f.rect))
                            faults.Add($"{seats} seats: {seatRects[a].what} {seatRects[a].rect} overlaps {f.what} {f.rect}");
                }
                report.AppendLine($"{seats} seats: {seatRects.Count} seat rects clear of each other and of {fixedRects.Count} table rects");
            }
            Debug.Log(report.ToString());
            CollectionAssert.IsEmpty(faults, string.Join("\n", faults));
        }

        // ── helpers ──

        private static bool Overlaps(Rect a, Rect b) => new Rect(a.x + 0.5f, a.y + 0.5f, a.width - 1f, a.height - 1f).Overlaps(b);

        private static Rect RectOf(RectTransform root, RectTransform t)
        {
            var corners = new Vector3[4];
            t.GetWorldCorners(corners);
            var min = root.InverseTransformPoint(corners[0]);
            var max = root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static GlobalInfoSO Game(int players, int decks, int tiles)
        {
            var game = ScriptableObject.CreateInstance<GlobalInfoSO>();
            game.MaxPlayerCount = players;
            game.DeckPerPlayer = 1;
            game.SystemDecks = Enumerable.Range(0, decks).Select(i =>
            {
                var deck = ScriptableObject.CreateInstance<DeckSO>();
                deck.name = "Deck " + i;
                return deck;
            }).ToArray();
            game.Tiles = Enumerable.Range(0, tiles).Select(i => ScriptableObject.CreateInstance<TileSO>()).ToArray();
            return game;
        }

        private static GlobalInfoSO GameAsset(int players, int decks, int tiles, string name = "Game")
        {
            var game = Game(players, decks, tiles);
            AssetDatabase.CreateAsset(game, $"{Folder}/{name}.asset");
            return game;
        }

        /// <summary> Every object of the open scene: its name, its components, indented by depth. </summary>
        private static string Hierarchy()
        {
            var text = new StringBuilder();
            void Walk(Transform t, int depth)
            {
                var components = t.GetComponents<Component>().Select(c => c == null ? "<missing>" : c.GetType().Name);
                text.Append(new string(' ', depth * 2)).Append(t.name).Append(" [").Append(string.Join(", ", components)).Append("]\n");
                foreach (Transform child in t) Walk(child, depth + 1);
            }
            foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects()) Walk(go.transform, 0);
            return text.ToString();
        }
    }
}
