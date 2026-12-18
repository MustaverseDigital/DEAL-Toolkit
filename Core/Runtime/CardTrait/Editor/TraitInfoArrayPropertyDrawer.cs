#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mustaverse.DEAL.CardTrait.Editor
{
    [CustomPropertyDrawer(typeof(TraitInfoArray))]
    public class TraitInfoArrayPropertyDrawer : PropertyDrawer
    {
        private ReorderableList _list;
        private int selectedTypeIndex = 0;
        private int addMode = 0; // 0: New, 1: Reference
        private ScriptableObject sharedTraitToAdd = null;
        private static Type[] traitTypes;
        private static string[] traitTypeNames;
        private static readonly string[] addModeOptions = { "New (Instance)", "Reference (Shared)" };

        // Per-element state
        private readonly Dictionary<int, bool> _expandedStates = new();
        private readonly Dictionary<int, bool> _editEnabled = new(); // for shared: user unlocked editing
        private readonly Dictionary<int, UnityEditor.Editor> _inlineEditors = new();

        // Badge styles
        private static GUIStyle _instanceBadgeStyle;
        private static GUIStyle _sharedBadgeStyle;

        static TraitInfoArrayPropertyDrawer()
        {
            traitTypes = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => a.GetTypes())
                .Where(t => t.IsSubclassOf(typeof(TraitInfo)) && !t.IsAbstract)
                .ToArray();
            traitTypeNames = traitTypes.Select(t => t.Name).ToArray();
        }

        private static void EnsureStyles()
        {
            if (_instanceBadgeStyle != null) return;
            _instanceBadgeStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 9,
                normal = { textColor = new Color(0.5f, 0.85f, 1f) }
            };
            _sharedBadgeStyle = new GUIStyle(_instanceBadgeStyle)
            {
                normal = { textColor = new Color(1f, 0.75f, 0.3f) }
            };
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EnsureStyles();
            var props = property.FindPropertyRelative("props");
            var ownerObject = property.serializedObject.targetObject;
            var ownerPath = AssetDatabase.GetAssetPath(ownerObject);

            if (_list == null || _list.serializedProperty != props)
            {
                _list = new ReorderableList(property.serializedObject, props, true, true, false, false);
                _list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, label);
                _list.elementHeightCallback = index => GetElementHeight(props, index);
                _list.drawElementCallback = (rect, index, isActive, isFocused) =>
                {
                    DrawTraitEntry(rect, props, index, ownerObject, ownerPath, property);
                };
            }

            _list.DoList(new Rect(position.x, position.y, position.width, _list.GetHeight()));
            DrawAddControls(position, property, props);
        }

        // ─── Element Height ─────────────────────────────────────────

        private float GetElementHeight(SerializedProperty props, int index)
        {
            float h = EditorGUIUtility.singleLineHeight + 4; // header row

            _expandedStates.TryGetValue(index, out var expanded);
            if (!expanded) return h;

            var element = props.GetArrayElementAtIndex(index);
            var traitObj = element.FindPropertyRelative("traitInfo").objectReferenceValue;
            if (traitObj == null) return h;

            // Get or create editor to measure its height
            var editor = GetOrCreateEditor(index, traitObj);
            if (editor != null)
            {
                // Inline editor content + padding + "Enable Edit" button for shared
                h += 4; // top padding
                bool isShared = !AssetDatabase.IsSubAsset(traitObj);
                if (isShared)
                    h += EditorGUIUtility.singleLineHeight + 2; // enable edit toggle

                // Estimate editor height — use a reasonable default
                // The actual rendering handles scrolling if needed
                h += GetEditorHeight(editor);
                h += 8; // bottom padding
            }

            return h;
        }

        private float GetEditorHeight(UnityEditor.Editor editor)
        {
            // SerializedObject-based height estimation
            var so = editor.serializedObject;
            so.Update();
            var prop = so.GetIterator();
            float total = 0;
            if (prop.NextVisible(true))
            {
                do
                {
                    if (prop.name == "m_Script") continue;
                    total += EditorGUI.GetPropertyHeight(prop, true) + 2;
                } while (prop.NextVisible(false));
            }
            return Mathf.Max(total, EditorGUIUtility.singleLineHeight * 3);
        }

        // ─── Per-Trait Entry ────────────────────────────────────────

        private void DrawTraitEntry(Rect rect, SerializedProperty props, int index,
            Object ownerObject, string ownerPath, SerializedProperty property)
        {
            var element = props.GetArrayElementAtIndex(index);
            var nameProp = element.FindPropertyRelative("name");
            var traitInfoProp = element.FindPropertyRelative("traitInfo");
            var traitObj = traitInfoProp.objectReferenceValue;
            var pathProp = element.FindPropertyRelative("resourcePath");
            bool isDeferred = traitObj == null && pathProp != null && !string.IsNullOrEmpty(pathProp.stringValue);

            bool isInstance = traitObj != null && AssetDatabase.IsSubAsset(traitObj);
            bool isShared = traitObj != null && !isInstance;

            float h = EditorGUIUtility.singleLineHeight;
            float y = rect.y + 1;

            // ─── Header Row ─────────────────────────────────────────
            float badgeW = 58f;
            float btnW = 48f;
            float totalBtnW = btnW * 2 + 6; // Unique/Share + Remove
            float foldoutW = 14f;
            float nameW = (rect.width - badgeW - foldoutW - totalBtnW - 12) * 0.45f;
            float traitW = rect.width - badgeW - foldoutW - nameW - totalBtnW - 12;

            float x = rect.x;

            // Foldout arrow
            _expandedStates.TryGetValue(index, out var expanded);
            if (traitObj != null)
            {
                expanded = EditorGUI.Foldout(new Rect(x, y, foldoutW, h), expanded, GUIContent.none, true);
                _expandedStates[index] = expanded;
            }
            x += foldoutW;

            // Badge
            if (isDeferred)
                EditorGUI.LabelField(new Rect(x, y, badgeW, h),
                    new GUIContent("Lazy", "延遲載入:只存 Resources 路徑,用到時才載。\n" + pathProp.stringValue), _sharedBadgeStyle);
            else if (traitObj == null)
                EditorGUI.LabelField(new Rect(x, y, badgeW, h), "None", EditorStyles.miniLabel);
            else if (isInstance)
                EditorGUI.LabelField(new Rect(x, y, badgeW, h), "Instance", _instanceBadgeStyle);
            else
                EditorGUI.LabelField(new Rect(x, y, badgeW, h), "Shared", _sharedBadgeStyle);
            x += badgeW + 2;

            // Name field
            EditorGUI.PropertyField(new Rect(x, y, nameW, h), nameProp, GUIContent.none);
            x += nameW + 2;

            // TraitInfo reference field
            if (isDeferred)
            {
                // 顯示路徑指向的資產;換成另一個 Resources 底下的資產時維持延遲載入,
                // 換成 Resources 以外的資產時改回直接引用。
                var shown = TraitInfoLoader.Current.Load(pathProp.stringValue);
                EditorGUI.BeginChangeCheck();
                var picked = EditorGUI.ObjectField(new Rect(x, y, traitW, h), shown, typeof(TraitInfo), false) as TraitInfo;
                if (EditorGUI.EndChangeCheck())
                {
                    if (picked == null) pathProp.stringValue = "";
                    else if (TryGetResourcesPath(picked, out var newPath)) pathProp.stringValue = newPath;
                    else
                    {
                        traitInfoProp.objectReferenceValue = picked;
                        pathProp.stringValue = "";
                    }
                }
            }
            else if (isInstance)
            {
                EditorGUI.BeginDisabledGroup(true);
                EditorGUI.PropertyField(new Rect(x, y, traitW, h), traitInfoProp, GUIContent.none);
                EditorGUI.EndDisabledGroup();
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                EditorGUI.PropertyField(new Rect(x, y, traitW, h), traitInfoProp, GUIContent.none);
                if (EditorGUI.EndChangeCheck() && traitInfoProp.objectReferenceValue != null)
                    nameProp.stringValue = traitInfoProp.objectReferenceValue.name;
            }
            x += traitW + 2;

            // Make Unique / Make Shared button
            if (traitObj != null)
            {
                if (isShared)
                {
                    if (GUI.Button(new Rect(x, y, btnW, h), "Unique"))
                    {
                        var clone = Object.Instantiate(traitObj);
                        clone.name = $"{traitObj.GetType().Name}_{index}";
                        AssetDatabase.AddObjectToAsset(clone, ownerObject);
                        AssetDatabase.ImportAsset(ownerPath);
                        traitInfoProp.objectReferenceValue = clone;
                        property.serializedObject.ApplyModifiedProperties();
                        ClearEditor(index);
                    }
                }
                else if (isInstance)
                {
                    if (GUI.Button(new Rect(x, y, btnW, h), "Share"))
                    {
                        var savePath = EditorUtility.SaveFilePanelInProject(
                            "Save Trait As Shared Asset", traitObj.name, "asset",
                            "Choose where to save this trait as a shared asset.",
                            string.IsNullOrEmpty(ownerPath) ? "Assets" : System.IO.Path.GetDirectoryName(ownerPath).Replace('\\', '/'));
                        if (!string.IsNullOrEmpty(savePath))
                        {
                            var clone = Object.Instantiate(traitObj);
                            clone.name = System.IO.Path.GetFileNameWithoutExtension(savePath);
                            AssetDatabase.CreateAsset(clone, savePath);
                            AssetDatabase.RemoveObjectFromAsset(traitObj);
                            AssetDatabase.ImportAsset(ownerPath);
                            traitInfoProp.objectReferenceValue = clone;
                            nameProp.stringValue = clone.name;
                            property.serializedObject.ApplyModifiedProperties();
                            ClearEditor(index);
                        }
                    }
                }
            }
            else
            {
                GUI.enabled = false;
                GUI.Button(new Rect(x, y, btnW, h), "-");
                GUI.enabled = true;
            }
            x += btnW + 2;

            // Remove button
            if (GUI.Button(new Rect(x, y, btnW, h), "Remove"))
            {
                if (traitObj != null && isInstance)
                {
                    if (!EditorUtility.DisplayDialog("Remove Instance Trait",
                        $"This will permanently delete the embedded trait '{traitObj.name}'. Continue?",
                        "Delete", "Cancel"))
                        return;
                    AssetDatabase.RemoveObjectFromAsset(traitObj);
                    AssetDatabase.ImportAsset(ownerPath);
                }
                ClearEditor(index);
                props.DeleteArrayElementAtIndex(index);
                return;
            }

            // ─── Inline Preview/Editor (expanded) ───────────────────
            if (!expanded || traitObj == null) return;

            y += h + 4;
            float inlineX = rect.x + 20;
            float inlineW = rect.width - 24;

            var editor = GetOrCreateEditor(index, traitObj);
            if (editor == null) return;

            // For shared traits: read-only by default, with unlock toggle
            if (isShared)
            {
                _editEnabled.TryGetValue(index, out var editUnlocked);

                var toggleRect = new Rect(inlineX, y, inlineW, EditorGUIUtility.singleLineHeight);
                var newToggle = EditorGUI.ToggleLeft(toggleRect,
                    editUnlocked ? "Editing shared trait (affects all cards)" : "Read-only — click to enable editing",
                    editUnlocked);

                if (newToggle && !editUnlocked)
                {
                    // Show warning when enabling
                    newToggle = EditorUtility.DisplayDialog("Edit Shared Trait",
                        $"'{traitObj.name}' is shared — changes will affect ALL cards using it.\n\nEnable editing?",
                        "Enable", "Cancel");
                }
                _editEnabled[index] = newToggle;
                y += EditorGUIUtility.singleLineHeight + 2;

                // Draw editor (disabled if not unlocked)
                EditorGUI.BeginDisabledGroup(!newToggle);
                DrawInlineEditor(editor, new Rect(inlineX, y, inlineW, 0));
                EditorGUI.EndDisabledGroup();
            }
            else
            {
                // Instance: always editable
                DrawInlineEditor(editor, new Rect(inlineX, y, inlineW, 0));
            }
        }

        /// <summary>資產在 Resources 資料夾底下時,回傳 <c>Resources.Load</c> 用的路徑(不含副檔名)。</summary>
        public static bool TryGetResourcesPath(Object asset, out string resourcesPath)
        {
            resourcesPath = null;
            var path = asset != null ? AssetDatabase.GetAssetPath(asset) : null;
            if (string.IsNullOrEmpty(path)) return false;
            const string marker = "/Resources/";
            int i = path.LastIndexOf(marker, StringComparison.Ordinal);
            if (i < 0) return false;
            var rest = path.Substring(i + marker.Length);
            resourcesPath = System.IO.Path.ChangeExtension(rest, null).Replace('\\', '/');
            return !string.IsNullOrEmpty(resourcesPath);
        }

        private void DrawInlineEditor(UnityEditor.Editor editor, Rect startRect)
        {
            // Draw each property manually for better layout control
            var so = editor.serializedObject;
            so.Update();

            EditorGUI.BeginChangeCheck();
            var prop = so.GetIterator();
            float y = startRect.y;
            if (prop.NextVisible(true))
            {
                do
                {
                    if (prop.name == "m_Script") continue;
                    float propH = EditorGUI.GetPropertyHeight(prop, true);
                    EditorGUI.PropertyField(
                        new Rect(startRect.x, y, startRect.width, propH),
                        prop, true);
                    y += propH + 2;
                } while (prop.NextVisible(false));
            }

            if (EditorGUI.EndChangeCheck())
            {
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(editor.target);
            }
        }

        // ─── Editor Cache ───────────────────────────────────────────

        private UnityEditor.Editor GetOrCreateEditor(int index, Object target)
        {
            if (_inlineEditors.TryGetValue(index, out var existing) && existing != null && existing.target == target)
                return existing;

            if (existing != null) Object.DestroyImmediate(existing);
            var editor = UnityEditor.Editor.CreateEditor(target);
            _inlineEditors[index] = editor;
            return editor;
        }

        private void ClearEditor(int index)
        {
            if (_inlineEditors.TryGetValue(index, out var editor))
            {
                if (editor != null) Object.DestroyImmediate(editor);
                _inlineEditors.Remove(index);
            }
            _expandedStates.Remove(index);
            _editEnabled.Remove(index);
        }

        // ─── Add Controls ───────────────────────────────────────────

        private void DrawAddControls(Rect position, SerializedProperty property, SerializedProperty props)
        {
            var y = position.y + _list.GetHeight() - EditorGUIUtility.singleLineHeight;

            addMode = EditorGUI.Popup(
                new Rect(position.x, y, 120, EditorGUIUtility.singleLineHeight),
                addMode, addModeOptions);

            if (addMode == 0)
            {
                selectedTypeIndex = EditorGUI.Popup(
                    new Rect(position.x + 125, y, position.width - 185, EditorGUIUtility.singleLineHeight),
                    selectedTypeIndex, traitTypeNames);

                if (GUI.Button(new Rect(position.x + position.width - 55, y, 55, EditorGUIUtility.singleLineHeight), "Add"))
                {
                    var type = traitTypes[selectedTypeIndex];
                    foreach (var target in property.serializedObject.targetObjects)
                    {
                        var so = new SerializedObject(target);
                        var propsProp = so.FindProperty(property.propertyPath + ".props");
                        so.Update();

                        var newTrait = ScriptableObject.CreateInstance(type);
                        newTrait.name = $"{type.Name}_{propsProp.arraySize}";
                        AssetDatabase.AddObjectToAsset(newTrait, target as Object);
                        AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(target as Object));

                        propsProp.arraySize++;
                        var entry = propsProp.GetArrayElementAtIndex(propsProp.arraySize - 1);
                        entry.FindPropertyRelative("name").stringValue = newTrait.name;
                        entry.FindPropertyRelative("traitInfo").objectReferenceValue = newTrait;
                        so.ApplyModifiedProperties();
                    }
                }
            }
            else
            {
                sharedTraitToAdd = (ScriptableObject)EditorGUI.ObjectField(
                    new Rect(position.x + 125, y, position.width - 185, EditorGUIUtility.singleLineHeight),
                    sharedTraitToAdd, typeof(TraitInfo), false);

                if (GUI.Button(new Rect(position.x + position.width - 55, y, 55, EditorGUIUtility.singleLineHeight), "Add"))
                {
                    if (sharedTraitToAdd is TraitInfo)
                    {
                        props.arraySize++;
                        var entry = props.GetArrayElementAtIndex(props.arraySize - 1);
                        entry.FindPropertyRelative("name").stringValue = sharedTraitToAdd.name;
                        entry.FindPropertyRelative("traitInfo").objectReferenceValue = sharedTraitToAdd;
                        sharedTraitToAdd = null;
                    }
                }
            }
        }

        // ─── Height ─────────────────────────────────────────────────

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            var props = property.FindPropertyRelative("props");
            return (_list == null)
                ? (props.arraySize + 3) * EditorGUIUtility.singleLineHeight + 4
                : _list.GetHeight();
        }
    }
}
#endif
