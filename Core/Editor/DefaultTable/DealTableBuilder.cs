using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.Status;
using Mustaverse.DEAL.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Mustaverse.DEAL.EditorTools.DefaultTable
{
    /// <summary> What <see cref="DealTableBuilder.Build"/> made, so a game can add its own things on top. </summary>
    public sealed class DealTableScene
    {
        public Scene Scene;
        public DealEngine Engine;
        public BaseTable Table;

        /// <summary> The object the seats and the table's own piles hang under. </summary>
        public Transform TableRoot;

        /// <summary> The dialogs the seats show (choices, confirmations). </summary>
        public DialogManager Dialogs;

        public BaseSeat[] Seats;

        /// <summary> Each seat's hands: <c>Hands[seat][0]</c> is the hand named "Hand {seat}". </summary>
        public BaseDeck[][] Hands;

        /// <summary> The shared piles, in the order of the game's system decks. </summary>
        public BaseDeck[] SharedPiles;

        /// <summary> The draw piles, in the order of the game's tiles. </summary>
        public BaseTile[] DrawPiles;

        /// <summary> Fills the other seats with computer players and seeds the shuffle. </summary>
        public LocalSeats LocalSeats;

        /// <summary>
        /// Keeps the lasting statuses (shields, lost turns, buffs). Every status block needs one in the scene;
        /// without it they do nothing and warn.
        /// </summary>
        public StatusManager Statuses;

        /// <summary>
        /// The two plates in the middle of the table art (first pad, second pad). A plate a pile lies on shows that
        /// pile's name; a plate no pile uses is hidden.
        /// </summary>
        public GameObject[] Signs = new GameObject[0];

        /// <summary> The text on each plate. </summary>
        public TMPro.TMP_Text[] SignLabels = new TMPro.TMP_Text[0];

        /// <summary> Shows a plate with a game's own word on it (also a plate the default table hid). </summary>
        public void ShowSign(int pad, string text)
        {
            if (pad < 0 || pad >= Signs.Length || Signs[pad] == null) return;
            Signs[pad].SetActive(true);
            if (SignLabels[pad] != null) SignLabels[pad].text = text;
        }

        /// <summary> A shared pile by its object name. </summary>
        public BaseDeck SharedPile(string name) => SharedPiles.FirstOrDefault(p => p.name == name);

        public void Save()
        {
            EditorSceneManager.MarkSceneDirty(Scene);
            EditorSceneManager.SaveScene(Scene);
        }
    }

    /// <summary>
    /// Builds a table that can be played from plain data (<see cref="DealTableLayout"/>) and a game's data
    /// (<see cref="GlobalInfoSO"/>): camera, engine, the table art, the dialogs, a seat with its hands per player,
    /// the shared and draw piles, and the computer players for the other seats. Object names are fixed:
    /// "Seat {i}", "Hand {i}", "Local Seats", and the pile names the layout gives.
    /// </summary>
    public static class DealTableBuilder
    {
        /// <summary> The scene every table starts from (camera, event system, engine, table art, dialogs). </summary>
        public const string TemplateGuid = "5f0b7c2e9a4d4e1b8c3f6a2d7e9b1c40";

        public static readonly Vector2 SeatSize = new Vector2(150, 44);
        public static readonly Vector2 CardSize = new Vector2(162, 226);

        /// <summary> Where the table art draws the card shoe. </summary>
        public static readonly Vector2 ShoePlace = new Vector2(505, 300);

        public static string TemplatePath => AssetDatabase.GUIDToAssetPath(TemplateGuid);

        /// <summary>
        /// Writes the table to <paramref name="scenePath"/> (replacing what is there), leaves it open and saved.
        /// </summary>
        public static DealTableScene Build(DealTableLayout layout, GlobalInfoSO game, string scenePath)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            var problems = layout.Problems();
            if (problems.Count > 0) throw new ArgumentException("The table cannot be built: " + string.Join("; ", problems));
            if (string.IsNullOrEmpty(TemplatePath)) throw new InvalidOperationException("The table template scene is missing from the DEAL package.");
            var gamePath = game != null ? AssetDatabase.GetAssetPath(game) : null;

            AssetDatabase.DeleteAsset(scenePath);
            if (!AssetDatabase.CopyAsset(TemplatePath, scenePath))
                throw new InvalidOperationException($"Could not write the scene to '{scenePath}'.");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            var table = UnityEngine.Object.FindFirstObjectByType<BaseTable>();
            PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(table.gameObject),
                PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var built = new DealTableScene
            {
                Scene = scene,
                Table = table,
                Engine = UnityEngine.Object.FindFirstObjectByType<DealEngine>(),
                Dialogs = UnityEngine.Object.FindFirstObjectByType<DialogManager>(),
                TableRoot = table.SeatArray[0].transform.parent,
            };

            if (layout.orientation == TableOrientation.Portrait) TurnArtUpright(built);
            BuildSharedPiles(layout, built);
            BuildDrawPiles(layout, built);
            BuildSeats(layout, built);
            EditorUtility.SetDirty(table);

            // Opening the scene unloads assets created earlier in the same run, so fetch the game data again.
            if (!string.IsNullOrEmpty(gamePath))
            {
                game = AssetDatabase.LoadAssetAtPath<GlobalInfoSO>(gamePath);
                if (game == null) throw new InvalidOperationException($"The game data '{gamePath}' was not saved.");
            }
            var engine = new SerializedObject(built.Engine);
            engine.FindProperty("globalInfoSO").objectReferenceValue = game;
            engine.ApplyModifiedPropertiesWithoutUndo();

            built.LocalSeats = new GameObject("Local Seats").AddComponent<LocalSeats>();
            Set(built.LocalSeats, "seed", layout.seed);

            // Dialogs wait for the cards to settle and open small in a corner, so the table stays readable.
            if (built.Dialogs != null && built.Dialogs.GetComponent<DialogPacing>() == null)
                built.Dialogs.gameObject.AddComponent<DialogPacing>();

            // Status blocks look the manager up in the scene and nothing else creates one.
            built.Statuses = UnityEngine.Object.FindFirstObjectByType<StatusManager>();
            if (built.Statuses == null) built.Statuses = new GameObject("Status Manager").AddComponent<StatusManager>();

            built.Save();
            return built;
        }

        // ── piles ──

        private static void BuildSharedPiles(DealTableLayout layout, DealTableScene built)
        {
            var table = built.Table;
            // The table art carries two pads, each with a pile of the art's own; a pad no pile of the layout
            // takes stays as a sign.
            var pads = table.SystemDeckArray.Take(2).ToArray();
            var shared = layout.piles.Where(p => p.role == TablePileRole.Shared).ToList();
            var onPad = new TablePileLayout[pads.Length];
            foreach (var pile in shared)
            {
                if (pile.place == TablePilePlace.FirstPad && pads.Length > 0) onPad[0] = pile;
                if (pile.place == TablePilePlace.SecondPad && pads.Length > 1) onPad[1] = pile;
            }
            foreach (var pile in shared.Where(p => p.place == TablePilePlace.Auto))
            {
                var free = Array.IndexOf(onPad, null);
                if (free < 0) break;
                onPad[free] = pile;
            }

            var made = new Dictionary<TablePileLayout, BaseDeck>();
            built.Signs = new GameObject[pads.Length];
            built.SignLabels = new TMPro.TMP_Text[pads.Length];
            for (var i = 0; i < pads.Length; i++)
            {
                var pad = pads[i].gameObject;
                // The plate a pad's pile hangs under, and the word on it.
                var sign = pad.transform.parent != null && pad.transform.parent != built.TableRoot ? pad.transform.parent.gameObject : null;
                var label = sign != null
                    ? sign.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(text => !text.transform.IsChildOf(pad.transform))
                    : null;
                built.Signs[i] = sign;
                built.SignLabels[i] = label;
                UnityEngine.Object.DestroyImmediate(pads[i]);
                if (onPad[i] == null)
                {
                    // An empty coloured plate reads as a button with its word missing: hide the whole plate.
                    if (sign != null) sign.SetActive(false);
                    continue;
                }
                if (!string.IsNullOrEmpty(onPad[i].name)) pad.name = onPad[i].name;
                if (label != null) label.text = pad.name;
                var pile = pad.AddComponent<TablePile>();
                if (!Mathf.Approximately(onPad[i].scale, 1f)) pad.transform.localScale = Vector3.one * onPad[i].scale;
                var stack = pad.GetComponent<HorizontalLayoutGroup>();
                if (stack == null) stack = pad.AddComponent<HorizontalLayoutGroup>();
                Stack(stack, onPad[i].spacing);
                made[onPad[i]] = pile;
            }

            var row = 0;
            foreach (var pile in shared.Where(p => !made.ContainsKey(p)))
            {
                var position = pile.place == TablePilePlace.At ? pile.position : MiddleRow(layout, row++);
                var width = pile.cardsAcross * CardSize.x + (pile.cardsAcross - 1) * pile.spacing;
                var go = NewUi(string.IsNullOrEmpty(pile.name) ? "Shared Pile" : pile.name, built.TableRoot, position, new Vector2(width, CardSize.y));
                go.transform.localScale = Vector3.one * pile.scale;
                Stack(go.AddComponent<HorizontalLayoutGroup>(), pile.spacing);
                made[pile] = go.AddComponent<TablePile>();
            }

            built.SharedPiles = shared.Select(p => made[p]).ToArray();
            Set(table, "systemDeckArray", built.SharedPiles);
        }

        /// <summary> Shared piles the pads cannot take lie in a row under the pads. </summary>
        private static Vector2 MiddleRow(DealTableLayout layout, int index)
        {
            var step = 130f;
            return layout.orientation == TableOrientation.Portrait
                ? new Vector2(-260 + index * step, 60)
                : new Vector2(-260 + index * step, -40);
        }

        private static void BuildDrawPiles(DealTableLayout layout, DealTableScene built)
        {
            var table = built.Table;
            var draws = layout.piles.Where(p => p.role == TablePileRole.Draw).ToList();
            var shoe = table.SystemTileArray.FirstOrDefault();
            if (shoe == null || draws.Count == 0)
            {
                built.DrawPiles = table.SystemTileArray;
                return;
            }
            var tiles = new List<BaseTile>();
            for (var i = 0; i < draws.Count; i++)
            {
                var tile = i == 0 ? shoe : UnityEngine.Object.Instantiate(shoe, shoe.transform.parent);
                if (!string.IsNullOrEmpty(draws[i].name)) tile.name = draws[i].name;
                var place = draws[i].place == TablePilePlace.At
                    ? draws[i].position
                    : Shoe(layout) + new Vector2(0, -150 * i);
                ((RectTransform)tile.transform).anchoredPosition = place;
                if (!Mathf.Approximately(draws[i].scale, 1f)) tile.transform.localScale = Vector3.one * draws[i].scale;
                EditorUtility.SetDirty(tile);
                tiles.Add(tile);
            }
            built.DrawPiles = tiles.ToArray();
            Set(table, "systemTileArray", built.DrawPiles);
        }

        private static Vector2 Shoe(DealTableLayout layout) =>
            layout.orientation == TableOrientation.Portrait ? new Vector2(300, 470) : ShoePlace;

        // ── seats ──

        private static void BuildSeats(DealTableLayout layout, DealTableScene built)
        {
            var table = built.Table;
            UnityEngine.Object.DestroyImmediate(table.SeatArray[0].gameObject);

            var places = layout.seatPlaces != null && layout.seatPlaces.Length == layout.seats
                ? layout.seatPlaces
                : DealTableSeating.Around(layout.seats, layout.orientation);
            built.Seats = new BaseSeat[layout.seats];
            built.Hands = new BaseDeck[layout.seats][];
            var decks = new UserDeckArray[layout.seats];
            for (var i = 0; i < layout.seats; i++)
            {
                var place = places[i];
                var seatObject = NewUi("Seat " + i, built.TableRoot, place.position, SeatSize);
                built.Seats[i] = seatObject.AddComponent<BaseSeat>();
                built.Seats[i].PlayerUI = built.Dialogs;

                built.Hands[i] = new BaseDeck[layout.handsPerSeat];
                for (var h = 0; h < layout.handsPerSeat; h++)
                {
                    // Further hands of a seat lie under its first one.
                    var offset = place.handOffset + new Vector2(0, -h * (CardSize.y * place.handScale + 10));
                    var handObject = NewUi(h == 0 ? "Hand " + i : $"Hand {i}.{h + 1}", seatObject.transform, offset, CardSize);
                    handObject.transform.localScale = Vector3.one * place.handScale;
                    Stack(handObject.AddComponent<HorizontalLayoutGroup>(), place.handSpacing);
                    built.Hands[i][h] = handObject.AddComponent<TablePile>();
                }
                decks[i] = new UserDeckArray { Decks = built.Hands[i] };
            }
            Set(table, "seatArray", built.Seats);
            Set(table, "userDeckArray", decks);
        }

        // ── upright screen ──

        /// <summary>
        /// Portrait (first draft): the upright background in place of the wide one, and the middle of the table
        /// (pads, shoe) moved to the centre and made narrower than the screen. The seats are not fitted to it yet.
        /// </summary>
        private static void TurnArtUpright(DealTableScene built)
        {
            var root = built.TableRoot;
            var wide = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "bg_Landscape");
            var uprightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(UprightBackgroundGuid));
            if (wide != null && uprightPrefab != null)
            {
                var upright = (GameObject)PrefabUtility.InstantiatePrefab(uprightPrefab, wide.parent);
                upright.transform.SetSiblingIndex(wide.GetSiblingIndex());
                var from = (RectTransform)wide;
                var to = (RectTransform)upright.transform;
                to.anchorMin = from.anchorMin;
                to.anchorMax = from.anchorMax;
                to.pivot = from.pivot;
                to.anchoredPosition = from.anchoredPosition;
                to.sizeDelta = from.sizeDelta;
                PrefabUtility.UnpackPrefabInstance(upright, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                UnityEngine.Object.DestroyImmediate(wide.gameObject);
            }
            var middle = root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "PublicArea");
            if (middle != null)
            {
                middle.anchoredPosition = new Vector2(0, 120);
                middle.localScale = Vector3.one * 0.8f;
            }
        }

        private const string UprightBackgroundGuid = "6aef6c5c0c4644b67906053d6ec075c4"; // Art/Prefab/bg_Portrait

        // ── helpers ──

        internal static GameObject NewUi(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return go;
        }

        internal static void Stack(HorizontalLayoutGroup layout, float spacing)
        {
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }

        internal static void Set(object target, string name, object value)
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
    }
}
