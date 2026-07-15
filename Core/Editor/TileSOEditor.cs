#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Mustaverse.DEAL.Core.Editor
{
    /// <summary>
    /// Custom Inspector for <see cref="TileSO"/>.
    /// Shows only the relevant card-pool section for the selected <see cref="TilePoolMode"/>.
    /// The weighted pool is drawn with a <see cref="ReorderableList"/> so designers can insert,
    /// delete (including middle elements) and reorder entries. Each entry renders on a single
    /// horizontal line, weights ≤ 0 are clamped to 1, null card references surface a validation
    /// error, and a read-only Total Weight is shown.
    /// </summary>
    [CustomEditor(typeof(TileSO))]
    public class TileSOEditor : UnityEditor.Editor
    {
        private const float WeightWidth = 60f;
        private const float Spacing = 4f;

        private ReorderableList _weightedList;

        private void OnEnable()
        {
            var listProp = serializedObject.FindProperty("WeightedCardPool");

            _weightedList = new ReorderableList(serializedObject, listProp,
                draggable: true, displayHeader: true, displayAddButton: true, displayRemoveButton: true);

            _weightedList.drawHeaderCallback = rect =>
            {
                EditorGUI.LabelField(rect, $"Weighted Card Pool ({listProp.arraySize})");
            };

            _weightedList.elementHeightCallback = index =>
            {
                // One line for the row; an extra line when the card reference is null (error box).
                float h = EditorGUIUtility.singleLineHeight + 4f;
                var element = listProp.GetArrayElementAtIndex(index);
                if (element.FindPropertyRelative("card").objectReferenceValue == null)
                    h += EditorGUIUtility.singleLineHeight + 4f;
                return h;
            };

            _weightedList.drawElementCallback = (rect, index, isActive, isFocused) =>
            {
                var element = listProp.GetArrayElementAtIndex(index);
                var cardProp = element.FindPropertyRelative("card");
                var weightProp = element.FindPropertyRelative("weight");

                // Clamp zero/negative weight to 1 in the editor (req 3.6).
                if (weightProp.intValue <= 0)
                    weightProp.intValue = 1;

                float y = rect.y + 2f;
                float rowH = EditorGUIUtility.singleLineHeight;

                // Single horizontal line: [CardSO ref] [weight] (req 6.4).
                Rect cardRect = new Rect(rect.x, y, rect.width - WeightWidth - Spacing, rowH);
                Rect weightRect = new Rect(cardRect.xMax + Spacing, y, WeightWidth, rowH);

                EditorGUI.PropertyField(cardRect, cardProp, GUIContent.none);
                EditorGUI.PropertyField(weightRect, weightProp, GUIContent.none);

                // Null card reference validation (req 3.7).
                if (cardProp.objectReferenceValue == null)
                {
                    Rect helpRect = new Rect(rect.x, y + rowH + 2f, rect.width, rowH);
                    EditorGUI.HelpBox(helpRect, $"Entry [{index}]: Card reference is null.", MessageType.Error);
                }
            };

            // New entries default to weight 1 instead of 0 (avoids an immediate invalid state).
            _weightedList.onAddCallback = list =>
            {
                int insertAt = list.serializedProperty.arraySize;
                list.serializedProperty.arraySize++;
                list.index = insertAt;
                var newElement = list.serializedProperty.GetArrayElementAtIndex(insertAt);
                newElement.FindPropertyRelative("card").objectReferenceValue = null;
                newElement.FindPropertyRelative("weight").intValue = 1;
            };
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // Standard fields.
            EditorGUILayout.PropertyField(serializedObject.FindProperty("displayName"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("Index"));

            // Pool mode selector.
            var poolModeProp = serializedObject.FindProperty("Pool_Mode");
            EditorGUILayout.PropertyField(poolModeProp, new GUIContent("Pool Mode"));

            var mode = (TilePoolMode)poolModeProp.enumValueIndex;

            if (mode == TilePoolMode.FlatList)
            {
                // FlatList: show CardPool, hide WeightedCardPool entirely (req 6.1).
                EditorGUILayout.PropertyField(serializedObject.FindProperty("CardPool"), true);
            }
            else
            {
                // Weighted: show WeightedCardPool, hide CardPool entirely (req 6.2).
                DrawWeightedCardPool();
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawWeightedCardPool()
        {
            EditorGUILayout.Space();
            _weightedList.DoLayoutList();

            // Read-only Total Weight summary over valid entries only (req 6.3).
            var listProp = serializedObject.FindProperty("WeightedCardPool");
            int totalWeight = 0;
            bool hasErrors = false;

            for (int i = 0; i < listProp.arraySize; i++)
            {
                var entry = listProp.GetArrayElementAtIndex(i);
                bool cardIsNull = entry.FindPropertyRelative("card").objectReferenceValue == null;
                int weight = entry.FindPropertyRelative("weight").intValue;

                if (cardIsNull) hasErrors = true;
                else if (weight > 0) totalWeight += weight;
            }

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.IntField("Total Weight", totalWeight);
            EditorGUI.EndDisabledGroup();

            if (hasErrors)
            {
                EditorGUILayout.HelpBox(
                    "Some entries have validation errors. Fix before entering play mode.",
                    MessageType.Warning);
            }
        }
    }
}
#endif
