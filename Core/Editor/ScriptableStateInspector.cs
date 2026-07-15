#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Mustaverse.DEAL.FSM;

namespace Mustaverse.DEAL.Core.Editor
{
    /// <summary>
    /// ScriptableState 的自定義 Inspector - 用於在 GraphView 中選中節點時顯示詳細資訊
    /// </summary>
    [CustomEditor(typeof(ScriptableState))]
    [CanEditMultipleObjects]
    public class ScriptableStateInspector : UnityEditor.Editor
    {
        private SerializedProperty entryActionsProp;
        private SerializedProperty exitActionsProp;
        private SerializedProperty updateActionsProp;
        
        private bool showEntryActions = true;
        private bool showExitActions = true;
        private bool showUpdateActions = true;
        
        private void OnEnable()
        {
            entryActionsProp = serializedObject.FindProperty("entryActions");
            exitActionsProp = serializedObject.FindProperty("exitActions");
            updateActionsProp = serializedObject.FindProperty("updateActions");
        }
        
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            
            ScriptableState state = (ScriptableState)target;
            
            EditorGUILayout.Space(5);
            
            // 標題
            EditorGUILayout.LabelField($"State: {state.name}", EditorStyles.boldLabel);
            EditorGUILayout.Space(3);
            
            // Entry Actions
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            showEntryActions = EditorGUILayout.Foldout(showEntryActions, 
                $"Entry Actions ({(entryActionsProp != null && entryActionsProp.isArray ? entryActionsProp.arraySize : 0)})", true);
            EditorGUILayout.EndHorizontal();
            
            if (showEntryActions)
            {
                EditorGUI.indentLevel++;
                if (entryActionsProp != null && entryActionsProp.isArray)
                {
                    EditorGUILayout.PropertyField(entryActionsProp, true);
                }
                else
                {
                    EditorGUILayout.LabelField("(無 Entry Actions)", EditorStyles.miniLabel);
                }
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.Space(3);
            
            // Exit Actions
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            showExitActions = EditorGUILayout.Foldout(showExitActions, 
                $"Exit Actions ({(exitActionsProp != null && exitActionsProp.isArray ? exitActionsProp.arraySize : 0)})", true);
            EditorGUILayout.EndHorizontal();
            
            if (showExitActions)
            {
                EditorGUI.indentLevel++;
                if (exitActionsProp != null && exitActionsProp.isArray)
                {
                    EditorGUILayout.PropertyField(exitActionsProp, true);
                }
                else
                {
                    EditorGUILayout.LabelField("(無 Exit Actions)", EditorStyles.miniLabel);
                }
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.Space(3);
            
            // Update Actions
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            showUpdateActions = EditorGUILayout.Foldout(showUpdateActions, 
                $"Update Actions ({(updateActionsProp != null && updateActionsProp.isArray ? updateActionsProp.arraySize : 0)})", true);
            EditorGUILayout.EndHorizontal();
            
            if (showUpdateActions)
            {
                EditorGUI.indentLevel++;
                if (updateActionsProp != null && updateActionsProp.isArray)
                {
                    EditorGUILayout.PropertyField(updateActionsProp, true);
                }
                else
                {
                    EditorGUILayout.LabelField("(無 Update Actions)", EditorStyles.miniLabel);
                }
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.EndVertical();
            
            EditorGUILayout.Space(5);
            
            // SO 資訊
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Asset 資訊", EditorStyles.boldLabel);
            var assetPath = AssetDatabase.GetAssetPath(state);
            if (!string.IsNullOrEmpty(assetPath))
            {
                EditorGUILayout.LabelField("路徑:", assetPath, EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.EndVertical();
            
            serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif
