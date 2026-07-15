#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Editor
{
    [CustomPropertyDrawer(typeof(ActionActorParams))]
    public class ActionActorParamsPropertyDrawer : PropertyDrawer
    {
        private const float LineMargin = 2f;
        private const float HelpBoxHeight = 30f;

        // Cache GlobalInfoSO lookup per inspector session
        private static GlobalInfoSO _cachedGlobalInfo;
        private static double _lastGlobalInfoLookupTime;
        private const double LookupCooldown = 2.0; // seconds

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var type = property.FindPropertyRelative("type");
            var specificIndex = property.FindPropertyRelative("specificIndex");
            var indexOffset = property.FindPropertyRelative("indexOffset");
            var subDeckIndex = property.FindPropertyRelative("subDeckIndex");

            var actorType = (ActionActor)type.enumValueIndex;
            var globalInfo = FindGlobalInfo();
            float y = position.y;

            // ─── Header label ───
            EditorGUI.LabelField(new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight), label, EditorStyles.boldLabel);
            y += EditorGUIUtility.singleLineHeight + LineMargin;

            EditorGUI.indentLevel++;

            // ─── Type dropdown with friendly labels ───
            var typeRect = new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.PropertyField(typeRect, type, new GUIContent("Target Type"));
            y += EditorGUIUtility.singleLineHeight + LineMargin;

            // ─── Type-specific fields ───
            if (actorType == ActionActor.SystemTile)
            {
                y = DrawIndexDropdown(position.x, y, position.width, specificIndex, globalInfo?.Tiles, "Tile", "System Tile");
            }
            else if (actorType == ActionActor.SystemDeck)
            {
                y = DrawIndexDropdown(position.x, y, position.width, specificIndex, globalInfo?.SystemDecks, "Deck", "System Deck");
            }
            else if (actorType == ActionActor.SpecificPlayer)
            {
                y = DrawPlayerIndexDropdown(position.x, y, position.width, specificIndex, globalInfo);
            }

            if (actorType == ActionActor.NextPlayer || actorType == ActionActor.LastPlayer)
            {
                var offsetLabel = actorType == ActionActor.NextPlayer ? "Players Ahead" : "Players Behind";
                var offsetRect = new Rect(position.x, y, position.width, EditorGUIUtility.singleLineHeight);
                EditorGUI.PropertyField(offsetRect, indexOffset, new GUIContent(offsetLabel));
                y += EditorGUIUtility.singleLineHeight + LineMargin;
            }

            if (NeedsSubDeckIndex(actorType))
            {
                y = DrawSubDeckField(position.x, y, position.width, subDeckIndex, globalInfo);
            }

            // ─── Context info ───
            if (globalInfo == null)
            {
                var helpRect = new Rect(position.x, y, position.width, HelpBoxHeight);
                EditorGUI.HelpBox(helpRect, "No GlobalInfoSO found — showing raw indices. Add a GlobalInfoSO to the scene's DealEngine or FSM.", MessageType.Info);
            }

            EditorGUI.indentLevel--;
            property.serializedObject.ApplyModifiedProperties();
            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var type = property.FindPropertyRelative("type");
            if (type == null)
                return EditorGUIUtility.singleLineHeight;

            var actorType = (ActionActor)type.enumValueIndex;
            var globalInfo = FindGlobalInfo();

            // Header + type dropdown
            float height = (EditorGUIUtility.singleLineHeight + LineMargin) * 2;

            // specificIndex (as dropdown or array)
            if (actorType == ActionActor.SystemTile || actorType == ActionActor.SystemDeck || actorType == ActionActor.SpecificPlayer)
            {
                var specificIndex = property.FindPropertyRelative("specificIndex");
                height += GetIndexFieldHeight(specificIndex, actorType, globalInfo);
            }

            // indexOffset
            if (actorType == ActionActor.NextPlayer || actorType == ActionActor.LastPlayer)
                height += EditorGUIUtility.singleLineHeight + LineMargin;

            // subDeckIndex
            if (NeedsSubDeckIndex(actorType))
                height += EditorGUIUtility.singleLineHeight + LineMargin;

            // Help box when no GlobalInfo
            if (globalInfo == null)
                height += HelpBoxHeight + LineMargin;

            return height;
        }

        // ─── Dropdown Drawers ────────────────────────────────────────

        /// <summary>
        /// Draw a dropdown for SystemTile or SystemDeck indices with asset names.
        /// For single-select: shows a popup dropdown.
        /// For multi-select (array size > 1): shows labeled array elements.
        /// </summary>
        private float DrawIndexDropdown(float x, float y, float width, SerializedProperty specificIndex,
            ScriptableObject[] sourceArray, string itemLabel, string fieldLabel)
        {
            if (sourceArray != null && sourceArray.Length > 0)
            {
                // Build display names — use Label property (displayName with filename fallback)
                var names = new string[sourceArray.Length];
                for (int i = 0; i < sourceArray.Length; i++)
                {
                    var obj = sourceArray[i];
                    string label;
                    if (obj is TileSO tile) label = tile.Label;
                    else if (obj is DeckSO deck) label = deck.Label;
                    else label = obj != null ? obj.name : "null";
                    names[i] = $"[{i}] {label}";
                }

                // Single index → popup dropdown
                if (specificIndex.arraySize <= 1)
                {
                    if (specificIndex.arraySize == 0)
                        specificIndex.arraySize = 1;

                    var element = specificIndex.GetArrayElementAtIndex(0);
                    var currentValue = element.intValue;

                    var rect = new Rect(x, y, width, EditorGUIUtility.singleLineHeight);
                    var newValue = EditorGUI.Popup(rect, fieldLabel, currentValue, names);
                    element.intValue = newValue;
                    y += EditorGUIUtility.singleLineHeight + LineMargin;

                    // Validation
                    if (currentValue >= sourceArray.Length)
                    {
                        var warnRect = new Rect(x, y, width, HelpBoxHeight);
                        EditorGUI.HelpBox(warnRect, $"{itemLabel} index {currentValue} is out of range (max: {sourceArray.Length - 1})", MessageType.Warning);
                        y += HelpBoxHeight + LineMargin;
                    }
                }
                else
                {
                    // Multiple indices → labeled list
                    var headerRect = new Rect(x, y, width, EditorGUIUtility.singleLineHeight);
                    EditorGUI.LabelField(headerRect, $"{fieldLabel}s ({specificIndex.arraySize} targets)", EditorStyles.miniLabel);
                    y += EditorGUIUtility.singleLineHeight + LineMargin;

                    for (int i = 0; i < specificIndex.arraySize; i++)
                    {
                        var element = specificIndex.GetArrayElementAtIndex(i);
                        var rect = new Rect(x, y, width, EditorGUIUtility.singleLineHeight);
                        element.intValue = EditorGUI.Popup(rect, $"  Target {i}", element.intValue, names);
                        y += EditorGUIUtility.singleLineHeight + LineMargin;
                    }

                    // Array size controls
                    var indent = EditorGUI.indentLevel * 15f;
                    var halfWidth = (width - indent) * 0.5f;
                    if (GUI.Button(new Rect(x + indent, y, halfWidth, EditorGUIUtility.singleLineHeight), "+ Add Target"))
                        specificIndex.arraySize++;
                    if (specificIndex.arraySize > 1 && GUI.Button(new Rect(x + indent + halfWidth, y, halfWidth, EditorGUIUtility.singleLineHeight), "- Remove Last"))
                        specificIndex.arraySize--;
                    y += EditorGUIUtility.singleLineHeight + LineMargin;
                }
            }
            else
            {
                // No GlobalInfo — fall back to raw array
                var expandedHeight = EditorGUI.GetPropertyHeight(specificIndex);
                var rect = new Rect(x, y, width, expandedHeight);
                EditorGUI.PropertyField(rect, specificIndex, new GUIContent($"{fieldLabel} Index"));
                y += expandedHeight + LineMargin;
            }

            return y;
        }

        private float DrawPlayerIndexDropdown(float x, float y, float width, SerializedProperty specificIndex, GlobalInfoSO globalInfo)
        {
            if (globalInfo != null && globalInfo.MaxPlayerCount > 0)
            {
                var names = new string[globalInfo.MaxPlayerCount];
                for (int i = 0; i < globalInfo.MaxPlayerCount; i++)
                    names[i] = $"[{i}] Player {i + 1}";

                if (specificIndex.arraySize <= 1)
                {
                    if (specificIndex.arraySize == 0) specificIndex.arraySize = 1;
                    var element = specificIndex.GetArrayElementAtIndex(0);
                    var rect = new Rect(x, y, width, EditorGUIUtility.singleLineHeight);
                    element.intValue = EditorGUI.Popup(rect, "Player", element.intValue, names);
                    y += EditorGUIUtility.singleLineHeight + LineMargin;
                }
                else
                {
                    var headerRect = new Rect(x, y, width, EditorGUIUtility.singleLineHeight);
                    EditorGUI.LabelField(headerRect, $"Players ({specificIndex.arraySize} targets)", EditorStyles.miniLabel);
                    y += EditorGUIUtility.singleLineHeight + LineMargin;

                    for (int i = 0; i < specificIndex.arraySize; i++)
                    {
                        var element = specificIndex.GetArrayElementAtIndex(i);
                        var rect = new Rect(x, y, width, EditorGUIUtility.singleLineHeight);
                        element.intValue = EditorGUI.Popup(rect, $"  Target {i}", element.intValue, names);
                        y += EditorGUIUtility.singleLineHeight + LineMargin;
                    }

                    var indent = EditorGUI.indentLevel * 15f;
                    var halfWidth = (width - indent) * 0.5f;
                    if (GUI.Button(new Rect(x + indent, y, halfWidth, EditorGUIUtility.singleLineHeight), "+ Add Player"))
                        specificIndex.arraySize++;
                    if (specificIndex.arraySize > 1 && GUI.Button(new Rect(x + indent + halfWidth, y, halfWidth, EditorGUIUtility.singleLineHeight), "- Remove Last"))
                        specificIndex.arraySize--;
                    y += EditorGUIUtility.singleLineHeight + LineMargin;
                }
            }
            else
            {
                var expandedHeight = EditorGUI.GetPropertyHeight(specificIndex);
                var rect = new Rect(x, y, width, expandedHeight);
                EditorGUI.PropertyField(rect, specificIndex, new GUIContent("Player Index"));
                y += expandedHeight + LineMargin;
            }

            return y;
        }

        private float DrawSubDeckField(float x, float y, float width, SerializedProperty subDeckIndex, GlobalInfoSO globalInfo)
        {
            if (globalInfo != null && globalInfo.DeckPerPlayer > 1 && globalInfo.PlayerDecks != null)
            {
                // Multiple decks per player — show dropdown with names
                var names = new string[globalInfo.DeckPerPlayer];
                for (int i = 0; i < globalInfo.DeckPerPlayer; i++)
                {
                    var deckName = i < globalInfo.PlayerDecks.Length && globalInfo.PlayerDecks[i] != null
                        ? globalInfo.PlayerDecks[i].Label
                        : $"Deck {i}";
                    names[i] = $"[{i}] {deckName}";
                }

                var rect = new Rect(x, y, width, EditorGUIUtility.singleLineHeight);
                subDeckIndex.intValue = EditorGUI.Popup(rect, "Player Deck", subDeckIndex.intValue, names);
            }
            else if (globalInfo != null && globalInfo.DeckPerPlayer <= 1)
            {
                // Single deck — show as disabled field
                var rect = new Rect(x, y, width, EditorGUIUtility.singleLineHeight);
                EditorGUI.BeginDisabledGroup(true);
                EditorGUI.IntField(rect, new GUIContent("Player Deck", "Only 1 deck per player in this config"), 0);
                EditorGUI.EndDisabledGroup();
                subDeckIndex.intValue = 0;
            }
            else
            {
                var rect = new Rect(x, y, width, EditorGUIUtility.singleLineHeight);
                EditorGUI.PropertyField(rect, subDeckIndex, new GUIContent("Sub-Deck Index"));
            }

            y += EditorGUIUtility.singleLineHeight + LineMargin;
            return y;
        }

        // ─── Height Calculation ─────────────────────────────────────

        private float GetIndexFieldHeight(SerializedProperty specificIndex, ActionActor actorType, GlobalInfoSO globalInfo)
        {
            bool hasContext = false;
            if (actorType == ActionActor.SystemTile) hasContext = globalInfo?.Tiles != null;
            else if (actorType == ActionActor.SystemDeck) hasContext = globalInfo?.SystemDecks != null;
            else if (actorType == ActionActor.SpecificPlayer) hasContext = globalInfo != null && globalInfo.MaxPlayerCount > 0;

            if (hasContext)
            {
                if (specificIndex.arraySize <= 1)
                {
                    float h = EditorGUIUtility.singleLineHeight + LineMargin;
                    // Check for out-of-range warning
                    if (specificIndex.arraySize > 0)
                    {
                        int val = specificIndex.GetArrayElementAtIndex(0).intValue;
                        int max = 0;
                        if (actorType == ActionActor.SystemTile) max = globalInfo.Tiles.Length;
                        else if (actorType == ActionActor.SystemDeck) max = globalInfo.SystemDecks.Length;
                        else if (actorType == ActionActor.SpecificPlayer) max = globalInfo.MaxPlayerCount;
                        if (val >= max) h += HelpBoxHeight + LineMargin;
                    }
                    return h;
                }
                // Header + N items + controls
                return (EditorGUIUtility.singleLineHeight + LineMargin) * (specificIndex.arraySize + 2);
            }

            // Fallback: raw array
            return EditorGUI.GetPropertyHeight(specificIndex) + LineMargin;
        }

        // ─── Helpers ────────────────────────────────────────────────

        private static bool NeedsSubDeckIndex(ActionActor type)
        {
            return type == ActionActor.NextPlayer || type == ActionActor.CurrentPlayer ||
                   type == ActionActor.LastPlayer || type == ActionActor.SpecificPlayer ||
                   type == ActionActor.AllPlayer;
        }

        /// <summary>
        /// Find GlobalInfoSO from DealEngine in scene, or from the FSM asset being edited.
        /// Cached with cooldown to avoid per-frame lookups.
        /// </summary>
        private static GlobalInfoSO FindGlobalInfo()
        {
            if (_cachedGlobalInfo != null) return _cachedGlobalInfo;
            if (EditorApplication.timeSinceStartup - _lastGlobalInfoLookupTime < LookupCooldown)
                return null;
            _lastGlobalInfoLookupTime = EditorApplication.timeSinceStartup;

            // Try scene DealEngine first
            var engine = Object.FindFirstObjectByType<DealEngine>();
            if (engine != null)
            {
                var field = engine.GetType().GetField("globalInfo",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (field != null)
                    _cachedGlobalInfo = field.GetValue(engine) as GlobalInfoSO;
                if (_cachedGlobalInfo != null) return _cachedGlobalInfo;
            }

            // Fallback: find any GlobalInfoSO in project
            var guids = AssetDatabase.FindAssets("t:GlobalInfoSO");
            if (guids.Length > 0)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[0]);
                _cachedGlobalInfo = AssetDatabase.LoadAssetAtPath<GlobalInfoSO>(path);
            }

            return _cachedGlobalInfo;
        }

        /// <summary>Call when scene changes or GlobalInfo might have changed.</summary>
        [InitializeOnLoadMethod]
        private static void ResetCache()
        {
            EditorApplication.playModeStateChanged += _ => _cachedGlobalInfo = null;
            Selection.selectionChanged += () => _cachedGlobalInfo = null;
        }
    }
}
#endif
