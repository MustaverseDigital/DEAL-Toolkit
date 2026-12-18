using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.EditorTools.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.EditorTools.PlanCard
{
    /// <summary>
    /// <c>Tools/DEAL/Build Plan</c>: opens a build plan file and holds a <see cref="DealPlanCard"/> for it — what the
    /// plan will make and change, Apply, and Restore. A plan file can also be dragged in from the Project window.
    /// </summary>
    public class DealPlanWindow : EditorWindow
    {
        [SerializeField] private bool chinese;
        [SerializeField] private string planPath;
        [SerializeField] private string outputFolder;
        [SerializeField] private string valuesFile;

        [NonSerialized] private DealPlanCard _card;
        [NonSerialized] private ScrollView _page;

        [MenuItem("Tools/DEAL/Build Plan")]
        public static DealPlanWindow Open()
        {
            var window = GetWindow<DealPlanWindow>();
            window.titleContent = new GUIContent("DEAL Build Plan");
            window.minSize = new Vector2(420, 320);
            return window;
        }

        /// <summary> Opens the window on <paramref name="path"/> (a project path of a plan file). </summary>
        public static DealPlanWindow OpenPlan(string path, string output = null, string values = null)
        {
            var window = Open();
            window.Load(path, output, values);
            return window;
        }

        /// <summary> Texts in Traditional Chinese instead of English. </summary>
        public bool Chinese
        {
            get => chinese;
            set
            {
                if (chinese == value) return;
                chinese = value;
                if (_card != null) _card.Chinese = value;
                BuildHeader();
            }
        }

        public DealPlanCard Card => _card;

        public void Load(string path, string output = null, string values = null)
        {
            planPath = path;
            outputFolder = output;
            valuesFile = values;
            _card?.Load(path, output, values);
            if (_card != null)
            {
                outputFolder = _card.OutputFolder;
                valuesFile = _card.ValuesFile;
            }
            BuildHeader();
        }

        private string Say(string english, string traditionalChinese) => chinese ? traditionalChinese : english;

        public void CreateGUI()
        {
            DealThemes.Attach(rootVisualElement);
            rootVisualElement.Clear();
            rootVisualElement.Add(new VisualElement { name = "plan-header" });
            _page = DealUi.Page();
            _page.name = "plan-page";
            rootVisualElement.Add(_page);
            _card = new DealPlanCard { Chinese = chinese, RepaintNow = DrawNow };
            _page.Add(_card);
            BuildHeader();

            rootVisualElement.RegisterCallback<DragUpdatedEvent>(_ =>
            {
                if (DraggedPlan() != null) DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            });
            rootVisualElement.RegisterCallback<DragPerformEvent>(_ =>
            {
                string dragged = DraggedPlan();
                if (dragged == null) return;
                DragAndDrop.AcceptDrag();
                // a named values file dropped on an open plan gives its values; any other .json is a plan
                if (dragged.EndsWith(".values.json", StringComparison.OrdinalIgnoreCase) && _card?.PlanPath != null)
                {
                    _card.SetValuesFile(dragged);
                    valuesFile = _card.ValuesFile;
                }
                else Load(dragged);
            });

            if (!string.IsNullOrEmpty(planPath)) _card.Load(planPath, outputFolder, valuesFile);
        }

        private void OnDisable()
        {
            if (_card != null)
            {
                outputFolder = _card.OutputFolder;
                valuesFile = _card.ValuesFile;
            }
            DealThemes.Detach(rootVisualElement);
        }

        private void BuildHeader()
        {
            var header = rootVisualElement?.Q("plan-header");
            if (header == null) return;
            header.Clear();
            var bar = DealUi.Bar();
            bar.Add(DealUi.Text(Say("Build plan", "建置計畫"), DealTextStyle.Title));
            bar.Add(DealUi.Spacer());
            var open = DealUi.Button(Say("Open…", "開啟…"), ChooseFile);
            open.name = "plan-open";
            bar.Add(open);
            if (!string.IsNullOrEmpty(planPath))
            {
                var again = DealUi.Button(Say("Check again", "重新檢查"), () => _card?.Refresh(), DealButtonWeight.Quiet);
                again.name = "plan-check-again";
                bar.Add(again);
            }
            bar.Add(DealUi.Segmented(null, new[] { "EN", "中文" }, chinese ? 1 : 0, i => Chinese = i == 1));
            header.Add(bar);
        }

        private void ChooseFile()
        {
            string start = string.IsNullOrEmpty(planPath) ? "Assets" : Path.GetDirectoryName(planPath);
            string picked = EditorUtility.OpenFilePanel(Say("Open a build plan", "開啟建置計畫"), start, "json");
            if (string.IsNullOrEmpty(picked)) return;
            Load(ProjectPath(picked));
        }

        /// <summary> A path inside the project as a project path ("Assets/…"); any other path as it is. </summary>
        private static string ProjectPath(string path)
        {
            string project = Path.GetFullPath(".").Replace('\\', '/');
            path = path.Replace('\\', '/');
            return path.StartsWith(project + "/", StringComparison.OrdinalIgnoreCase) ? path.Substring(project.Length + 1) : path;
        }

        private static string DraggedPlan()
        {
            var path = DragAndDrop.paths?.FirstOrDefault(p => p.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
            if (path != null) return path;
            var asset = DragAndDrop.objectReferences?.OfType<TextAsset>().FirstOrDefault();
            string assetPath = asset == null ? null : AssetDatabase.GetAssetPath(asset);
            return assetPath != null && assetPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? assetPath : null;
        }

        // The window is drawn while the apply is still running, so each finished step shows at once
        private static readonly MethodInfo RepaintImmediately =
            typeof(EditorWindow).GetMethod("RepaintImmediately", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private void DrawNow()
        {
            try { RepaintImmediately?.Invoke(this, null); }
            catch (Exception) { Repaint(); }
        }
    }
}
