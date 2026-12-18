using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.EditorTools;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.FSM.Action;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DEAL.Tests
{
    /// <summary>
    /// Hand editing on the Design Board writes to the game's own assets, so each change must be one
    /// Undo step: one Undo puts a state's steps back exactly, Redo brings the change back, and two
    /// changes made in the same editor event are still undone one at a time.
    /// </summary>
    public class DesignBoardEditingTests
    {
        private const string List = "entryActions";
        private ScriptableState _state;
        private ScriptableAction[] _steps;

        [SetUp]
        public void SetUp()
        {
            _state = ScriptableObject.CreateInstance<ScriptableState>();
            _state.name = "Setup";
            _steps = new ScriptableAction[3];
            for (var i = 0; i < _steps.Length; i++)
            {
                _steps[i] = ScriptableObject.CreateInstance<AwardPointToWinnerAction>();
                _steps[i].name = "Step" + i;
            }
            var serialized = new SerializedObject(_state);
            var array = serialized.FindProperty(List);
            array.arraySize = _steps.Length;
            for (var i = 0; i < _steps.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = _steps[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Undo.ClearUndo(_state);
            UnityEngine.Object.DestroyImmediate(_state);
            foreach (var step in _steps) UnityEngine.Object.DestroyImmediate(step);
        }

        private static void Call(string method, params object[] args)
        {
            var editing = typeof(DealDesignBoardAddOn).Assembly.GetType("Mustaverse.DEAL.EditorTools.DealDesignBoardEditing");
            Assert.IsNotNull(editing, "hand editing is missing from the editor assembly");
            var m = editing.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(m, method);
            m.Invoke(null, args);
        }

        private string Names()
        {
            var array = new SerializedObject(_state).FindProperty(List);
            return string.Join(",", Enumerable.Range(0, array.arraySize)
                .Select(i => array.GetArrayElementAtIndex(i).objectReferenceValue)
                .Select(o => o != null ? o.name : "null"));
        }

        [Test]
        public void HandEditing_IsRegisteredAsAnAddOn()
        {
            Assert.IsTrue(DealDesignBoardAddOn.All.Any(a => a.GetType().Name == "DealDesignBoardEditing"));
        }

        [Test]
        public void MoveStep_OneUndoPutsTheStepsBack()
        {
            Call("MoveStep", _state, List, 0, 1);
            Assert.AreEqual("Step1,Step0,Step2", Names());
            Assert.AreEqual("Move Step in Setup", Undo.GetCurrentGroupName());
            Undo.PerformUndo();
            Assert.AreEqual("Step0,Step1,Step2", Names());
            Undo.PerformRedo();
            Assert.AreEqual("Step1,Step0,Step2", Names());
        }

        [Test]
        public void RemoveStep_OneUndoPutsTheStepBack()
        {
            Call("RemoveStep", _state, List, 1);
            Assert.AreEqual("Step0,Step2", Names());
            Undo.PerformUndo();
            Assert.AreEqual("Step0,Step1,Step2", Names());
            Undo.PerformRedo();
            Assert.AreEqual("Step0,Step2", Names());
        }

        [Test]
        public void TwoChangesInOneEvent_AreUndoneOneAtATime()
        {
            Call("MoveStep", _state, List, 2, 1);
            Call("RemoveStep", _state, List, 0);
            Assert.AreEqual("Step2,Step1", Names());
            Undo.PerformUndo();
            Assert.AreEqual("Step0,Step2,Step1", Names(), "the first Undo takes back only the removal");
            Undo.PerformUndo();
            Assert.AreEqual("Step0,Step1,Step2", Names(), "the second Undo takes back the move");
        }
    }
}
