using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.Blocks;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools
{
    /// <summary>
    /// Checks that a project has the three things the DEAL samples need and that a new Unity project does
    /// not have: the standard text resources, the Input System package, and an input setting that uses
    /// it. Each check is a plain static method (batch mode, tests). Once per editor session a warning is
    /// written to the Console for each missing piece; <c>Tools/DEAL/Project Setup</c> lists them and fixes
    /// the first two with one click.
    /// </summary>
    [InitializeOnLoad]
    public static class DealProjectSetup
    {
        /// <summary>GUID of the standard text shader (TMP_SDF) that "Import TMP Essential Resources" adds.
        /// DEAL's fonts point at it. DEAL carries older copies of the same shader under the same name, so
        /// the check looks the GUID up instead of searching by shader name.</summary>
        public const string TextShaderGuid = "68e6db2ebdc24f95958faec2be5558d6";

        public const string InputSystemPackage = "com.unity.inputsystem";

        private const string ReportedKey = "Mustaverse.DEAL.ProjectSetup.Reported";

        public enum Check
        {
            TextResources,
            InputSystemPackage,
            InputHandling,
        }

        public static readonly Check[] AllChecks = { Check.TextResources, Check.InputSystemPackage, Check.InputHandling };

        static DealProjectSetup()
        {
            if (SessionState.GetBool(ReportedKey, false)) return;
            SessionState.SetBool(ReportedKey, true);
            // In a normal editor wait until it has finished opening; batch mode may quit before that.
            if (Application.isBatchMode) ReportMissing();
            else EditorApplication.delayCall += ReportMissing;
        }

        // ── The three checks ─────────────────────────────────────────────────────────────

        /// <summary>The standard text resources (TMP Essential Resources) are in the project.</summary>
        public static bool HasTextResources()
        {
            // The asset database can keep a GUID's old path after the folder was deleted, so the file is
            // checked as well.
            var path = AssetDatabase.GUIDToAssetPath(TextShaderGuid);
            return !string.IsNullOrEmpty(path) && System.IO.File.Exists(path);
        }

        /// <summary>The Input System package is installed.</summary>
        public static bool HasInputSystemPackage() =>
            UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(p => p.name == InputSystemPackage);

        /// <summary>The Player setting "Active Input Handling": 0 = old Input Manager, 1 = Input System, 2 = both;
        /// -1 when it cannot be read.</summary>
        public static int ActiveInputHandler()
        {
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")
                .FirstOrDefault(o => o is PlayerSettings);
            if (settings == null) return -1;
            var property = new SerializedObject(settings).FindProperty("activeInputHandler");
            return property != null ? property.intValue : -1;
        }

        /// <summary>Whether a value of "Active Input Handling" includes the Input System (1 or 2).</summary>
        public static bool IncludesInputSystem(int activeInputHandler) => activeInputHandler == 1 || activeInputHandler == 2;

        /// <summary>"Active Input Handling" includes the Input System, so the samples' buttons answer clicks.</summary>
        public static bool InputHandlingIncludesInputSystem() => IncludesInputSystem(ActiveInputHandler());

        public static bool IsOk(Check check)
        {
            switch (check)
            {
                case Check.TextResources: return HasTextResources();
                case Check.InputSystemPackage: return HasInputSystemPackage();
                case Check.InputHandling: return InputHandlingIncludesInputSystem();
                default: return true;
            }
        }

        /// <summary>The checks that fail in this project, in <see cref="AllChecks"/> order.</summary>
        public static List<Check> Missing() => AllChecks.Where(c => !IsOk(c)).ToList();

        // ── Texts ────────────────────────────────────────────────────────────────────────

        public static string Title(Check check)
        {
            switch (check)
            {
                case Check.TextResources: return DealText.Pick("Text resources (TMP Essential Resources)", "文字資源（TMP Essential Resources）");
                case Check.InputSystemPackage: return DealText.Pick("Input System package", "Input System 套件");
                case Check.InputHandling: return DealText.Pick("Active Input Handling", "輸入方式（Active Input Handling）");
                default: return check.ToString();
            }
        }

        /// <summary>One sentence: what breaks while this is missing, and how to fix it.</summary>
        public static string Problem(Check check)
        {
            switch (check)
            {
                case Check.TextResources:
                    return DealText.Pick(
                        "The text resources are missing, so all text in the DEAL samples shows as magenta blocks; import them from Tools > DEAL > Project Setup or Window > TextMeshPro > Import TMP Essential Resources.",
                        "專案沒有文字資源，DEAL 範例裡的字都會變成洋紅色方塊；請從 Tools > DEAL > Project Setup 或 Window > TextMeshPro > Import TMP Essential Resources 匯入。");
                case Check.InputSystemPackage:
                    return DealText.Pick(
                        "The Input System package is missing, so the DEAL sample scenes show a missing script and their buttons cannot be clicked; install it from Tools > DEAL > Project Setup or the Package Manager.",
                        "專案沒有 Input System 套件，DEAL 範例場景會少一個腳本、按鈕點不動；請從 Tools > DEAL > Project Setup 或 Package Manager 安裝。");
                case Check.InputHandling:
                    return DealText.Pick(
                        "Active Input Handling uses only the old Input Manager, so the DEAL samples' buttons do not answer clicks; set Project Settings > Player > Active Input Handling to Both (the editor restarts).",
                        "輸入方式只用舊的 Input Manager，DEAL 範例的按鈕不會回應點擊；請把 Project Settings > Player > Active Input Handling 改成 Both（編輯器會重新啟動）。");
                default: return check.ToString();
            }
        }

        // ── Fixes ────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Imports the standard text resources without a dialog (the same as Window > TextMeshPro >
        /// Import TMP Essential Resources). Callable from batch mode with -executeMethod. Returns false
        /// when the text package's importer cannot be found.
        /// </summary>
        public static bool ImportTextResources()
        {
            // The importer lives in the runtime text assembly on newer Unity versions and in its editor
            // assembly on older ones, so it is found by name instead of referenced.
            var importer = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("TMPro.TMP_PackageResourceImporter", false))
                .FirstOrDefault(t => t != null);
            var import = importer?.GetMethod("ImportResources", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(bool), typeof(bool), typeof(bool) }, null);
            if (import == null)
            {
                Debug.LogError("[DEAL] " + DealText.Pick(
                    "Could not find the text package's importer; use Window > TextMeshPro > Import TMP Essential Resources.",
                    "找不到文字套件的匯入功能；請改用 Window > TextMeshPro > Import TMP Essential Resources。"));
                return false;
            }
            import.Invoke(null, new object[] { true, false, false });
            AssetDatabase.Refresh();
            return true;
        }

        /// <summary>
        /// For the command line: <c>-batchmode -executeMethod
        /// Mustaverse.DEAL.EditorTools.DealProjectSetup.ImportTextResourcesAndExit</c>, without <c>-quit</c>.
        /// The package import finishes after the method returns, so <c>-quit</c> would close the editor
        /// first; this waits for it and exits with 0 when the text resources are in, 1 otherwise.
        /// </summary>
        public static void ImportTextResourcesAndExit()
        {
            if (HasTextResources()) { EditorApplication.Exit(0); return; }
            AssetDatabase.importPackageCompleted += _ => EditorApplication.delayCall += () => EditorApplication.Exit(HasTextResources() ? 0 : 1);
            AssetDatabase.importPackageFailed += (_, error) =>
            {
                Debug.LogError("[DEAL] Importing the text resources failed: " + error);
                EditorApplication.Exit(1);
            };
            AssetDatabase.importPackageCancelled += _ => EditorApplication.Exit(1);
            if (!ImportTextResources()) EditorApplication.Exit(1);
        }

        /// <summary>Asks the Package Manager to add the Input System package. The editor then recompiles.</summary>
        public static UnityEditor.PackageManager.Requests.AddRequest InstallInputSystemPackage() =>
            UnityEditor.PackageManager.Client.Add(InputSystemPackage);

        // ── Startup report ───────────────────────────────────────────────────────────────

        /// <summary>Writes one Console warning per missing piece, in English and Traditional Chinese.
        /// Writes nothing when everything is in place.</summary>
        public static void ReportMissing()
        {
            foreach (var check in Missing())
            {
                // Plain Debug output on purpose: DealLogger first looks for a DEAL config asset, which a new
                // project does not have either, and would add an unrelated error to this warning.
                Debug.LogWarning("[DEAL] "
                                 + DealText.In(DealLanguage.English, () => Problem(check)) + "\n"
                                 + DealText.In(DealLanguage.TraditionalChinese, () => Problem(check)));
            }
        }

        [MenuItem("Tools/DEAL/Project Setup")]
        public static void OpenWindow() => DealProjectSetupWindow.Open();
    }

    /// <summary>Lists the three project checks with what to do about each one.</summary>
    public class DealProjectSetupWindow : EditorWindow
    {
        [SerializeField] private bool chinese = true;
        private UnityEditor.PackageManager.Requests.AddRequest _install;
        private Vector2 _scroll;

        public static void Open()
        {
            var window = GetWindow<DealProjectSetupWindow>("DEAL Project Setup");
            window.minSize = new Vector2(460, 330);
            window.Show();
        }

        private string L(string english, string traditionalChinese) => chinese ? traditionalChinese : english;

        private void OnFocus() => Repaint();

        private void Update()
        {
            if (_install != null && _install.IsCompleted)
            {
                if (_install.Status == UnityEditor.PackageManager.StatusCode.Failure)
                    Debug.LogError("[DEAL] " + L("Installing the Input System package failed: ", "安裝 Input System 套件失敗：") + _install.Error?.message);
                _install = null;
                Repaint();
            }
        }

        private void OnGUI()
        {
            DealText.In(chinese ? DealLanguage.TraditionalChinese : DealLanguage.English, () =>
            {
                Draw();
                return 0;
            });
        }

        private void Draw()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label(L("What the DEAL samples need", "DEAL 範例需要的東西"), EditorStyles.miniBoldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(L("Check again", "重新檢查"), EditorStyles.toolbarButton)) Repaint();
                chinese = GUILayout.Toggle(chinese, "中文", EditorStyles.toolbarButton, GUILayout.Width(44));
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space(6);
            var missing = DealProjectSetup.Missing();
            EditorGUILayout.HelpBox(missing.Count == 0
                    ? L("Everything is in place: the samples can be opened and played.", "都準備好了：範例可以打開來玩。")
                    : L($"{missing.Count} thing(s) missing. Fix them before opening a sample.", $"缺 {missing.Count} 樣。打開範例之前先補上。"),
                missing.Count == 0 ? MessageType.Info : MessageType.Warning);

            foreach (var check in DealProjectSetup.AllChecks)
            {
                EditorGUILayout.Space(6);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    var ok = DealProjectSetup.IsOk(check);
                    var mark = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = ok ? new Color(0.3f, 0.75f, 0.35f) : new Color(0.95f, 0.45f, 0.3f) } };
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(ok ? L("✔ OK", "✔ 已有") : L("✘ Missing", "✘ 缺少"), mark, GUILayout.Width(chinese ? 56 : 76));
                        GUILayout.Label(DealProjectSetup.Title(check), EditorStyles.boldLabel);
                    }
                    if (ok) continue;
                    EditorGUILayout.LabelField(DealProjectSetup.Problem(check), EditorStyles.wordWrappedLabel);
                    DrawFix(check);
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawFix(DealProjectSetup.Check check)
        {
            switch (check)
            {
                case DealProjectSetup.Check.TextResources:
                    if (GUILayout.Button(L("Import text resources", "匯入文字資源"), GUILayout.Height(22)))
                        DealProjectSetup.ImportTextResources();
                    break;
                case DealProjectSetup.Check.InputSystemPackage:
                    using (new EditorGUI.DisabledScope(_install != null))
                    {
                        if (GUILayout.Button(_install != null ? L("Installing…", "安裝中…") : L("Install the Input System package", "安裝 Input System 套件"), GUILayout.Height(22)))
                            _install = DealProjectSetup.InstallInputSystemPackage();
                    }
                    break;
                case DealProjectSetup.Check.InputHandling:
                    EditorGUILayout.LabelField(L(
                            "Open Edit > Project Settings > Player > Other Settings and set Active Input Handling to Both. Unity asks to restart the editor.",
                            "打開 Edit > Project Settings > Player > Other Settings，把 Active Input Handling 改成 Both。Unity 會要求重新啟動編輯器。"),
                        EditorStyles.wordWrappedMiniLabel);
                    break;
            }
        }
    }
}
