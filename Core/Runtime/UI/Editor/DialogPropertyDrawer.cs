# if UNITY_EDITOR
using Mustaverse.DEAL.Dialog;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mustaverse.DEAL.UI.Editor
{
    [CustomPropertyDrawer(typeof(DialogPropertyArray), true)]
    public class DialogPropertyArrayDrawer : PropertyDrawer
    {
        private const float LineMargin = 2;
        private ReorderableList _list;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var props = property.FindPropertyRelative("props");
            var height = EditorGUIUtility.singleLineHeight * 10 + LineMargin * 2;
            for (var i = 0; i < props.arraySize; i++)
            {
                if (props.GetArrayElementAtIndex(i).FindPropertyRelative("propertyType").enumValueIndex == (int) GlobalEnum.PropertyType.ActorArgs)
                {
                    height += (EditorGUIUtility.singleLineHeight + LineMargin) * 4;
                }
                else if (props.GetArrayElementAtIndex(i).FindPropertyRelative("propertyType").enumValueIndex == (int) GlobalEnum.PropertyType.Void)
                {
                    height += (EditorGUIUtility.singleLineHeight + LineMargin) * 1;
                }
                else
                {
                    height += (EditorGUIUtility.singleLineHeight + LineMargin) * 3;
                }
            }

            return height;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var props = property.FindPropertyRelative("props");
            var propertyRect = new Rect(position.x, position.y + LineMargin, position.width,
                EditorGUIUtility.singleLineHeight);
            // Only enable this when you found sub assets that are left behind
            // if (GUI.Button(propertyRect, "Clear All"))
            // {
            //     Debug.Log("Clear All");
            //     var path = AssetDatabase.GetAssetPath(property.serializedObject.targetObject);
            //     Object[] assets = AssetDatabase.LoadAllAssetRepresentationsAtPath(path);
            //     for (int i = 0; i < assets.Length; i++)
            //     {
            //         if (true)
            //         {
            //             // Debug.Log("Destroying " + assets[i].name);
            //             Object.DestroyImmediate(assets[i], true);
            //         }
            //     }
            // }

            propertyRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
            _list = new ReorderableList(property.serializedObject, props, true, true, true, true);
            _list.drawHeaderCallback = rect => { EditorGUI.LabelField(rect, label); };
            _list.drawElementCallback = ElementCallback;
            _list.elementHeightCallback = index =>
            {
                var element = _list.serializedProperty.GetArrayElementAtIndex(index);
                var propertyType = element.FindPropertyRelative("propertyType");
                var height = EditorGUIUtility.singleLineHeight + LineMargin * 2;
                var convertedType = (GlobalEnum.PropertyType)propertyType.enumValueIndex;
                switch (convertedType)
                {
                    case GlobalEnum.PropertyType.Void:
                        break;
                    case GlobalEnum.PropertyType.ActorArgs:
                        height += (EditorGUIUtility.singleLineHeight + LineMargin) * 3;
                        break;
                    case GlobalEnum.PropertyType.Int:
                    case GlobalEnum.PropertyType.Float:
                    case GlobalEnum.PropertyType.String:
                    default:
                        height += (EditorGUIUtility.singleLineHeight + LineMargin) * 2;
                        break;
                }

                return height;
            };
            _list.onAddCallback = list =>
            {
                DealLogger.Log(LogCategory.UI, "onAddCallback");
                props.arraySize++;
                var propType = props.GetArrayElementAtIndex(props.arraySize - 1).FindPropertyRelative("propertyType");
                var prop = props.GetArrayElementAtIndex(props.arraySize - 1).FindPropertyRelative("property");
                if (prop != null)
                {
                    propType.enumValueIndex = 0;
                    prop.objectReferenceValue = null;
                }
            };
            _list.onRemoveCallback = list =>
            {
                var prop = props.GetArrayElementAtIndex(list.index).FindPropertyRelative("property");
                if (prop.objectReferenceValue != null)
                {
                    AssetDatabase.RemoveObjectFromAsset(prop.objectReferenceValue);
                    AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(property.serializedObject.targetObject));
                }

                props.DeleteArrayElementAtIndex(list.index);
            };

            _list.DoList(propertyRect);
            property.serializedObject.ApplyModifiedProperties();
            EditorGUI.EndProperty();
        }

        private void ElementCallback(Rect rect, int index, bool isActive, bool isFocused)
        {
            var element = _list.serializedProperty.GetArrayElementAtIndex(index);
            var propertyType = element.FindPropertyRelative("propertyType");
            var prop = element.FindPropertyRelative("property");
            var elementRect = new Rect(rect.x, rect.y + LineMargin, rect.width, EditorGUIUtility.singleLineHeight);
            EditorGUI.PropertyField(elementRect, propertyType, GUIContent.none);
            elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
            var convertedType = (GlobalEnum.PropertyType)propertyType.enumValueIndex;
            switch (convertedType)
            {
                case GlobalEnum.PropertyType.Void:
                    if (prop.objectReferenceValue != null)
                    {
                        AssetDatabase.RemoveObjectFromAsset(prop.objectReferenceValue);
                    }
                    break;
                case GlobalEnum.PropertyType.Int:
                    var propInt = prop.objectReferenceValue as DialogPropertyItemInt ?? CreateAndAddAsset<DialogPropertyItemInt>(element, index, "Int");
                    propInt.name = EditorGUI.TextField(elementRect, "name", propInt.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    propInt.value = EditorGUI.IntField(elementRect, "int", propInt.value);
                    prop.objectReferenceValue = propInt;
                    break;
                case GlobalEnum.PropertyType.Float:
                    var propFloat = prop.objectReferenceValue as DialogPropertyItemFloat ?? CreateAndAddAsset<DialogPropertyItemFloat>(element, index, "Float");
                    propFloat.name = EditorGUI.TextField(elementRect, "name", propFloat.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    propFloat.value = EditorGUI.FloatField(elementRect, "float", propFloat.value);
                    prop.objectReferenceValue = propFloat;
                    break;
                case GlobalEnum.PropertyType.String:
                    var propString = prop.objectReferenceValue as DialogPropertyItemString ?? CreateAndAddAsset<DialogPropertyItemString>(element, index, "String");
                    propString.name = EditorGUI.TextField(elementRect, "name", propString.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    propString.value = EditorGUI.TextField(elementRect, "string", propString.value);
                    prop.objectReferenceValue = propString;
                    break;
                case GlobalEnum.PropertyType.Bool:
                    var propBool = prop.objectReferenceValue as DialogPropertyItemBool ?? CreateAndAddAsset<DialogPropertyItemBool>(element, index, "Bool");
                    propBool.name = EditorGUI.TextField(elementRect, "name", propBool.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    propBool.value = EditorGUI.Toggle(elementRect, "bool", propBool.value);
                    prop.objectReferenceValue = propBool;
                    break;
                case GlobalEnum.PropertyType.Vector2:
                    var propVector2 = prop.objectReferenceValue as DialogPropertyItemVector2 ?? CreateAndAddAsset<DialogPropertyItemVector2>(element, index, "Vector2");
                    propVector2.name = EditorGUI.TextField(elementRect, "name", propVector2.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    propVector2.value = EditorGUI.Vector2Field(elementRect, "Vector2", propVector2.value);
                    prop.objectReferenceValue = propVector2;
                    break;
                case GlobalEnum.PropertyType.Vector3:
                    var propVector3 = prop.objectReferenceValue as DialogPropertyItemVector3 ?? CreateAndAddAsset<DialogPropertyItemVector3>(element, index, "Vector3");
                    propVector3.name = EditorGUI.TextField(elementRect, "name", propVector3.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    propVector3.value = EditorGUI.Vector3Field(elementRect, "Vector3", propVector3.value);
                    prop.objectReferenceValue = propVector3;
                    break;
                case GlobalEnum.PropertyType.Vector4:
                    var propVector4 = prop.objectReferenceValue as DialogPropertyItemVector4 ?? CreateAndAddAsset<DialogPropertyItemVector4>(element, index, "Vector4");
                    propVector4.name = EditorGUI.TextField(elementRect, "name", propVector4.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    propVector4.value = EditorGUI.Vector4Field(elementRect, "Vector4", propVector4.value);
                    prop.objectReferenceValue = propVector4;
                    break;
                case GlobalEnum.PropertyType.Color:
                    var propColor = prop.objectReferenceValue as DialogPropertyItemColor ?? CreateAndAddAsset<DialogPropertyItemColor>(element, index, "Color");
                    propColor.name = EditorGUI.TextField(elementRect, "name", propColor.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    propColor.value = EditorGUI.ColorField(elementRect, "Color", propColor.value);
                    prop.objectReferenceValue = propColor;
                    break;
                case GlobalEnum.PropertyType.Object:
                    var propObject = prop.objectReferenceValue as DialogPropertyItemObject ?? CreateAndAddAsset<DialogPropertyItemObject>(element, index, "Object");
                    propObject.name = EditorGUI.TextField(elementRect, "name", propObject.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    propObject.value = EditorGUI.ObjectField(elementRect, "Object", propObject.value, typeof(Object), true);
                    prop.objectReferenceValue = propObject;
                    break;
                case GlobalEnum.PropertyType.ActorArgs:
                    var propActorArgs = prop.objectReferenceValue as DialogPropertyItemActorArgs ?? CreateAndAddAsset<DialogPropertyItemActorArgs>(element, index, "ActorArgs");
                    propActorArgs.name = EditorGUI.TextField(elementRect, "name", propActorArgs.name);
                    elementRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    var actorArgsRect = new Rect(elementRect.x, elementRect.y, elementRect.width, EditorGUIUtility.singleLineHeight);
                    var actorArgs = propActorArgs.value ?? new ActorArgs();
                    actorArgs.actor = (ActionActor) EditorGUI.EnumPopup(actorArgsRect, "Actor", actorArgs.actor);
                    actorArgsRect.y += EditorGUIUtility.singleLineHeight + LineMargin;
                    actorArgs.actorParams = EditorGUI.IntField(actorArgsRect, "Actor Params", actorArgs.actorParams);
                    propActorArgs.value = actorArgs;
                    prop.objectReferenceValue = propActorArgs;
                    break;
                default:
                    break;
            }
            // Apply changes
            element.serializedObject.ApplyModifiedProperties();
            // mark the object as dirty
            EditorUtility.SetDirty(element.serializedObject.targetObject);
        }
        
        // Helper method to create and add asset
        private static T CreateAndAddAsset<T>(SerializedProperty element, int index, string typeName) where T : ScriptableObject
        {
            var prop = element.FindPropertyRelative("property");
            if (prop.objectReferenceValue != null)
            {
                AssetDatabase.RemoveObjectFromAsset(prop.objectReferenceValue);
            }
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = $"{typeName}_{element.serializedObject.targetObject.name}_{index}";
            AssetDatabase.AddObjectToAsset(asset, element.serializedObject.targetObject);
            AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(asset));
            return asset;
        }
    }
}
#endif