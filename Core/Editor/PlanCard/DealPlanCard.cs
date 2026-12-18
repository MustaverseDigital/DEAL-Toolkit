using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mustaverse.DEAL.EditorTools.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.EditorTools.PlanCard
{
    /// <summary>
    /// A build plan as a card: four numbers first (new assets by kind, scenes, existing files changed, paid
    /// blocks), the plan's problems in plain words, then every item on request with its values — files that
    /// change come first, with each value from what it is now to what it becomes. Nothing is written until
    /// Apply is pressed; a restore point is taken first, each step shows as a line while it happens, and
    /// Restore puts the output folder back, asking first about files changed by hand since.
    ///
    /// The card is a plain <see cref="VisualElement"/> so any window can hold it: <see cref="DealPlanWindow"/>
    /// today, a window that receives plans from elsewhere later. The holder attaches a theme
    /// (<see cref="DealThemes.Attach"/>) and may set <see cref="RepaintNow"/> so progress lines show while the
    /// apply runs.
    /// </summary>
    public class DealPlanCard : VisualElement
    {
        private bool _chinese;
        private string _planPath;
        private string _outputFolder;
        private string _valuesFile;
        private DealPlanPreview _preview;
        private DealPlanApplication _application;
        private bool _itemsOpen;
        private bool _applying;
        // the plan as checked was applied: Apply stays off until the plan is checked again or another is opened
        private bool _applied;
        private bool _confirmingRestore;
        private List<string> _changedByHand;
        private string _restoredAt;
        private bool _problemsOpen;
        private readonly HashSet<string> _openItems = new HashSet<string>(StringComparer.Ordinal);
        private VisualElement _progress;
        private ScrollView _progressScroll;

        private const int ProblemsShown = 8;
        private const int FieldsShown = 24;

        /// <summary> Raised for each step of an apply, as it happens (after the line is on the card). </summary>
        public event Action<DealPlanLine> LineAdded;

        /// <summary> Set by the holder: draws the window now, so progress lines show while the apply still runs. </summary>
        public Action RepaintNow;

        public DealPlanCard()
        {
            name = "plan-card";
            AddToClassList("deal-plan");
            var sheet = FindStyleSheet();
            if (sheet != null) styleSheets.Add(sheet);
            _application = DealPlanApplication.Last();
            Build();
        }

        // ── what the holder uses ──

        /// <summary> Texts in Traditional Chinese instead of English. </summary>
        public bool Chinese
        {
            get => _chinese;
            set
            {
                if (_chinese == value) return;
                _chinese = value;
                Build();
            }
        }

        public string PlanPath => _planPath;
        public string OutputFolder => _outputFolder;
        /// <summary> The file the plan's named values come from, or null. </summary>
        public string ValuesFile => _valuesFile;
        public DealPlanPreview Preview => _preview;
        /// <summary> The last apply in this project that can still be restored (or that stopped half way), or null. </summary>
        public DealPlanApplication Application => _application;
        public bool ItemsOpen => _itemsOpen;
        /// <summary> True after a successful apply, until the plan is checked again or another one is opened. </summary>
        public bool Applied => _applied;

        /// <summary>
        /// Reads a plan file and checks it against <paramref name="outputFolder"/> (or the default folder for that
        /// plan), with the named values of <paramref name="valuesFile"/> (or "&lt;name&gt;.values.json" beside the plan).
        /// </summary>
        public void Load(string planPath, string outputFolder = null, string valuesFile = null)
        {
            _planPath = planPath;
            _outputFolder = outputFolder;
            _valuesFile = valuesFile ?? DealPlanPreview.ValuesFileBeside(planPath);
            _openItems.Clear();
            _restoredAt = null;
            if (string.IsNullOrEmpty(_outputFolder) && !string.IsNullOrEmpty(planPath))
            {
                // The default folder depends on the plan's "game", so read it before checking
                string game = null;
                try { if (BuildPlan.DealJson.Parse(File.ReadAllText(Path.GetFullPath(planPath))) is BuildPlan.DealJson.Obj plan && plan.TryGetValue("game", out var g)) game = g as string; }
                catch (Exception) { /* the check reports a broken file */ }
                _outputFolder = DealPlanPreview.DefaultOutputFolder(planPath, game);
            }
            Refresh();
        }

        /// <summary> Checks the plan again (after the plan file, the output folder or the project changed). </summary>
        public void Refresh()
        {
            _applied = false;
            _preview = string.IsNullOrEmpty(_planPath) ? null : DealPlanPreview.OfFile(_planPath, _outputFolder, _valuesFile);
            Build();
        }

        /// <summary> Shows a preview made elsewhere (a holder that checked the plan itself). Apply reads the plan from its file. </summary>
        public void ShowPreview(DealPlanPreview preview)
        {
            _applied = false;
            _preview = preview;
            _planPath = preview?.PlanPath;
            _outputFolder = preview?.OutputFolder;
            _valuesFile = preview?.ValuesFile;
            _openItems.Clear();
            Build();
        }

        /// <summary> Takes the plan's named values from <paramref name="valuesFile"/>; null or empty for none. </summary>
        public void SetValuesFile(string valuesFile)
        {
            _valuesFile = string.IsNullOrEmpty(valuesFile) ? null : valuesFile.Replace('\\', '/');
            Refresh();
        }

        public void SetOutputFolder(string folder)
        {
            _outputFolder = DealPlanPreview.NormalizeFolder(folder);
            Refresh();
        }

        /// <summary> Shows or hides the item list. </summary>
        public void ShowItems(bool open)
        {
            _itemsOpen = open;
            Build();
        }

        /// <summary> Opens or closes one item's values. </summary>
        public void ToggleItem(string id)
        {
            if (!_openItems.Remove(id)) _openItems.Add(id);
            Build();
        }

        /// <summary> Applies the plan as previewed. Does nothing when the card says it cannot be applied. </summary>
        public void ApplyNow()
        {
            if (_preview == null || !_preview.CanApply || _applying || _applied) return;
            string json;
            try { json = File.ReadAllText(Path.GetFullPath(_planPath)); }
            catch (Exception e)
            {
                Debug.LogWarning("DEAL Build Plan: the plan file cannot be read: " + e.Message);
                Refresh();
                return;
            }

            _applying = true;
            _restoredAt = null;
            _confirmingRestore = false;
            _application = new DealPlanApplication { PlanPath = _planPath, OutputFolder = _outputFolder };
            Build();
            try
            {
                var shown = _application;
                _application = DealPlanApplication.Apply(json, DealPlanPreview.OptionsFor(_planPath, _outputFolder, _valuesFile, out _), _planPath, line =>
                {
                    shown.Lines.Add(line);
                    if (_progress != null)
                    {
                        _progress.Add(LineRow(line, _progressCount++));
                        _progressScroll.scrollOffset = new Vector2(0, float.MaxValue);
                    }
                    if (line.IsFile) EditorUtility.DisplayProgressBar(Say("Applying the plan", "套用計畫"), Path.GetFileName(line.Path), Math.Min(1f, _progressCount / (float)Math.Max(1, _preview.Items.Count)));
                    RepaintNow?.Invoke();
                    LineAdded?.Invoke(line);
                });
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                _applying = false;
                _progressCount = 0;
            }
            // What the card shows next is checked against the project as it is now
            _applied = _application != null && _application.Succeeded;
            _preview = DealPlanPreview.OfFile(_planPath, _outputFolder, _valuesFile);
            Build();
        }

        private int _progressCount;

        /// <summary>
        /// Restores the output folder from the restore point. When files were changed by hand since the apply, the
        /// card first names them and waits for <paramref name="confirmed"/>.
        /// </summary>
        public void RestoreNow(bool confirmed = false)
        {
            if (_application == null || !_application.CanRestore) return;
            if (!confirmed)
            {
                _changedByHand = _application.ChangedSinceApply();
                if (_changedByHand.Count > 0)
                {
                    _confirmingRestore = true;
                    Build();
                    return;
                }
            }
            string when = TimeOf(_application);
            _application.Restore();
            _application = null;
            _confirmingRestore = false;
            _changedByHand = null;
            _restoredAt = when;
            Refresh();
        }

        public void CancelRestore()
        {
            _confirmingRestore = false;
            _changedByHand = null;
            Build();
        }

        // ── building ──

        private string Say(string english, string chinese) => _chinese ? chinese : english;

        private void Build()
        {
            Clear();
            if (string.IsNullOrEmpty(_planPath))
            {
                var empty = DealUi.Stack(
                    DealUi.Text(Say("A build plan is one file that lists the assets a game is made of and the value of each field. This window checks a plan before anything is written: what it will create, which files that exist now it will change, and any problem in it. Nothing changes until you press Apply, and an apply can be undone.",
                        "建置計畫是一份檔案，列出一款遊戲由哪些資產組成、每個欄位的值。這個視窗在寫入任何東西之前先檢查計畫：會新增什麼、會改到哪些現有的檔、計畫裡有沒有問題。按「套用」之前什麼都不會變，套用之後也可以還原。")),
                    DealUi.Notice(Say("Open a plan file (.json) with Open…, or drag one here from the Project window.",
                        "用「開啟…」選一份計畫檔（.json），或從專案視窗把它拖進來。")));
                empty.name = "plan-empty";
                Add(empty);
                AddRestore(this);
                return;
            }

            string title = Say("Build plan", "建置計畫") + (string.IsNullOrEmpty(_preview?.Game) ? "" : " · " + _preview.Game);
            var card = DealUi.Card(title);
            card.name = "plan-card-body";
            Add(card);

            if (!string.IsNullOrEmpty(_preview?.Summary))
            {
                var summary = DealUi.Text(_preview.Summary, DealTextStyle.Secondary);
                summary.AddToClassList("deal-plan__summary");
                card.Add(summary);
            }
            card.Add(Line(Say("Plan file", "計畫檔"), _planPath));
            card.Add(OutputRow());
            card.Add(ValuesRow());

            if (_preview != null)
            {
                card.Add(Facts(_preview));
                AddMissingValues(card, _preview);
                AddProblems(card, _preview);
                AddNotes(card, _preview);
                card.Add(Actions(_preview));
            }
            // What the apply is doing and the way back stay in view, above the (long) item list
            AddProgress(card);
            AddRestore(card);
            if (_preview != null && _itemsOpen && _preview.Items.Count > 0) card.Add(Items(_preview));
        }

        private VisualElement Line(string label, string value)
        {
            var row = new VisualElement();
            row.AddToClassList("deal-plan__line");
            row.Add(DealUi.Text(label, DealTextStyle.Label));
            var text = DealUi.Text(value, DealTextStyle.Secondary);
            text.AddToClassList("deal-plan__path");
            row.Add(text);
            return row;
        }

        private VisualElement OutputRow()
        {
            var row = new VisualElement();
            row.AddToClassList("deal-plan__line");
            row.Add(DealUi.Text(Say("Output folder", "輸出資料夾"), DealTextStyle.Label));
            var line = new VisualElement();
            line.AddToClassList("deal-plan__output");
            var field = new TextField { value = _outputFolder ?? "", isDelayed = true };
            field.name = "plan-output-field";
            field.AddToClassList("deal-plan__output-field");
            field.RegisterValueChangedCallback(e => SetOutputFolder(e.newValue));
            line.Add(field);
            var choose = DealUi.Button(Say("Choose…", "選擇…"), ChooseFolder, DealButtonWeight.Quiet);
            choose.name = "plan-output-choose";
            line.Add(choose);
            row.Add(line);
            return row;
        }

        private VisualElement ValuesRow()
        {
            var row = new VisualElement();
            row.name = "plan-values";
            row.AddToClassList("deal-plan__line");
            row.Add(DealUi.Text(Say("Named values file", "具名值檔"), DealTextStyle.Label));
            var line = new VisualElement();
            line.AddToClassList("deal-plan__output");
            var field = new TextField { value = _valuesFile ?? "", isDelayed = true };
            field.name = "plan-values-field";
            field.AddToClassList("deal-plan__output-field");
            field.RegisterValueChangedCallback(e => SetValuesFile(e.newValue));
            line.Add(field);
            var choose = DealUi.Button(Say("Choose…", "選擇…"), ChooseValuesFile, DealButtonWeight.Quiet);
            choose.name = "plan-values-choose";
            line.Add(choose);
            if (!string.IsNullOrEmpty(_valuesFile))
            {
                var clear = DealUi.Button(Say("None", "不用"), () => SetValuesFile(null), DealButtonWeight.Quiet);
                clear.name = "plan-values-clear";
                line.Add(clear);
            }
            row.Add(line);
            if (_preview != null)
            {
                int replaced = _preview.GivenValues.Count(v => _preview.PlanValues.Contains(v));
                string said = _preview.GivenValues.Count == 0
                    ? Say($"The plan gives {_preview.PlanValues.Count} named value(s) itself; none come from outside.", $"計畫自己給了 {_preview.PlanValues.Count} 個具名值；沒有從外面給的值。")
                    : Say($"The plan gives {_preview.PlanValues.Count} named value(s) itself; the file gives {_preview.GivenValues.Count} ({replaced} of them replace the plan's own).",
                        $"計畫自己給了 {_preview.PlanValues.Count} 個具名值；值檔給了 {_preview.GivenValues.Count} 個（其中 {replaced} 個取代計畫自己的）。");
                var text = DealUi.Text(said, DealTextStyle.Secondary);
                text.name = "plan-values-summary";
                row.Add(text);
            }
            return row;
        }

        private void ChooseValuesFile()
        {
            string start = !string.IsNullOrEmpty(_valuesFile) ? Path.GetDirectoryName(_valuesFile) : string.IsNullOrEmpty(_planPath) ? "Assets" : Path.GetDirectoryName(_planPath);
            string picked = EditorUtility.OpenFilePanel(Say("Named values file", "具名值檔"), start, "json");
            if (string.IsNullOrEmpty(picked)) return;
            string project = Path.GetFullPath(".").Replace('\\', '/');
            picked = picked.Replace('\\', '/');
            if (picked.StartsWith(project + "/", StringComparison.OrdinalIgnoreCase)) picked = picked.Substring(project.Length + 1);
            SetValuesFile(picked);
        }

        private void ChooseFolder()
        {
            string start = Directory.Exists(_outputFolder ?? "") ? _outputFolder : "Assets";
            string picked = EditorUtility.OpenFolderPanel(Say("Output folder", "輸出資料夾"), start, "");
            if (string.IsNullOrEmpty(picked)) return;
            string project = Path.GetFullPath(".").Replace('\\', '/');
            picked = picked.Replace('\\', '/');
            if (picked.StartsWith(project + "/", StringComparison.OrdinalIgnoreCase)) picked = picked.Substring(project.Length + 1);
            SetOutputFolder(picked);
        }

        // ── the four numbers ──

        private VisualElement Facts(DealPlanPreview preview)
        {
            var facts = new VisualElement();
            facts.name = "plan-facts";
            facts.AddToClassList("deal-plan__facts");
            if (preview.Problems.Count > 0 || preview.MissingValues.Count > 0)
            {
                facts.Add(Fact(preview.Problems.Count > 0
                    ? Say("The numbers are worked out once the plan has no problems.", "計畫沒有問題之後才算得出這些數字。")
                    : Say("The numbers are worked out once every named value is given.", "每個具名值都有了之後，才算得出這些數字。"), null, "plan-fact-pending"));
                return facts;
            }

            // 1. New assets by kind
            string kinds = string.Join(Say(", ", "、"), Enum.GetValues(typeof(DealPlanAssetKind)).Cast<DealPlanAssetKind>()
                .Where(k => preview.NewByKind.TryGetValue(k, out int n) && n > 0)
                .Select(k => KindName(k) + " " + preview.NewByKind[k]));
            facts.Add(Fact(preview.NewFiles == 0
                    ? Say("Creates no new asset", "不新增資產")
                    : Say($"Creates {preview.NewFiles} asset{(preview.NewFiles == 1 ? "" : "s")}: {kinds}", $"新增 {preview.NewFiles} 個資產：{kinds}"),
                null, "plan-fact-new"));

            // 2. Scenes: a plan makes none, and says so rather than "0"
            facts.Add(Fact(Say("This plan does not make scenes", "這份計畫不建場景"), null, "plan-fact-scenes"));

            // 3. Existing files
            int changed = preview.ChangedFiles.Count;
            string same = preview.UnchangedFiles > 0
                ? Say($" ({preview.UnchangedFiles} more already hold what the plan says)", $"（另有 {preview.UnchangedFiles} 個已存在、內容相同）")
                : "";
            facts.Add(Fact(Say($"Changes existing files: {changed}", $"修改既有檔案：{changed} 個") + same,
                changed > 0 ? "deal-plan__fact--changes" : null, "plan-fact-changes"));

            // 4. Paid blocks
            string paid;
            if (preview.BlockTypes.Count == 0) paid = Say("Paid blocks: none (the plan uses no block)", "用到付費積木：0 塊（計畫沒有用到積木）");
            else if (preview.PaidBlocks == null)
                paid = Say($"Paid blocks: cannot tell ({preview.BlockTypes.Count} kinds of block used; {UnknownReason(preview.EditionsUnknownReason)})",
                    $"用到付費積木：無法判斷（用到 {preview.BlockTypes.Count} 種積木；{UnknownReason(preview.EditionsUnknownReason)}）");
            else if (preview.PaidBlocks.Count == 0)
                paid = Say($"Paid blocks: 0 (of {preview.BlockTypes.Count} kinds of block used)", $"用到付費積木：0 塊（共用到 {preview.BlockTypes.Count} 種積木）");
            else
                paid = Say($"Paid blocks: {preview.PaidBlocks.Count} ({string.Join(", ", preview.PaidBlocks)})",
                    $"用到付費積木：{preview.PaidBlocks.Count} 塊（{string.Join("、", preview.PaidBlocks)}）");
            facts.Add(Fact(paid, preview.PaidBlocks != null && preview.PaidBlocks.Count > 0 ? "deal-plan__fact--paid" : null, "plan-fact-paid"));
            return facts;
        }

        private string UnknownReason(DealBlockEditions.Unknown reason) => reason switch
        {
            DealBlockEditions.Unknown.NoList => Say("nothing in this project says which blocks are paid", "這個專案裡沒有記下哪些積木屬於付費版"),
            DealBlockEditions.Unknown.ScriptNotFound => Say("a block's script was not found", "找不到某塊積木的程式檔"),
            _ => "",
        };

        private Label Fact(string text, string extraClass, string elementName)
        {
            var label = DealUi.Text(text);
            label.name = elementName;
            label.AddToClassList("deal-plan__fact");
            if (extraClass != null) label.AddToClassList(extraClass);
            return label;
        }

        private string KindName(DealPlanAssetKind kind) => kind switch
        {
            DealPlanAssetKind.Flow => Say("flow", "流程"),
            DealPlanAssetKind.State => Say("states", "狀態"),
            DealPlanAssetKind.Block => Say("blocks", "積木"),
            DealPlanAssetKind.Card => Say("cards", "卡片"),
            DealPlanAssetKind.CardSource => Say("card sources", "牌堆來源"),
            DealPlanAssetKind.CardTrait => Say("card traits", "卡片特性"),
            DealPlanAssetKind.Definition => Say("game definition", "遊戲定義"),
            _ => Say("other data", "其他資料"),
        };

        // ── problems and notes ──

        private void AddProblems(VisualElement card, DealPlanPreview preview)
        {
            if (preview.Problems.Count == 0) return;
            var box = new VisualElement();
            box.name = "plan-problems";
            box.AddToClassList("deal-stack");
            box.Add(DealUi.SectionLabel(Say($"Problems in the plan: {preview.Problems.Count}", $"計畫裡的問題：{preview.Problems.Count} 個")));
            int shown = _problemsOpen ? preview.Problems.Count : Math.Min(ProblemsShown, preview.Problems.Count);
            for (int i = 0; i < shown; i++) box.Add(DealUi.Notice(preview.Problems[i], DealNoticeKind.Problem));
            if (shown < preview.Problems.Count)
                box.Add(DealUi.Chips(DealUi.MoreChip(Say($"+{preview.Problems.Count - shown} more", $"還有 {preview.Problems.Count - shown} 個"), () => { _problemsOpen = true; Build(); })));
            card.Add(box);
        }

        private void AddMissingValues(VisualElement card, DealPlanPreview preview)
        {
            if (preview.MissingValues.Count == 0) return;
            var box = new VisualElement();
            box.name = "plan-missing-values";
            box.AddToClassList("deal-stack");
            box.Add(DealUi.SectionLabel(Say($"Named values not given: {preview.MissingValues.Count}", $"沒有給值的具名值：{preview.MissingValues.Count} 個")));
            string names = string.Join(Say(", ", "、"), preview.MissingValues);
            box.Add(DealUi.Notice(Say($"The plan uses {names} but does not give them a value itself: it expects them from whoever applies it. This is not a mistake in the plan. Choose a named values file above that gives them.",
                $"計畫用到 {names}，但計畫本身沒有給它們值：它要由套用的人從外面給。這不是計畫寫錯。請在上面的「具名值檔」選一份有這些名字的檔。")));
            card.Add(box);
        }

        private void AddNotes(VisualElement card, DealPlanPreview preview)
        {
            var notes = new List<string>(preview.Warnings);
            if (preview.NotInPlan.Count > 0)
                notes.Add(Say($"{preview.NotInPlan.Count} asset file(s) in the output folder are not in the plan; applying leaves them alone.",
                    $"輸出資料夾裡有 {preview.NotInPlan.Count} 個資產檔不在計畫裡，套用時不會動它們。"));
            if (notes.Count == 0) return;
            var box = new VisualElement();
            box.name = "plan-notes";
            box.AddToClassList("deal-stack");
            foreach (string note in notes) box.Add(DealUi.Notice(note));
            card.Add(box);
        }

        // ── review, apply ──

        private VisualElement Actions(DealPlanPreview preview)
        {
            var row = DealUi.Row();
            row.AddToClassList("deal-plan__actions");
            if (preview.Items.Count > 0)
            {
                var review = DealUi.Button(_itemsOpen ? Say("Hide items", "收起清單") : Say("Review items", "逐項檢視"), () => ShowItems(!_itemsOpen));
                review.name = "plan-review";
                row.Add(review);
            }
            var apply = DealUi.Button(_applied ? Say("Applied", "已套用") : Say("Apply", "套用"), ApplyNow, DealButtonWeight.Primary);
            apply.name = "plan-apply";
            apply.SetEnabled(preview.CanApply && !_applying && !_applied);
            row.Add(apply);

            var why = DealUi.Text(_applied
                    ? Say("Applied. To apply it again, check the plan again (Check again) or open another plan.", "已套用。要再套用一次，請先重新檢查計畫（「重新檢查」）或開另一份計畫。")
                    : WhyNot(preview), preview.CanApply ? DealTextStyle.Secondary : DealTextStyle.Body);
            why.name = "plan-apply-note";
            why.AddToClassList("deal-plan__why");
            if (!preview.CanApply) why.AddToClassList("deal-plan__why--blocked");

            var box = DealUi.Stack(row, why);
            return box;
        }

        private string WhyNot(DealPlanPreview preview) => preview.Blocker switch
        {
            DealPlanBlocker.None => Say("A restore point is saved before anything is written.", "套用前會先存還原點。"),
            DealPlanBlocker.Problems => Say("Apply is off while the plan has problems: with any problem, nothing would be written. Fix the plan file and it is checked again when you open it.",
                "計畫有問題時不能套用：只要有一個問題，就什麼都不會寫。改好計畫檔再開一次，會重新檢查。"),
            DealPlanBlocker.MissingValues => Say("Apply is off until every named value the plan uses is given.", "計畫用到的具名值都有了之前不能套用。"),
            DealPlanBlocker.NoOutputFolder => Say("Apply is off until an output folder is chosen.", "選好輸出資料夾之前不能套用。"),
            DealPlanBlocker.OutputOutsideAssets => Say("Apply is off: the output folder has to be inside Assets.", "不能套用：輸出資料夾必須在 Assets 裡面。"),
            _ => Say("Apply is off: the plan is empty.", "不能套用：計畫是空的。"),
        };

        // ── items ──

        private VisualElement Items(DealPlanPreview preview)
        {
            var list = new VisualElement();
            list.name = "plan-items";
            list.AddToClassList("deal-stack");
            foreach (var group in new[]
                     {
                         (changes: new[] { DealPlanChange.Replaced, DealPlanChange.Changed }, title: Say("Changes files that exist now", "會改到既有檔案")),
                         (changes: new[] { DealPlanChange.New }, title: Say("New", "新增")),
                         (changes: new[] { DealPlanChange.Unchanged }, title: Say("Already as planned (written again, nothing changes)", "已經和計畫相同（會重寫，內容不變）")),
                     })
            {
                var items = preview.Items.Where(i => group.changes.Contains(i.Change)).ToList();
                if (items.Count == 0) continue;
                list.Add(DealUi.SectionLabel($"{group.title} · {items.Count}"));
                foreach (var item in items) list.Add(ItemRow(item));
            }
            return list;
        }

        private VisualElement ItemRow(DealPlanItem item)
        {
            bool open = _openItems.Contains(item.Id);
            var head = new VisualElement();
            head.AddToClassList("deal-plan__item-head");
            head.Add(ChangeTag(item.Change));
            var id = DealUi.Text(item.Id);
            id.AddToClassList("deal-plan__item-id");
            head.Add(id);
            head.Add(DealUi.Text(item.IsPart ? Say($"{item.Type}, inside {Path.GetFileName(item.Path)}", $"{item.Type}，在 {Path.GetFileName(item.Path)} 裡") : item.Type, DealTextStyle.Secondary));

            var row = DealUi.ListRow(() => ToggleItem(item.Id), head);
            row.name = "plan-item-" + item.Id;
            row.AddToClassList("deal-plan__item");
            if (item.TouchesExistingFile) row.AddToClassList("deal-plan__item--changes");
            DealUi.SelectListRow(row, open);
            if (!open) return row;

            var body = new VisualElement();
            body.AddToClassList("deal-plan__item-body");
            body.Add(Line(Say("File", "檔案"), item.Path));
            if (!string.IsNullOrEmpty(item.Sentence)) body.Add(DealUi.Text(item.Sentence, DealTextStyle.Secondary));
            if (item.Change == DealPlanChange.Replaced)
                body.Add(DealUi.Notice(Say("A file of another type is at this path. Applying deletes it and makes a new one; whatever pointed at the old file no longer does.",
                    "這個位置現在是另一種檔案。套用會刪掉它、建一個新的；原本指向舊檔的東西會斷掉。"), DealNoticeKind.Problem));

            if (item.Change == DealPlanChange.Changed)
            {
                body.Add(DealUi.Text(Say($"Values that change: {item.Differences.Count}", $"會改變的欄位：{item.Differences.Count} 個"), DealTextStyle.Label));
                body.Add(FieldList(item.Differences, true));
            }
            else
            {
                body.Add(DealUi.Text(Say($"Values: {item.Fields.Count}", $"欄位：{item.Fields.Count} 個"), DealTextStyle.Label));
                body.Add(FieldList(item.Fields, false));
            }
            var stack = DealUi.Stack(row, body);
            stack.AddToClassList("deal-plan__item-open");
            return stack;
        }

        private VisualElement ChangeTag(DealPlanChange change) => change switch
        {
            DealPlanChange.Changed => DealUi.Tag(Say("changes", "修改"), DealTagKind.Problem),
            DealPlanChange.Replaced => DealUi.Tag(Say("replaces", "取代"), DealTagKind.Problem),
            DealPlanChange.New => DealUi.Tag(Say("new", "新增"), DealTagKind.Flow),
            _ => DealUi.Tag(Say("same", "相同"), DealTagKind.Neutral),
        };

        private VisualElement FieldList(List<DealPlanField> fields, bool differences)
        {
            var list = new VisualElement();
            list.AddToClassList("deal-plan__fields");
            int shown = Math.Min(FieldsShown, fields.Count);
            for (int i = 0; i < shown; i++)
            {
                var field = fields[i];
                string name = field.Name == DealPlanPreview.Say.PartAdded ? Say("part added", "新增部件")
                    : field.Name == DealPlanPreview.Say.PartRemoved ? Say("part removed", "移除部件")
                    : field.Name;
                var row = new VisualElement();
                row.AddToClassList("deal-plan__field");
                row.Add(DealUi.Text(name, DealTextStyle.Secondary));
                var value = new VisualElement();
                value.AddToClassList("deal-plan__field-value");
                if (differences)
                {
                    var before = DealUi.Text(Short(field.Before ?? Say("(none)", "（沒有）")));
                    before.AddToClassList("deal-plan__before");
                    value.Add(before);
                    value.Add(DealUi.Text("→", DealTextStyle.Secondary));
                    var after = DealUi.Text(Short(field.Value ?? Say("(removed)", "（移除）")));
                    after.AddToClassList("deal-plan__after");
                    value.Add(after);
                }
                else value.Add(DealUi.Text(Short(field.Value)));
                row.Add(value);
                list.Add(row);
            }
            if (shown < fields.Count)
                list.Add(DealUi.Text(Say($"…and {fields.Count - shown} more", $"…還有 {fields.Count - shown} 個"), DealTextStyle.Secondary));
            return list;
        }

        private static string Short(string text) => text == null ? "" : text.Length <= 120 ? text : text.Substring(0, 117) + "…";

        // ── progress, result, restore ──

        private void AddProgress(VisualElement card)
        {
            _progress = null;
            if (_application == null || (!_applying && _application.Lines.Count == 0 && _application.Failure == null)) return;
            var box = new VisualElement();
            box.name = "plan-progress";
            box.AddToClassList("deal-stack");
            box.Add(DealUi.SectionLabel(_applying ? Say("Applying", "執行中")
                : _application.Succeeded ? Say("Applied", "已套用")
                : Say("Stopped", "停下來了")));
            if (!_applying)
            {
                if (_application.Succeeded)
                {
                    var done = DealUi.Notice(Say($"Done: {_application.Created} file(s) created, {_application.Updated} updated in place. Click a line to show its asset in the Project window.",
                        $"完成：建立 {_application.Created} 個檔、原地更新 {_application.Updated} 個。點一行可以在專案視窗標出那個資產。"), DealNoticeKind.Ok);
                    done.name = "plan-result";
                    box.Add(done);
                }
                else
                {
                    int files = _application.Lines.Where(l => l.IsFile).Select(l => l.Path).Distinct().Count();
                    var stopped = DealUi.Notice(Say($"The apply stopped: {_application.Failure}\nDone before it stopped: {files} file(s), listed below. Nothing was tried again. Restore puts the output folder back as it was before.",
                        $"套用到一半停下來了：{_application.Failure}\n停下來之前已經做了：{files} 個檔，列在下面。沒有自動重試。按「還原」會把輸出資料夾放回套用前的樣子。"), DealNoticeKind.Problem);
                    stopped.name = "plan-result";
                    box.Add(stopped);
                }
            }
            // One line per step in a box of its own height, newest line kept in view while the apply runs
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.name = "plan-lines-scroll";
            scroll.AddToClassList("deal-plan__lines-scroll");
            var lines = scroll.contentContainer;
            lines.name = "plan-lines";
            lines.AddToClassList("deal-plan__lines");
            for (int i = 0; i < _application.Lines.Count; i++) lines.Add(LineRow(_application.Lines[i], i));
            box.Add(scroll);
            _progress = lines;
            _progressScroll = scroll;
            card.Add(box);
        }

        private VisualElement LineRow(DealPlanLine line, int index)
        {
            string text;
            switch (line.What)
            {
                case "create": text = Say("Created ", "建立 ") + Relative(line.Path) + (line.Id.Contains("/") && IsPartLine(line) ? Say($" (part {line.Id})", $"（部件 {line.Id}）") : ""); break;
                case "update": text = Say("Updated ", "更新 ") + Relative(line.Path) + (line.Id.Contains("/") && IsPartLine(line) ? Say($" (part {line.Id})", $"（部件 {line.Id}）") : ""); break;
                case "fields": text = Say("Filling in every value", "填入所有欄位"); break;
                case "flow": text = Say("Checking the flow", "檢查流程"); break;
                case "save": text = Say("Saving", "存檔"); break;
                default: text = line.What; break;
            }
            Action ping = null;
            if (line.IsFile) ping = () =>
            {
                var asset = AssetDatabase.LoadMainAssetAtPath(line.Path);
                if (asset != null) EditorGUIUtility.PingObject(asset);
            };
            var row = DealUi.ListRow(ping, DealUi.ListNumber((index + 1).ToString()), DealUi.Text(text));
            row.AddToClassList("deal-plan__line-row");
            if (line.IsFile) row.AddToClassList("deal-plan__line-row--file");
            return row;
        }

        /// <summary> A line written for an object inside another asset's file: its file was written by an earlier line. </summary>
        private bool IsPartLine(DealPlanLine line)
        {
            var lines = _application?.Lines;
            if (lines == null) return false;
            int at = lines.IndexOf(line);
            for (int i = 0; i < (at < 0 ? lines.Count : at); i++)
                if (lines[i].IsFile && lines[i].Path == line.Path) return true;
            return false;
        }

        private string Relative(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string folder = _application?.OutputFolder ?? _outputFolder ?? "";
            return folder.Length > 0 && path.StartsWith(folder + "/", StringComparison.Ordinal) ? path.Substring(folder.Length + 1) : path;
        }

        private string TimeOf(DealPlanApplication run)
        {
            var at = run.RestorePointTaken;
            if (at == null) return run.RestorePointTime;
            return at.Value.Date == DateTime.Today ? at.Value.ToString("HH:mm:ss") : at.Value.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private void AddRestore(VisualElement card)
        {
            if (_restoredAt != null)
            {
                var restored = DealUi.Notice(Say($"Restored: the output folder is back as it was before the apply ({_restoredAt}).",
                    $"已還原：輸出資料夾回到套用前的樣子（{_restoredAt}）。"), DealNoticeKind.Ok);
                restored.name = "plan-restored";
                card.Add(restored);
            }
            if (_application == null || !_application.CanRestore || _applying) return;

            var box = new VisualElement();
            box.name = "plan-restore-box";
            box.AddToClassList("deal-stack");
            box.Add(DealUi.SectionLabel(Say("Restore", "還原")));
            var row = DealUi.Row();
            var point = DealUi.Text(Say($"Restore point: before applying, {TimeOf(_application)}", $"還原點：套用前 {TimeOf(_application)}"));
            point.name = "plan-restore-point";
            row.Add(point);
            var restore = DealUi.Button(Say("Restore", "還原"), () => RestoreNow(), _application.Succeeded ? DealButtonWeight.Secondary : DealButtonWeight.Primary);
            restore.name = "plan-restore";
            restore.SetEnabled(!_confirmingRestore);
            row.Add(restore);
            box.Add(row);
            box.Add(DealUi.Text(Say($"Puts {_application.OutputFolder} back exactly as it was: files the apply made are deleted, files it changed get their old content.",
                $"把 {_application.OutputFolder} 放回原樣：套用新增的檔刪掉，改過的檔放回原本的內容。"), DealTextStyle.Secondary));

            if (_confirmingRestore && _changedByHand != null)
            {
                var ask = new VisualElement();
                ask.name = "plan-restore-confirm";
                ask.AddToClassList("deal-stack");
                ask.Add(DealUi.Notice(Say($"{_changedByHand.Count} file(s) in the output folder changed after the apply. Restoring throws these changes away:",
                    $"套用之後，輸出資料夾裡有 {_changedByHand.Count} 個檔被改過。還原會把這些改動丟掉："), DealNoticeKind.Problem));
                foreach (string path in _changedByHand.Take(12)) ask.Add(DealUi.Text(Relative(path), DealTextStyle.Secondary));
                if (_changedByHand.Count > 12) ask.Add(DealUi.Text(Say($"…and {_changedByHand.Count - 12} more", $"…還有 {_changedByHand.Count - 12} 個"), DealTextStyle.Secondary));
                var yes = DealUi.Button(Say("Restore anyway", "仍然還原"), () => RestoreNow(confirmed: true), DealButtonWeight.Primary);
                yes.name = "plan-restore-anyway";
                var no = DealUi.Button(Say("Keep my changes", "保留我的改動"), CancelRestore);
                no.name = "plan-restore-cancel";
                ask.Add(DealUi.Row(yes, no));
                box.Add(ask);
                // the question is asked where the button was pressed; make sure its answers are in view
                EventCallback<GeometryChangedEvent> show = null;
                show = _ =>
                {
                    ask.UnregisterCallback(show);
                    ask.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(ask);
                };
                ask.RegisterCallback(show);
            }
            card.Add(box);
        }

        private static StyleSheet FindStyleSheet()
        {
            foreach (string guid in AssetDatabase.FindAssets("DealPlanCard t:StyleSheet"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == "DealPlanCard") return AssetDatabase.LoadAssetAtPath<StyleSheet>(path);
            }
            return null;
        }
    }
}
