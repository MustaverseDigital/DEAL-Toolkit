using System;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DEAL.Tests
{
    /// <summary>
    /// The project setup checks read the project as it is; none of these tests change it. Each check is
    /// compared with a second, independent way of finding the same thing.
    /// </summary>
    public class ProjectSetupTests
    {
        [TestCase(0, false)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(-1, false)]
        public void InputHandlingValue_IncludesInputSystem_OnlyForNewOrBoth(int value, bool expected)
        {
            Assert.AreEqual(expected, DealProjectSetup.IncludesInputSystem(value));
        }

        [Test]
        public void ActiveInputHandler_MatchesTheCompileDefines()
        {
            var value = DealProjectSetup.ActiveInputHandler();
            Assert.That(value, Is.InRange(0, 2), "the Player setting could not be read");
#if ENABLE_INPUT_SYSTEM
            const bool inputSystem = true;
#else
            const bool inputSystem = false;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            const bool legacy = true;
#else
            const bool legacy = false;
#endif
            Assert.AreEqual(inputSystem, value == 1 || value == 2, "Input System define");
            Assert.AreEqual(legacy, value == 0 || value == 2, "Input Manager define");
            Assert.AreEqual(inputSystem, DealProjectSetup.InputHandlingIncludesInputSystem());
        }

        [Test]
        public void TextResources_PresentExactlyWhenTheStandardTextShaderLoads()
        {
            var path = AssetDatabase.GUIDToAssetPath(DealProjectSetup.TextShaderGuid);
            var shader = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Shader>(path);
            Assert.AreEqual(shader != null, DealProjectSetup.HasTextResources());
        }

        [Test]
        public void InputSystemPackage_PresentExactlyWhenItsUiModuleTypeLoads()
        {
            var module = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem", false);
            Assert.AreEqual(module != null, DealProjectSetup.HasInputSystemPackage());
        }

        [Test]
        public void Missing_ListsExactlyTheFailingChecks()
        {
            var missing = DealProjectSetup.Missing();
            foreach (var check in DealProjectSetup.AllChecks)
                Assert.AreEqual(!DealProjectSetup.IsOk(check), missing.Contains(check), check.ToString());
        }

        [Test]
        public void EveryCheck_HasATitleAndAProblemSentenceInBothLanguages()
        {
            foreach (var check in DealProjectSetup.AllChecks)
            {
                var english = DealText.In(DealLanguage.English, () => DealProjectSetup.Problem(check));
                var chinese = DealText.In(DealLanguage.TraditionalChinese, () => DealProjectSetup.Problem(check));
                Assert.IsNotEmpty(english, check.ToString());
                Assert.IsNotEmpty(chinese, check.ToString());
                Assert.AreNotEqual(english, chinese, check.ToString());
                Assert.IsNotEmpty(DealText.In(DealLanguage.English, () => DealProjectSetup.Title(check)));
                Assert.IsNotEmpty(DealText.In(DealLanguage.TraditionalChinese, () => DealProjectSetup.Title(check)));
            }
        }
    }
}
