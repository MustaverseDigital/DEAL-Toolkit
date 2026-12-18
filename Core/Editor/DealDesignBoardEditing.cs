using System;
using System.IO;
using System.Linq;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.FSM;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools
{
    /// <summary>
    /// Editing on the Design Board: a state's steps can be added, reordered and removed where they are
    /// read, and a block is created as an asset (and plugged into a state) with one click.
    ///
    /// It is an add-on like any other: the board itself never names this class, which registers itself
    /// when the editor loads, and other add-ons draw next to it.
    /// </summary>
    [InitializeOnLoad]
    internal sealed class DealDesignBoardEditing : DealDesignBoardAddOn
    {
        static DealDesignBoardEditing() => Register(new DealDesignBoardEditing());

        // ── Flow: the steps of a state ─────────────────────────────────────────────

        public override void BesideStep(DealDesignBoardWindow board, ScriptableState state, string list, int index, int count)
        {
            using (new EditorGUI.DisabledScope(index == 0))
                if (GUILayout.Button("↑", EditorStyles.miniButtonLeft, GUILayout.Width(22))) MoveStep(state, list, index, index - 1);
            using (new EditorGUI.DisabledScope(index == count - 1))
                if (GUILayout.Button("↓", EditorStyles.miniButtonMid, GUILayout.Width(22))) MoveStep(state, list, index, index + 1);
            if (GUILayout.Button("✕", EditorStyles.miniButtonRight, GUILayout.Width(22))) RemoveStep(state, list, index);
        }

        public override void UnderSteps(DealDesignBoardWindow board, ScriptableState state, string list)
        {
            if (GUILayout.Button(board.Say("+ Add a step…", "＋ 加一個步驟…"))) board.ChooseBlockFor(state);
        }

        // Every change is one undo step of its own, named for what it did, whatever else happened in the
        // same editor event: Edit ▸ Undo then puts the state's steps back exactly as they were.

        private static void MoveStep(ScriptableState state, string list, int from, int to)
        {
            var group = BeginUndo();
            var property = new SerializedObject(state);
            property.FindProperty(list).MoveArrayElement(from, to);
            property.ApplyModifiedProperties();
            EndUndo(group, "Move Step in " + state.name);
        }

        private static void RemoveStep(ScriptableState state, string list, int index)
        {
            var group = BeginUndo();
            var serialized = new SerializedObject(state);
            var array = serialized.FindProperty(list);
            array.GetArrayElementAtIndex(index).objectReferenceValue = null;
            array.DeleteArrayElementAtIndex(index);
            serialized.ApplyModifiedProperties();
            EndUndo(group, "Remove Step from " + state.name);
        }

        /// <summary> Adds a step at the end; the caller owns the undo step. </summary>
        private static void AppendStep(ScriptableState state, ScriptableAction step)
        {
            var serialized = new SerializedObject(state);
            var array = serialized.FindProperty("entryActions");
            array.arraySize++;
            array.GetArrayElementAtIndex(array.arraySize - 1).objectReferenceValue = step;
            serialized.ApplyModifiedProperties();
        }

        private static int BeginUndo()
        {
            Undo.IncrementCurrentGroup();
            return Undo.GetCurrentGroup();
        }

        private static void EndUndo(int group, string name)
        {
            Undo.SetCurrentGroupName(name);
            Undo.CollapseUndoOperations(group);
        }

        // ── Blocks: create one, and plug it in ─────────────────────────────────────

        public override void AboveBlocks(DealDesignBoardWindow board)
        {
            var state = board.ChoosingFor;
            if (state == null) return;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(board.Say($"Choose the step to add to “{state.name}”.", $"選一個要加進「{state.name}」的步驟。"), board.SentenceStyle);
                if (GUILayout.Button(board.Say("Cancel", "取消"), GUILayout.Width(60))) board.ShowFlow();
            }
        }

        public override void OnBlockCard(DealDesignBoardWindow board, DealBlockEntry block)
        {
            Enum.TryParse(block.kind, out DealBlockKind kind);
            var canAdd = board.ChoosingFor != null && kind == DealBlockKind.FlowAction;
            if (GUILayout.Button(canAdd ? board.Say("Create and add", "建立並加入") : board.Say("Create", "建立"), GUILayout.Width(96)))
                Create(board, block, canAdd);
        }

        private static void Create(DealDesignBoardWindow board, DealBlockEntry block, bool addToState)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(block.fullName)).FirstOrDefault(t => t != null);
            if (type == null) return;

            var gamePath = AssetDatabase.GetAssetPath(board.Game);
            var folder = string.IsNullOrEmpty(gamePath) ? "Assets" : Path.GetDirectoryName(gamePath).Replace('\\', '/');
            Enum.TryParse(block.kind, out DealBlockKind kind);
            var sub = kind == DealBlockKind.FlowAction ? "Action" : kind == DealBlockKind.FlowCondition ? "Condition" : kind.ToString();
            if (!AssetDatabase.IsValidFolder(folder + "/" + sub)) AssetDatabase.CreateFolder(folder, sub);

            // The new asset file is not undoable (Unity does not undo asset creation); adding it to a
            // state is, and that undo step also takes back the selection of the new asset.
            var group = BeginUndo();
            var asset = ScriptableObject.CreateInstance(type);
            var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{sub}/{block.type}.asset");
            AssetDatabase.CreateAsset(asset, path);
            var state = board.ChoosingFor;
            var added = addToState && state != null && asset is ScriptableAction;
            if (added)
            {
                AppendStep(state, (ScriptableAction)asset);
                board.ShowFlow(state);
            }
            // Save only what this click changed, never other unsaved work.
            AssetDatabase.SaveAssetIfDirty(asset);
            if (added) AssetDatabase.SaveAssetIfDirty(state);
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            if (added) EndUndo(group, $"Add Step {block.type} to {state.name}");
        }
    }
}
