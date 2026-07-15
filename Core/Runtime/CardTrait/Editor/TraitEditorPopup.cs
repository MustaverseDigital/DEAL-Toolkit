#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.CardTrait.Editor
{
    public class TraitEditorPopup : EditorWindow
    {
        private TraitInfo trait;

        public static void ShowWindow(TraitInfo trait)
        {
            var window = GetWindow<TraitEditorPopup>();
            window.trait = trait;
            window.titleContent = new GUIContent("Edit Trait");
            window.Show(); // Dockable
            
            // If not docked, move to mouse position
            if (!window.docked)
            {
                var mousePos = GUIUtility.GUIToScreenPoint(UnityEngine.Event.current.mousePosition);
                var offset = new Vector2(50, 50); // Offset to avoid covering the mouse cursor
                window.position = new Rect(mousePos.x + offset.x, mousePos.y + offset.y, 400, 300); // Set desired size
            }
            
            window.RebuildUI();
        }

        public void CreateGUI()
        {
            RebuildUI();
        }

        private void RebuildUI()
        {
            rootVisualElement.Clear();
            if (trait == null)
            {
                rootVisualElement.Add(new Label("No trait selected."));
                return;
            }
            var editor = UnityEditor.Editor.CreateEditor(trait);
            if (editor != null)
            {
                var inspector = new InspectorElement(editor);
                rootVisualElement.Add(inspector);
            }
        }
    }
}
#endif
