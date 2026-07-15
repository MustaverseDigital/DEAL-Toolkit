using Mustaverse.DEAL.Event;
using UnityEditor;
using UnityEngine;

#if UNITY_EDITOR
namespace Mustaverse.DEAL.FSM.Action.Editor
{
    [CustomEditor(typeof(StartCountDownPlayerPropertyAction))]
    public class StartCountDownPlayerPropertyActionDrawer : UnityEditor.Editor
    {
        // hide maxTime and countDown from base class
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(true))
            {
                var monoScript = (target as MonoBehaviour) != null
                    ? MonoScript.FromMonoBehaviour((MonoBehaviour)target)
                    : MonoScript.FromScriptableObject((ScriptableObject)target);

                EditorGUILayout.ObjectField("Script", monoScript, GetType(), false);
            }
            var propertyOwnerParams = serializedObject.FindProperty("propertyOwnerParams");
            var hasMaxTime = serializedObject.FindProperty("hasMaxTime");
            var maxTimePropertyName = serializedObject.FindProperty("maxTimePropertyName");
            var durationPropertyName = serializedObject.FindProperty("durationPropertyName");
            var eventKey = serializedObject.FindProperty("eventKey");

            EditorGUILayout.PropertyField(propertyOwnerParams);
            EditorGUILayout.PropertyField(hasMaxTime);
            if (hasMaxTime.boolValue)
            {
                EditorGUILayout.PropertyField(maxTimePropertyName);
            }
            EditorGUILayout.PropertyField(durationPropertyName);
            EditorGUILayout.PropertyField(eventKey);

            serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif