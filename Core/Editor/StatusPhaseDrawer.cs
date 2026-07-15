using System;
using Mustaverse.DEAL.Status;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools
{
    /// <summary>
    /// Renders a <c>[StatusPhase] string</c> field as a dropdown of <see cref="StatusPhases.BuiltIn"/>
    /// plus a "Custom…" escape that reveals a text field — preserving the curated picker UX the old
    /// StatusTriggerPhase enum had, while keeping the underlying value an open string so games can
    /// declare their own phases.
    /// </summary>
    [CustomPropertyDrawer(typeof(StatusPhaseAttribute))]
    public class StatusPhaseDrawer : PropertyDrawer
    {
        private const string CustomLabel = "Custom…";

        private static bool IsCustom(SerializedProperty property)
        {
            return property.propertyType == SerializedPropertyType.String
                   && Array.IndexOf(StatusPhases.BuiltIn, property.stringValue) < 0;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            var builtIn = StatusPhases.BuiltIn;
            var options = new string[builtIn.Length + 1];
            Array.Copy(builtIn, options, builtIn.Length);
            options[builtIn.Length] = CustomLabel;

            bool wasCustom = IsCustom(property);
            int selected = wasCustom ? builtIn.Length : Array.IndexOf(builtIn, property.stringValue);

            var line1 = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            int newSel = EditorGUI.Popup(line1, label.text, selected, options);
            if (newSel != selected)
            {
                if (newSel < builtIn.Length) property.stringValue = builtIn[newSel];
                else if (!wasCustom) property.stringValue = ""; // switched to Custom… → start blank
            }

            bool showCustom = newSel == builtIn.Length;
            if (showCustom)
            {
                var line2 = new Rect(position.x, position.y + EditorGUIUtility.singleLineHeight + 2,
                    position.width, EditorGUIUtility.singleLineHeight);
                property.stringValue = EditorGUI.TextField(line2, "Custom key", property.stringValue);
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return IsCustom(property)
                ? EditorGUIUtility.singleLineHeight * 2 + 2
                : EditorGUIUtility.singleLineHeight;
        }
    }
}
