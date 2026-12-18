using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Mustaverse.DEAL.EditorTools.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.Tests
{
    /// <summary>
    /// 編輯器介面的主題：主題靠檔名找到、記住的主題不見了要退回 Site、切換主題要立刻換掉已掛上的樣式表，
    /// 而元件樣式表用到的每個變數，每個主題都要設定。主題檔只能設定 :root 上的變數。
    /// </summary>
    public class EditorUiThemeTests
    {
        private const string TempFolderName = "DealUiThemeTestTemp";
        private const string TempTheme = "UnitTestOnly";

        private string _tempFolder;
        private bool _hadStoredChoice;
        private string _storedChoice;

        [SetUp]
        public void SetUp()
        {
            _hadStoredChoice = EditorPrefs.HasKey(DealThemes.PrefsKey);
            _storedChoice = EditorPrefs.GetString(DealThemes.PrefsKey, "");
        }

        [TearDown]
        public void TearDown()
        {
            if (_hadStoredChoice) EditorPrefs.SetString(DealThemes.PrefsKey, _storedChoice);
            else EditorPrefs.DeleteKey(DealThemes.PrefsKey);
            if (_tempFolder != null)
            {
                AssetDatabase.DeleteAsset(_tempFolder);
                _tempFolder = null;
            }
        }

        [Test]
        public void SiteTheme_IsFoundByName()
        {
            CollectionAssert.Contains(DealThemes.Names, DealThemes.DefaultTheme);
            Assert.That(DealThemes.Names[0], Is.EqualTo(DealThemes.DefaultTheme), "the default theme is listed first");
            Assert.That(DealThemes.Sheet(DealThemes.DefaultTheme), Is.Not.Null);
            Assert.That(DealThemes.ComponentsSheet, Is.Not.Null, "DealComponents.uss is found by name");
        }

        [Test]
        public void ThemeFile_IsFoundByItsName_AnywhereInTheProject()
        {
            CreateTempTheme();
            CollectionAssert.Contains(DealThemes.Names, TempTheme);
            Assert.That(DealThemes.Sheet(TempTheme), Is.Not.Null);
            Assert.That(DealThemes.SheetPath(TempTheme), Does.StartWith(_tempFolder));
        }

        [Test]
        public void UnknownStoredTheme_FallsBackToSite()
        {
            EditorPrefs.SetString(DealThemes.PrefsKey, "NoSuchTheme_7f3a");
            Assert.That(DealThemes.Current, Is.EqualTo(DealThemes.DefaultTheme));
            Assert.That(DealThemes.StoredChoice, Is.EqualTo("NoSuchTheme_7f3a"), "the choice itself is kept, in case the theme comes back");

            var root = new VisualElement();
            Assert.DoesNotThrow(() => DealThemes.Attach(root));
            Assert.That(DealThemes.ThemeSheetOn(root), Is.SameAs(DealThemes.Sheet(DealThemes.DefaultTheme)));
            DealThemes.Detach(root);
        }

        [Test]
        public void ChangingCurrent_SwapsTheSheetOnAnAttachedRoot_AndRaisesTheEvent()
        {
            CreateTempTheme();
            DealThemes.Current = DealThemes.DefaultTheme;

            var root = new VisualElement();
            DealThemes.Attach(root);
            Assert.That(root.ClassListContains(DealThemes.RootClass));
            Assert.That(root.styleSheets.Contains(DealThemes.ComponentsSheet));
            Assert.That(DealThemes.ThemeSheetOn(root), Is.SameAs(DealThemes.Sheet(DealThemes.DefaultTheme)));

            var raised = new List<string>();
            void OnChanged(string theme) => raised.Add(theme);
            DealThemes.Changed += OnChanged;
            try
            {
                DealThemes.Current = TempTheme;
                Assert.That(DealThemes.Current, Is.EqualTo(TempTheme));
                Assert.That(DealThemes.ThemeSheetOn(root), Is.SameAs(DealThemes.Sheet(TempTheme)));
                Assert.That(ThemeSheetCount(root), Is.EqualTo(1), "the old theme sheet is taken off");
                Assert.That(root.styleSheets.Contains(DealThemes.ComponentsSheet), "the components sheet stays");
                CollectionAssert.AreEqual(new[] { TempTheme }, raised);

                DealThemes.Current = TempTheme;
                Assert.That(raised.Count, Is.EqualTo(1), "choosing the same theme again changes nothing");

                DealThemes.Attach(root);
                Assert.That(ThemeSheetCount(root), Is.EqualTo(1), "attaching twice adds nothing");
            }
            finally
            {
                DealThemes.Changed -= OnChanged;
                DealThemes.Detach(root);
            }
        }

        [Test]
        public void EveryVariableTheComponentsUse_IsSetByEveryTheme()
        {
            var used = Regex.Matches(ReadCss(DealThemes.ComponentsSheetPath), @"var\(\s*(--[A-Za-z0-9-]+)\s*\)")
                .Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.That(used, Is.Not.Empty);

            foreach (var theme in DealThemes.Names)
            {
                var declared = Declarations(ReadCss(DealThemes.SheetPath(theme))).Select(d => d.Key).ToList();
                var missing = used.Except(declared).ToList();
                Assert.That(missing, Is.Empty, $"theme {theme} does not set: {string.Join(", ", missing)}");
            }
        }

        [Test]
        public void Themes_OnlySetVariablesOnRoot()
        {
            foreach (var theme in DealThemes.Names)
            {
                string css = ReadCss(DealThemes.SheetPath(theme));
                var selectors = Regex.Matches(css, @"([^{}]+)\{").Cast<Match>().Select(m => m.Groups[1].Value.Trim()).ToList();
                CollectionAssert.AreEqual(new[] { ":root" }, selectors, $"theme {theme} has one :root block and nothing else");
                foreach (var declaration in Declarations(css))
                    Assert.That(declaration.Key, Does.StartWith("--"), $"theme {theme} sets {declaration.Key}, which is not a variable");
            }
        }

        [Test]
        public void ComponentsSheet_HasNoColourRadiusOrBorderWidthOfItsOwn()
        {
            string css = ReadCss(DealThemes.ComponentsSheetPath);
            Assert.That(Regex.IsMatch(css, @"#[0-9A-Fa-f]{3,8}\b"), Is.False, "no hex colour");
            Assert.That(Regex.IsMatch(css, @"\brgba?\("), Is.False, "no rgb() colour");
            foreach (var declaration in Declarations(css))
            {
                bool shape = declaration.Key.Contains("radius") || Regex.IsMatch(declaration.Key, @"^border(-[a-z]+)?-width$");
                bool colour = declaration.Key == "color" || declaration.Key.EndsWith("-color");
                if (!shape && !colour) continue;
                Assert.That(declaration.Value == "transparent" || Regex.IsMatch(declaration.Value, @"^var\(--deal-[a-z0-9-]+\)$"),
                    $"{declaration.Key}: {declaration.Value} must come from a theme variable");
            }
        }

        // ── helpers ──

        private void CreateTempTheme()
        {
            _tempFolder = "Assets/" + TempFolderName;
            if (!AssetDatabase.IsValidFolder(_tempFolder)) AssetDatabase.CreateFolder("Assets", TempFolderName);
            if (!AssetDatabase.IsValidFolder(_tempFolder + "/Nested")) AssetDatabase.CreateFolder(_tempFolder, "Nested");
            string path = _tempFolder + "/Nested/" + DealThemes.FilePrefix + TempTheme + ".uss";
            File.WriteAllText(path, File.ReadAllText(DealThemes.SheetPath(DealThemes.DefaultTheme)));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Assert.That(AssetDatabase.LoadAssetAtPath<StyleSheet>(path), Is.Not.Null, "the temporary theme imported");
        }

        private static int ThemeSheetCount(VisualElement root)
        {
            int count = 0;
            for (int i = 0; i < root.styleSheets.count; i++)
            {
                if (root.styleSheets[i] != null && root.styleSheets[i].name.StartsWith(DealThemes.FilePrefix)) count++;
            }
            return count;
        }

        private static string ReadCss(string path)
        {
            Assert.That(path, Is.Not.Null.And.Not.Empty);
            return Regex.Replace(File.ReadAllText(path), @"/\*.*?\*/", "", RegexOptions.Singleline);
        }

        private static IEnumerable<KeyValuePair<string, string>> Declarations(string css)
        {
            foreach (Match block in Regex.Matches(css, @"\{([^}]*)\}"))
            {
                foreach (var part in block.Groups[1].Value.Split(';'))
                {
                    int colon = part.IndexOf(':');
                    if (colon < 0) continue;
                    yield return new KeyValuePair<string, string>(part.Substring(0, colon).Trim(), part.Substring(colon + 1).Trim());
                }
            }
        }
    }
}
