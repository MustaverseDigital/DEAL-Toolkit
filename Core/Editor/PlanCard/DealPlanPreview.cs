using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.EditorTools.BuildPlan;
using Mustaverse.DEAL.FSM;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mustaverse.DEAL.EditorTools.PlanCard
{
    /// <summary> What a plan does to one asset. </summary>
    public enum DealPlanChange
    {
        /// <summary> The file is not there yet; applying creates it. </summary>
        New,
        /// <summary> The file is there with the same type; applying overwrites some of its values in place (it keeps its identity). </summary>
        Changed,
        /// <summary> The file is there and already holds exactly what the plan says. </summary>
        Unchanged,
        /// <summary> A file of another type is at that path; applying deletes it and makes a new one (whatever pointed at it no longer does). </summary>
        Replaced,
    }

    /// <summary> The kinds of asset a plan makes, in the order the card lists them. </summary>
    public enum DealPlanAssetKind
    {
        Flow,
        State,
        Block,
        Card,
        CardSource,
        CardTrait,
        Definition,
        Other,
    }

    /// <summary> One stored value of an asset: where it is, and its value as text. </summary>
    public sealed class DealPlanField
    {
        public string Name;
        public string Value;
        /// <summary> For a changed asset: the value on disk now. Null when the field is new. </summary>
        public string Before;
    }

    /// <summary> One asset the plan makes (or a part inside one). </summary>
    public sealed class DealPlanItem
    {
        public string Id;
        public string Type;
        public DealPlanAssetKind Kind;
        /// <summary> Project path of the file; for a part, the file that holds it. </summary>
        public string Path;
        /// <summary> True for an object stored inside another asset's file (a dialog's option). </summary>
        public bool IsPart;
        public DealPlanChange Change;
        /// <summary> What the block does as configured; empty for data that is not a block. </summary>
        public string Sentence;
        /// <summary> Every stored value as the plan makes it. </summary>
        public readonly List<DealPlanField> Fields = new List<DealPlanField>();
        /// <summary> For <see cref="DealPlanChange.Changed"/>: only the values that differ, with what they were. </summary>
        public readonly List<DealPlanField> Differences = new List<DealPlanField>();
        /// <summary> True when the asset is a block (it has a plain-language sentence of its own). </summary>
        public bool IsBlock;
        /// <summary> Project path of the script that declares the asset's type, when it could be found. </summary>
        public string ScriptPath;

        /// <summary> True when applying writes into a file that exists now (a changed or replaced file, or a changed part inside one). </summary>
        public bool TouchesExistingFile => Change == DealPlanChange.Changed || Change == DealPlanChange.Replaced;
    }

    /// <summary> Why a previewed plan cannot be applied. </summary>
    public enum DealPlanBlocker
    {
        None,
        NoPlan,
        Problems,
        /// <summary> The plan uses named values that neither the plan nor the values file gives. </summary>
        MissingValues,
        NoOutputFolder,
        OutputOutsideAssets,
    }

    /// <summary>
    /// What applying a build plan would do, worked out without changing anything: the executor's check builds
    /// every asset in memory, and each one is compared with the file that is on disk now, value by value.
    /// This is what the plan card shows before anyone presses Apply.
    /// </summary>
    public sealed class DealPlanPreview
    {
        /// <summary> A plan never makes a scene (format 1 covers the rules, not the table scene). Shown as such, not as "0 scenes". </summary>
        public const bool MakesScenes = false;

        public string PlanPath;
        public string Game;
        public string Summary;
        public string OutputFolder;
        /// <summary> The file the named values come from (its values replace the plan's own); null when none. </summary>
        public string ValuesFile;
        /// <summary> Names the plan gives a value itself, in its "values". </summary>
        public readonly List<string> PlanValues = new List<string>();
        /// <summary> Names given from outside (the values file). </summary>
        public readonly List<string> GivenValues = new List<string>();
        /// <summary>
        /// Names the plan uses ("$Name") that neither the plan nor the values file gives. Kept apart from
        /// <see cref="Problems"/>: the plan is not wrong, it expects them from outside.
        /// </summary>
        public readonly List<string> MissingValues = new List<string>();
        /// <summary> Mistakes in the plan, as the executor reports them. With any, nothing can be applied. </summary>
        public readonly List<string> Problems = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        /// <summary> Every asset and part, files that change first, then new ones, then those already as planned. </summary>
        public readonly List<DealPlanItem> Items = new List<DealPlanItem>();
        /// <summary> Asset files in the output folder that the plan does not mention; applying leaves them alone. </summary>
        public readonly List<string> NotInPlan = new List<string>();

        /// <summary> New files by kind (parts are inside a file and are not counted). </summary>
        public readonly Dictionary<DealPlanAssetKind, int> NewByKind = new Dictionary<DealPlanAssetKind, int>();
        public int NewFiles => NewByKind.Values.Sum();
        /// <summary> Files that exist now and that applying would write different values into, or replace. </summary>
        public readonly List<string> ChangedFiles = new List<string>();
        /// <summary> Files that exist now and already hold what the plan says. </summary>
        public int UnchangedFiles;

        /// <summary> Every block type the plan uses, by name. </summary>
        public readonly List<string> BlockTypes = new List<string>();
        /// <summary> Paid-edition block types among <see cref="BlockTypes"/>; null when it cannot be told (see <see cref="EditionsUnknownReason"/>). </summary>
        public List<string> PaidBlocks;
        /// <summary> Why <see cref="PaidBlocks"/> is null. </summary>
        public DealBlockEditions.Unknown EditionsUnknownReason;

        public DealPlanBlocker Blocker
        {
            get
            {
                if (Problems.Count > 0) return DealPlanBlocker.Problems;
                if (MissingValues.Count > 0) return DealPlanBlocker.MissingValues;
                if (Items.Count == 0) return DealPlanBlocker.NoPlan;
                if (string.IsNullOrEmpty(OutputFolder)) return DealPlanBlocker.NoOutputFolder;
                if (!(OutputFolder == "Assets" || OutputFolder.StartsWith("Assets/", StringComparison.Ordinal))) return DealPlanBlocker.OutputOutsideAssets;
                return DealPlanBlocker.None;
            }
        }

        public bool CanApply => Blocker == DealPlanBlocker.None;

        /// <summary> Every file applying would write: new, changed, replaced, and those already as planned (they are written again). </summary>
        public IEnumerable<string> FilesWritten => Items.Where(i => !i.IsPart).Select(i => i.Path).Distinct(StringComparer.Ordinal);

        // ── Making one ─────────────────────────────────────────────────────────────

        /// <summary> Reads a plan file and previews it against <paramref name="outputFolder"/>, with the named values of <paramref name="valuesFile"/> if given. </summary>
        public static DealPlanPreview OfFile(string planPath, string outputFolder, string valuesFile = null)
        {
            string json;
            try { json = File.ReadAllText(Path.GetFullPath(planPath)); }
            catch (Exception e)
            {
                var failed = new DealPlanPreview { PlanPath = planPath, OutputFolder = outputFolder, ValuesFile = valuesFile };
                failed.Problems.Add("the plan file cannot be read: " + e.Message);
                return failed;
            }
            var options = OptionsFor(planPath, outputFolder, valuesFile, out string valuesProblem);
            var preview = Of(json, options, planPath);
            preview.ValuesFile = string.IsNullOrEmpty(valuesFile) ? null : valuesFile;
            if (valuesProblem != null) preview.Problems.Insert(0, valuesProblem);
            return preview;
        }

        /// <summary>
        /// The options the card applies a plan file with: its folder for "plan:" paths, and the named values of
        /// <paramref name="valuesFile"/> (a JSON object, name to value) when one is given.
        /// </summary>
        public static DealBuildPlanOptions OptionsFor(string planPath, string outputFolder, string valuesFile, out string valuesProblem)
        {
            valuesProblem = null;
            return new DealBuildPlanOptions
            {
                OutputFolder = NormalizeFolder(outputFolder),
                PlanFolder = string.IsNullOrEmpty(planPath) ? null : System.IO.Path.GetDirectoryName(planPath)?.Replace('\\', '/'),
                Values = string.IsNullOrEmpty(valuesFile) ? null : ReadValues(valuesFile, out valuesProblem),
            };
        }

        /// <summary> A values file as name to value; null with <paramref name="problem"/> set when it cannot be read. </summary>
        public static Dictionary<string, object> ReadValues(string valuesFile, out string problem)
        {
            problem = null;
            try
            {
                if (!(DealJson.Parse(File.ReadAllText(Path.GetFullPath(valuesFile))) is DealJson.Obj obj))
                {
                    problem = $"the values file {valuesFile} has to be one JSON object";
                    return null;
                }
                var values = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (string key in obj.Order) values[key] = obj[key];
                return values;
            }
            catch (Exception e)
            {
                problem = $"the values file {valuesFile} cannot be read: {e.Message}";
                return null;
            }
        }

        /// <summary> The values file the card picks up by itself: "&lt;name&gt;.values.json" next to "&lt;name&gt;.plan.json", if it is there. </summary>
        public static string ValuesFileBeside(string planPath)
        {
            if (string.IsNullOrEmpty(planPath)) return null;
            string path = planPath.EndsWith(".plan.json", StringComparison.OrdinalIgnoreCase)
                ? planPath.Substring(0, planPath.Length - ".plan.json".Length) + ".values.json"
                : System.IO.Path.ChangeExtension(planPath, ".values.json");
            return File.Exists(Path.GetFullPath(path)) ? path.Replace('\\', '/') : null;
        }

        public static DealPlanPreview Of(string json, DealBuildPlanOptions options, string planPath = null)
        {
            var preview = new DealPlanPreview { PlanPath = planPath, OutputFolder = NormalizeFolder(options?.OutputFolder) };
            ReadHeader(json, preview, options?.Values);

            var built = new List<(DealBuildPlanStep step, Object instance, List<(string key, object value)> values, string script)>();
            var check = new DealBuildPlanOptions
            {
                OutputFolder = preview.OutputFolder,
                PlanFolder = options?.PlanFolder,
                Values = options?.Values,
                TakeRestorePoint = false,
                // The objects are destroyed when the check ends: read everything now
                Inspect = (step, instance) =>
                {
                    if (instance == null) return;
                    string script = null;
                    if (instance is ScriptableObject so)
                    {
                        var monoScript = MonoScript.FromScriptableObject(so);
                        if (monoScript != null) script = AssetDatabase.GetAssetPath(monoScript);
                    }
                    built.Add((step, instance, ReadValues(new SerializedObject(instance)), script));
                },
            };
            var report = DealBuildPlanExecutor.Check(json, check);
            // A value the plan uses and nobody gives is reported by the check as a problem at each place it is used;
            // the card lists those names once, apart from the plan's real problems
            var catalogue = DealBlockEditions.Lookup == null ? DealBlockCatalogEditions.ForThisProject() : null;
            foreach (string problem in report.Problems)
                if (!preview.MissingValues.Any(name => problem.Contains($"there is no value named \"{name}\"")))
                    preview.Problems.Add(NamePaidBlock(problem, catalogue));
            preview.Warnings.AddRange(report.Warnings);
            if (!report.Ok) return preview;

            // Where each built object would live: references between the plan's own assets compare by that
            var keyOf = new Dictionary<Object, string>(ByReference.Instance);
            foreach (var (step, instance, _, _) in built)
                keyOf[instance] = string.IsNullOrEmpty(step.Path) ? PartKey(ParentPath(step, built), PartName(step.Id)) : step.Path;
            // The check's objects are destroyed by now, and a destroyed object compares equal to null: test the reference itself
            string PlannedKey(Object o) => ReferenceEquals(o, null) ? null : keyOf.TryGetValue(o, out var key) ? key : DiskKey(o);

            var items = new List<DealPlanItem>();
            foreach (var (step, instance, values, script) in built)
            {
                bool part = string.IsNullOrEmpty(step.Path);
                var item = new DealPlanItem
                {
                    Id = step.Id,
                    Type = step.Type,
                    Kind = KindOf(instance.GetType()),
                    IsPart = part,
                    Path = part ? ParentPath(step, built) : step.Path,
                    Sentence = step.Sentence ?? "",
                    IsBlock = instance is IDealBlock,
                    ScriptPath = script,
                };
                foreach (var (key, value) in values) item.Fields.Add(new DealPlanField { Name = Show(key), Value = Text(value, PlannedKey) });

                Object existing = part ? ExistingPart(item.Path, PartName(step.Id), instance.GetType()) : AssetDatabase.LoadMainAssetAtPath(item.Path);
                bool fileThere = !string.IsNullOrEmpty(item.Path) && File.Exists(item.Path);
                if (existing != null && existing.GetType() == instance.GetType())
                {
                    var before = ReadValues(new SerializedObject(existing));
                    Compare(values, before, PlannedKey, item.Differences);
                    item.Change = item.Differences.Count == 0 ? DealPlanChange.Unchanged : DealPlanChange.Changed;
                }
                else if (part)
                {
                    // A part that is not in the file yet is new to that file; it changes the file only if the file is there
                    item.Change = fileThere && ParentIsKept(item.Path, built) ? DealPlanChange.Changed : DealPlanChange.New;
                    if (item.Change == DealPlanChange.Changed) item.Differences.Add(new DealPlanField { Name = Say.PartAdded, Value = PartName(step.Id), Before = null });
                }
                else item.Change = fileThere ? DealPlanChange.Replaced : DealPlanChange.New;
                items.Add(item);
            }

            // Parts a kept file holds now that the plan no longer has: applying removes them
            foreach (var file in items.Where(i => !i.IsPart && i.Change != DealPlanChange.New && i.Change != DealPlanChange.Replaced).ToList())
            {
                var planned = new HashSet<string>(items.Where(i => i.IsPart && i.Path == file.Path).Select(i => PartName(i.Id) + "|" + i.Type), StringComparer.Ordinal);
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(file.Path))
                {
                    if (sub == null || AssetDatabase.IsMainAsset(sub)) continue;
                    if (planned.Contains(sub.name + "|" + sub.GetType().Name)) continue;
                    file.Differences.Add(new DealPlanField { Name = Say.PartRemoved, Value = null, Before = sub.name });
                    file.Change = DealPlanChange.Changed;
                }
            }

            // A file changes when it or any part inside it changes (so a file whose only change is in a part counts too)
            var changedFiles = new HashSet<string>(items.Where(i => i.TouchesExistingFile).Select(i => i.Path), StringComparer.Ordinal);
            foreach (var item in items)
            {
                if (item.IsPart) continue;
                if (item.Change == DealPlanChange.New)
                {
                    preview.NewByKind.TryGetValue(item.Kind, out int n);
                    preview.NewByKind[item.Kind] = n + 1;
                }
                else if (changedFiles.Contains(item.Path)) preview.ChangedFiles.Add(item.Path);
                else preview.UnchangedFiles++;
            }

            preview.Items.AddRange(items
                .Select((item, index) => (item, index))
                .OrderBy(p => Rank(p.item.Change))
                .ThenBy(p => p.index)
                .Select(p => p.item));

            // Blocks and their edition
            var blockScripts = items.Where(i => i.IsBlock).GroupBy(i => i.Type).Select(g => (type: g.Key, script: g.First().ScriptPath)).OrderBy(b => b.type, StringComparer.Ordinal).ToList();
            preview.BlockTypes.AddRange(blockScripts.Select(b => b.type));
            var lookup = DealBlockEditions.Lookup;
            // Without the exact list, the block catalogue that ships with the framework still tells them apart
            Func<string, string, DealBlockEdition> editionOf =
                lookup != null ? (type, script) => lookup(script)
                : catalogue != null ? catalogue.EditionOf
                : (Func<string, string, DealBlockEdition>)null;
            if (editionOf == null) preview.EditionsUnknownReason = DealBlockEditions.Unknown.NoList;
            else
            {
                preview.PaidBlocks = new List<string>();
                foreach (var (type, script) in blockScripts)
                {
                    var edition = editionOf(type, script);
                    if (edition == DealBlockEdition.Paid) preview.PaidBlocks.Add(type);
                    else if (edition == DealBlockEdition.Unknown)
                    {
                        preview.PaidBlocks = null;
                        preview.EditionsUnknownReason = DealBlockEditions.Unknown.ScriptNotFound;
                        break;
                    }
                }
            }

            // Files the plan does not mention
            if (Directory.Exists(preview.OutputFolder))
            {
                var written = new HashSet<string>(preview.FilesWritten, StringComparer.OrdinalIgnoreCase);
                foreach (string file in Directory.GetFiles(preview.OutputFolder, "*.asset", SearchOption.AllDirectories))
                {
                    string path = file.Replace('\\', '/');
                    if (!written.Contains(path)) preview.NotInPlan.Add(path);
                }
            }
            return preview;
        }

        /// <summary>
        /// A plan that names a block the project does not have is reported as an unknown block; when the catalogue
        /// says it is a paid-edition block, the problem says so.
        /// </summary>
        public static string NamePaidBlock(string problem, DealBlockCatalogEditions catalogue)
        {
            const string marker = "there is no block or data type called \"";
            if (catalogue == null || problem == null) return problem;
            int start = problem.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0) return problem;
            start += marker.Length;
            int end = problem.IndexOf('"', start);
            if (end < 0) return problem;
            string type = problem.Substring(start, end - start);
            return catalogue.IsPaid(type) ? problem + " — it is a paid-edition block" : problem;
        }

        private static int Rank(DealPlanChange change) => change switch
        {
            DealPlanChange.Replaced => 0,
            DealPlanChange.Changed => 1,
            DealPlanChange.New => 2,
            _ => 3,
        };

        private static void ReadHeader(string json, DealPlanPreview preview, Dictionary<string, object> given)
        {
            try
            {
                if (!(DealJson.Parse(json) is DealJson.Obj plan)) return;
                if (plan.TryGetValue("game", out var game)) preview.Game = game as string;
                if (plan.TryGetValue("summary", out var summary)) preview.Summary = summary as string;
                if (plan.TryGetValue("values", out var raw) && raw is DealJson.Obj values) preview.PlanValues.AddRange(values.Order);
                if (given != null) preview.GivenValues.AddRange(given.Keys.OrderBy(k => k, StringComparer.Ordinal));
                var used = new SortedSet<string>(StringComparer.Ordinal);
                NamesUsed(plan, used);
                foreach (string name in used)
                    if (!preview.PlanValues.Contains(name) && !preview.GivenValues.Contains(name)) preview.MissingValues.Add(name);
            }
            catch (DealJson.ParseException)
            {
                // the check reports it
            }
        }

        /// <summary> Every "$Name" anywhere in the plan ("$$text" is literal text, not a name). </summary>
        private static void NamesUsed(object node, SortedSet<string> names)
        {
            switch (node)
            {
                case string text when text.Length > 1 && text[0] == '$' && text[1] != '$':
                    names.Add(text.Substring(1));
                    break;
                case DealJson.Obj obj:
                    foreach (string key in obj.Order) NamesUsed(obj[key], names);
                    break;
                case List<object> list:
                    foreach (var item in list) NamesUsed(item, names);
                    break;
            }
        }

        public static string NormalizeFolder(string folder) => string.IsNullOrEmpty(folder) ? folder : folder.Replace('\\', '/').Trim().TrimEnd('/');

        /// <summary>
        /// Where the card applies a plan when nobody has chosen: the samples keep their plan in
        /// "&lt;game&gt;/Editor" and their data in "&lt;game&gt;/DataSO", so a "DataSO" folder next to the plan's
        /// folder is used when there is one; otherwise "Assets/&lt;game&gt;/DataSO".
        /// </summary>
        public static string DefaultOutputFolder(string planPath, string game)
        {
            if (!string.IsNullOrEmpty(planPath))
            {
                string folder = System.IO.Path.GetDirectoryName(planPath)?.Replace('\\', '/');
                string parent = string.IsNullOrEmpty(folder) ? null : System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
                if (!string.IsNullOrEmpty(parent) && AssetDatabase.IsValidFolder(parent + "/DataSO")) return parent + "/DataSO";
            }
            return "Assets/" + (string.IsNullOrEmpty(game) ? "Game" : game) + "/DataSO";
        }

        private static DealPlanAssetKind KindOf(Type type)
        {
            if (typeof(ScriptableStateMachine).IsAssignableFrom(type)) return DealPlanAssetKind.Flow;
            if (typeof(ScriptableState).IsAssignableFrom(type)) return DealPlanAssetKind.State;
            if (typeof(GlobalInfoSO).IsAssignableFrom(type)) return DealPlanAssetKind.Definition;
            if (typeof(TileSO).IsAssignableFrom(type)) return DealPlanAssetKind.CardSource;
            if (typeof(CardSO).IsAssignableFrom(type)) return DealPlanAssetKind.Card;
            if (typeof(TraitInfo).IsAssignableFrom(type)) return DealPlanAssetKind.CardTrait;
            if (typeof(IDealBlock).IsAssignableFrom(type)) return DealPlanAssetKind.Block;
            return DealPlanAssetKind.Other;
        }

        // ── Parts ──────────────────────────────────────────────────────────────────

        private static string PartName(string id) => id.Substring(id.LastIndexOf('/') + 1);

        private static string PartKey(string file, string name) => file + "#" + name;

        /// <summary> The file of the asset a part belongs to: the step whose id is the part's id up to its last "/". </summary>
        private static string ParentPath(DealBuildPlanStep part, List<(DealBuildPlanStep step, Object instance, List<(string key, object value)> values, string script)> built)
        {
            int slash = part.Id.LastIndexOf('/');
            if (slash <= 0) return "";
            string parentId = part.Id.Substring(0, slash);
            foreach (var b in built)
                if (b.step.Id == parentId) return b.step.Path ?? "";
            return "";
        }

        private static bool ParentIsKept(string path, List<(DealBuildPlanStep step, Object instance, List<(string key, object value)> values, string script)> built)
        {
            var main = AssetDatabase.LoadMainAssetAtPath(path);
            if (main == null) return false;
            foreach (var b in built)
                if (b.step.Path == path) return b.instance.GetType() == main.GetType();
            return false;
        }

        private static Object ExistingPart(string file, string name, Type type)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null;
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(file))
                if (sub != null && !AssetDatabase.IsMainAsset(sub) && sub.name == name && sub.GetType() == type) return sub;
            return null;
        }

        // ── Values ─────────────────────────────────────────────────────────────────

        // Unity's own bookkeeping, not values a plan sets
        private static readonly HashSet<string> Bookkeeping = new HashSet<string>(StringComparer.Ordinal)
        {
            "m_ObjectHideFlags", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject",
            "m_Enabled", "m_EditorHideFlags", "m_Script", "m_Name", "m_EditorClassIdentifier",
        };

        /// <summary>
        /// Every stored value of an object, in order, keyed by its property path. A reference is kept as the
        /// object itself and turned into text later, once it is known where every built object will live.
        /// </summary>
        private static List<(string key, object value)> ReadValues(SerializedObject serialized)
        {
            var values = new List<(string, object)>();
            var property = serialized.GetIterator();
            bool enter = true;
            while (property.Next(enter))
            {
                enter = false;
                string path = property.propertyPath;
                if (property.depth == 0 && Bookkeeping.Contains(path)) continue;
                switch (property.propertyType)
                {
                    case SerializedPropertyType.Generic:
                        enter = true;
                        continue;
                    case SerializedPropertyType.ManagedReference:
                        values.Add((path, "<" + ShortTypeName(property.managedReferenceFullTypename) + ">"));
                        enter = true;
                        continue;
                    case SerializedPropertyType.ObjectReference:
                        values.Add((path, new Reference(property.objectReferenceValue)));
                        continue;
                    default:
                        values.Add((path, ValueText(property)));
                        continue;
                }
            }
            return values;
        }

        /// <summary> A reference to another object, compared by where that object lives. </summary>
        private sealed class Reference
        {
            public readonly Object Target;
            public Reference(Object target) { Target = target; }
        }

        private static string ValueText(SerializedProperty property)
        {
            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer: return property.longValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.ArraySize: return property.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean: return property.boolValue ? "true" : "false";
                case SerializedPropertyType.Float: return property.doubleValue.ToString("0.####", CultureInfo.InvariantCulture);
                case SerializedPropertyType.String: return "\"" + property.stringValue + "\"";
                case SerializedPropertyType.Enum:
                    int index = property.enumValueIndex;
                    return index >= 0 && index < property.enumNames.Length ? property.enumNames[index] : property.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Character: return "'" + (char)property.intValue + "'";
                case SerializedPropertyType.LayerMask: return property.intValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Color: return Numbers(property.colorValue.r, property.colorValue.g, property.colorValue.b, property.colorValue.a);
                case SerializedPropertyType.Vector2: return Numbers(property.vector2Value.x, property.vector2Value.y);
                case SerializedPropertyType.Vector3: return Numbers(property.vector3Value.x, property.vector3Value.y, property.vector3Value.z);
                case SerializedPropertyType.Vector4: return Numbers(property.vector4Value.x, property.vector4Value.y, property.vector4Value.z, property.vector4Value.w);
                case SerializedPropertyType.Vector2Int: return property.vector2IntValue.ToString();
                case SerializedPropertyType.Vector3Int: return property.vector3IntValue.ToString();
                default:
                    try { return Convert.ToString(property.boxedValue, CultureInfo.InvariantCulture) ?? ""; }
                    catch (Exception) { return "(" + property.propertyType + ")"; }
            }
        }

        private static string Numbers(params float[] numbers) =>
            "(" + string.Join(", ", numbers.Select(n => n.ToString("0.###", CultureInfo.InvariantCulture))) + ")";

        private static string ShortTypeName(string fullTypename)
        {
            if (string.IsNullOrEmpty(fullTypename)) return "none";
            int space = fullTypename.LastIndexOf(' ');
            string name = space >= 0 ? fullTypename.Substring(space + 1) : fullTypename;
            int dot = name.LastIndexOf('.');
            return dot >= 0 ? name.Substring(dot + 1) : name;
        }

        private static string Text(object value, Func<Object, string> keyOf)
        {
            if (value is Reference reference) return ReferenceText(keyOf(reference.Target));
            return value as string ?? "";
        }

        /// <summary> A reference as a person reads it: the file's name, and the part's name after "/". Null shows as "none". </summary>
        private static string ReferenceText(string key)
        {
            if (string.IsNullOrEmpty(key)) return "none";
            string file = key, part = null;
            int hash = key.IndexOf('#');
            if (hash >= 0) { file = key.Substring(0, hash); part = key.Substring(hash + 1); }
            string name = System.IO.Path.GetFileNameWithoutExtension(file);
            if (string.IsNullOrEmpty(name)) name = file;
            return part == null ? name : name + "/" + part;
        }

        /// <summary> Where an object on disk lives: its file, and its name after "#" for an object inside a file. </summary>
        private static string DiskKey(Object target)
        {
            if (target == null) return null;
            string path = AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrEmpty(path)) return target.name + " (" + target.GetType().Name + ")";
            return AssetDatabase.IsMainAsset(target) ? path : PartKey(path, target.name);
        }

        private static void Compare(List<(string key, object value)> planned, List<(string key, object value)> onDisk,
            Func<Object, string> plannedKey, List<DealPlanField> differences)
        {
            string Planned(object v) => v is Reference r ? plannedKey(r.Target) ?? "" : v as string ?? "";
            string Disk(object v) => v is Reference r ? DiskKey(r.Target) ?? "" : v as string ?? "";

            var before = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var (key, value) in onDisk) before[key] = value;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (key, value) in planned)
            {
                seen.Add(key);
                bool had = before.TryGetValue(key, out var old);
                string now = Planned(value), was = had ? Disk(old) : null;
                if (had && string.Equals(now, was, StringComparison.Ordinal)) continue;
                differences.Add(new DealPlanField
                {
                    Name = Show(key),
                    Value = value is Reference r1 ? ReferenceText(plannedKey(r1.Target)) : now,
                    Before = had ? (old is Reference r2 ? ReferenceText(DiskKey(r2.Target)) : was) : null,
                });
            }
            foreach (var (key, value) in onDisk)
            {
                if (seen.Contains(key)) continue;
                differences.Add(new DealPlanField { Name = Show(key), Value = null, Before = value is Reference r ? ReferenceText(DiskKey(r.Target)) : value as string });
            }
        }

        /// <summary> A property path as a person reads it: "cardChoice.count", "transitions[2].TrueState", "CardPool (count)". </summary>
        public static string Show(string propertyPath)
        {
            if (string.IsNullOrEmpty(propertyPath)) return propertyPath;
            return propertyPath.Replace(".Array.size", " (count)").Replace(".Array.data[", "[");
        }

        /// <summary> Compares Unity objects by identity, also after they were destroyed. </summary>
        private sealed class ByReference : IEqualityComparer<Object>
        {
            public static readonly ByReference Instance = new ByReference();
            public bool Equals(Object a, Object b) => ReferenceEquals(a, b);
            public int GetHashCode(Object o) => RuntimeHelpers.GetHashCode(o);
        }

        /// <summary> Names used in <see cref="DealPlanItem.Differences"/> for parts that come or go; the card translates them. </summary>
        public static class Say
        {
            public const string PartAdded = "(part added)";
            public const string PartRemoved = "(part removed)";
        }
    }
}
