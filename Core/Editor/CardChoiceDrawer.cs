using UnityEditor;
using UnityEngine;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Core.Editor
{
    [CustomPropertyDrawer(typeof(CardChoice))]
    public class CardChoiceDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var lineHeight = EditorGUIUtility.singleLineHeight;
            var vSpace = EditorGUIUtility.standardVerticalSpacing;
            float height = 0f;

            // Always shown properties
            height += lineHeight + vSpace; // rule
            height += lineHeight + vSpace; // isRevealedToPicker
            height += lineHeight + vSpace; // holdIfAutoSelected
            height += lineHeight + vSpace; // useDynamicCount

            var useDynamicCountProp = property.FindPropertyRelative("useDynamicCount");
            if (!useDynamicCountProp.boolValue)
            {
                height += lineHeight + vSpace; // count
            }
            else
            {
                // dynamicCountMode
                height += lineHeight + vSpace;
                var modeProp = property.FindPropertyRelative("dynamicCountMode");
                var mode = (DynamicCardCountMode)modeProp.enumValueIndex;
                switch (mode)
                {
                    case DynamicCardCountMode.FillToTarget:
                        height += lineHeight + vSpace; // targetDeckSize
                        break;
                    case DynamicCardCountMode.DrawUpToMaxAfter:
                        height += lineHeight + vSpace; // maxDeckSizeAfterDraw
                        height += lineHeight + vSpace; // requested draw count
                        break;
                }
                // useActorParamsReference
                height += lineHeight + vSpace;
                var useActorParamsReferenceProp = property.FindPropertyRelative("useActorParamsReference");
                if (useActorParamsReferenceProp.boolValue)
                {
                    var actorParamsProp = property.FindPropertyRelative("dynamicReferenceActorParams");
                    if (actorParamsProp != null)
                    {
                        // Let nested property drawer determine its own height
                        height += EditorGUI.GetPropertyHeight(actorParamsProp, includeChildren: true) + vSpace;
                    }
                }
            }
            return height;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var lineHeight = EditorGUIUtility.singleLineHeight;
            var vSpace = EditorGUIUtility.standardVerticalSpacing;
            Rect lineRect = new Rect(position.x, position.y, position.width, lineHeight);

            // rule
            EditorGUI.PropertyField(lineRect, property.FindPropertyRelative("rule"));
            lineRect.y += lineHeight + vSpace;
            // isRevealedToPicker
            EditorGUI.PropertyField(lineRect, property.FindPropertyRelative("isRevealedToPicker"));
            lineRect.y += lineHeight + vSpace;
            // holdIfAutoSelected
            EditorGUI.PropertyField(lineRect, property.FindPropertyRelative("holdIfAutoSelected"));
            lineRect.y += lineHeight + vSpace;
            // useDynamicCount
            var dynamicToggleProp = property.FindPropertyRelative("useDynamicCount");
            EditorGUI.PropertyField(lineRect, dynamicToggleProp, new GUIContent("Use Dynamic Count"));
            lineRect.y += lineHeight + vSpace;

            if (!dynamicToggleProp.boolValue)
            {
                EditorGUI.PropertyField(lineRect, property.FindPropertyRelative("count"));
                lineRect.y += lineHeight + vSpace;
            }
            else
            {
                var modeProp = property.FindPropertyRelative("dynamicCountMode");
                EditorGUI.PropertyField(lineRect, modeProp, new GUIContent("Dynamic Mode"));
                lineRect.y += lineHeight + vSpace;
                var mode = (DynamicCardCountMode)modeProp.enumValueIndex;
                switch (mode)
                {
                    case DynamicCardCountMode.FillToTarget:
                        EditorGUI.PropertyField(lineRect, property.FindPropertyRelative("targetDeckSize"), new GUIContent("Target Deck Size"));
                        lineRect.y += lineHeight + vSpace;
                        break;
                    case DynamicCardCountMode.DrawUpToMaxAfter:
                        EditorGUI.PropertyField(lineRect, property.FindPropertyRelative("maxDeckSizeAfterDraw"), new GUIContent("Max Deck Size After Draw"));
                        lineRect.y += lineHeight + vSpace;
                        EditorGUI.PropertyField(lineRect, property.FindPropertyRelative("count"), new GUIContent("Requested Draw Count"));
                        lineRect.y += lineHeight + vSpace;
                        break;
                }
                var useActorParamsProp = property.FindPropertyRelative("useActorParamsReference");
                EditorGUI.PropertyField(lineRect, useActorParamsProp, new GUIContent("Use Actor Params Reference"));
                lineRect.y += lineHeight + vSpace;
                if (useActorParamsProp.boolValue)
                {
                    var actorParamsProp = property.FindPropertyRelative("dynamicReferenceActorParams");
                    if (actorParamsProp != null)
                    {
                        // Draw nested property via its own drawer (respect custom drawer if any)
                        float nestedHeight = EditorGUI.GetPropertyHeight(actorParamsProp, includeChildren: true);
                        Rect nestedRect = new Rect(lineRect.x, lineRect.y, lineRect.width, nestedHeight);
                        EditorGUI.PropertyField(nestedRect, actorParamsProp, new GUIContent("Actor Params"), includeChildren: true);
                        lineRect.y += nestedHeight + vSpace;
                    }
                }
            }
            EditorGUI.EndProperty();
        }
    }
}
