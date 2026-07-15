using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.Editor
{
    /// <summary>
    /// Custom property drawer for DealLogConfig to provide a better editor experience
    /// with toggle buttons for each log category.
    /// </summary>
    [CustomPropertyDrawer(typeof(DealLogConfig))]
    public class DealLogConfigDrawer : PropertyDrawer
    {
        private bool _foldout = true;
        private bool _categoriesFoldout = true;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!_foldout) return EditorGUIUtility.singleLineHeight;
            
            float height = EditorGUIUtility.singleLineHeight * 5; // Header + 4 basic properties
            if (_categoriesFoldout)
            {
                // Count the number of categories (excluding None and All)
                height += EditorGUIUtility.singleLineHeight * 17; // Categories header + 15 categories + All toggle
            }
            else
            {
                height += EditorGUIUtility.singleLineHeight;
            }
            return height + 10; // Extra padding
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var enabledCategoriesProp = property.FindPropertyRelative("enabledCategories");
            var showTimestampProp = property.FindPropertyRelative("showTimestamp");
            var enableWarningsProp = property.FindPropertyRelative("enableWarnings");
            var enableErrorsProp = property.FindPropertyRelative("enableErrors");

            float lineHeight = EditorGUIUtility.singleLineHeight;
            float y = position.y;

            // Foldout header
            _foldout = EditorGUI.Foldout(new Rect(position.x, y, position.width, lineHeight), _foldout, label, true);
            y += lineHeight + 2;

            if (_foldout)
            {
                EditorGUI.indentLevel++;

                // Basic properties
                EditorGUI.PropertyField(new Rect(position.x, y, position.width, lineHeight), showTimestampProp);
                y += lineHeight + 2;

                EditorGUI.PropertyField(new Rect(position.x, y, position.width, lineHeight), enableWarningsProp);
                y += lineHeight + 2;

                EditorGUI.PropertyField(new Rect(position.x, y, position.width, lineHeight), enableErrorsProp);
                y += lineHeight + 2;

                // Categories foldout
                _categoriesFoldout = EditorGUI.Foldout(new Rect(position.x, y, position.width, lineHeight), _categoriesFoldout, "Log Categories", true);
                y += lineHeight + 2;

                if (_categoriesFoldout)
                {
                    EditorGUI.indentLevel++;
                    
                    var currentValue = (LogCategory)enabledCategoriesProp.intValue;

                    // All toggle
                    bool allEnabled = currentValue == LogCategory.All;
                    bool newAllEnabled = EditorGUI.ToggleLeft(new Rect(position.x, y, position.width, lineHeight), "Enable All", allEnabled, EditorStyles.boldLabel);
                    y += lineHeight + 2;

                    if (newAllEnabled != allEnabled)
                    {
                        enabledCategoriesProp.intValue = newAllEnabled ? (int)LogCategory.All : (int)LogCategory.None;
                    }
                    else
                    {
                        // Individual category toggles
                        var categories = new[]
                        {
                            (LogCategory.UI, "UI - Dialogs, views, buttons"),
                            (LogCategory.FSM, "FSM - State machine transitions"),
                            (LogCategory.Card, "Card - Card operations"),
                            (LogCategory.Deck, "Deck - Deck operations"),
                            (LogCategory.Avatar, "Avatar - Player operations"),
                            (LogCategory.Event, "Event - Event system"),
                            (LogCategory.Animation, "Animation - Feedbacks, animations"),
                            (LogCategory.Network, "Network - Multiplayer"),
                            (LogCategory.Serialization, "Serialization - JSON, save/load"),
                            (LogCategory.GameLogic, "GameLogic - Rules, scoring"),
                            (LogCategory.Input, "Input - Input handling"),
                            (LogCategory.Audio, "Audio - Sound effects"),
                            (LogCategory.Localization, "Localization - Text, i18n"),
                            (LogCategory.Tutorial, "Tutorial - Tutorial system"),
                            (LogCategory.Performance, "Performance - Profiling"),
                        };

                        foreach (var (cat, displayName) in categories)
                        {
                            bool isEnabled = (currentValue & cat) != 0;
                            bool newEnabled = EditorGUI.ToggleLeft(new Rect(position.x, y, position.width, lineHeight), displayName, isEnabled);
                            y += lineHeight;

                            if (newEnabled != isEnabled)
                            {
                                if (newEnabled)
                                    enabledCategoriesProp.intValue |= (int)cat;
                                else
                                    enabledCategoriesProp.intValue &= ~(int)cat;
                            }
                        }
                    }

                    EditorGUI.indentLevel--;
                }

                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }
    }
}
