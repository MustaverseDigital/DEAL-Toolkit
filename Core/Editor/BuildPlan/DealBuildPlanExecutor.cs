using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Modifier;
using Mustaverse.DEAL.Poker;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mustaverse.DEAL.EditorTools.BuildPlan
{
    /// <summary> Where a plan is applied, and what it may be told from outside. </summary>
    public sealed class DealBuildPlanOptions
    {
        /// <summary> Project folder that receives the assets, e.g. "Assets/MyGame/DataSO". The plan owns the files it writes there. </summary>
        public string OutputFolder;
        /// <summary> Folder that "plan:" asset paths are relative to; usually the folder of the plan file. </summary>
        public string PlanFolder;
        /// <summary> Named values that replace the plan's own (a plan's "values" are its defaults). </summary>
        public Dictionary<string, object> Values;
        /// <summary> Copy the output folder aside before writing, so the apply can be taken back. </summary>
        public bool TakeRestorePoint = true;

        /// <summary>
        /// Called once per asset when a check or an apply has built it completely, with the object as built.
        /// In a check the object is a temporary copy that is destroyed right after, so a caller can compare it
        /// with the file on disk but must not keep it.
        /// </summary>
        public Action<DealBuildPlanStep, Object> Inspect;

        /// <summary>
        /// While applying: called each time a file (or a part inside one) has been created or updated on disk,
        /// before its fields are filled. A caller can show progress with it.
        /// </summary>
        public Action<DealBuildPlanStep> Written;

        /// <summary> While applying: called as each later stage starts: "fields", "flow", "save". </summary>
        public Action<string> Stage;
    }

    /// <summary> One thing a plan makes. </summary>
    public sealed class DealBuildPlanStep
    {
        /// <summary> "create", "update" (the file existed and keeps its identity) or "check" (nothing written). </summary>
        public string Change;
        public string Id;
        public string Type;
        /// <summary> Project path of the file, or of the file that holds it for a part. </summary>
        public string Path;
        /// <summary> What the block does as configured, in plain language; empty for data that is not a block. </summary>
        public string Sentence;

        public override string ToString() =>
            $"{Change,-6} {Type} '{Id}'" + (string.IsNullOrEmpty(Sentence) ? "" : " — " + Sentence);
    }

    /// <summary> The outcome of checking or applying a plan. </summary>
    public sealed class DealBuildPlanReport
    {
        /// <summary> Mistakes in the plan. With any of these, nothing is written. </summary>
        public readonly List<string> Problems = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<DealBuildPlanStep> Steps = new List<DealBuildPlanStep>();
        /// <summary> After an apply: every asset the plan made, by its id. </summary>
        public readonly Dictionary<string, Object> Assets = new Dictionary<string, Object>(StringComparer.Ordinal);
        /// <summary> After an apply that took one: pass it to <see cref="DealBuildPlanExecutor.Restore"/>. </summary>
        public string RestorePoint;
        public bool Applied;
        public bool Ok => Problems.Count == 0;

        public T Asset<T>(string id) where T : Object => Assets.TryGetValue(id, out var asset) ? asset as T : null;

        public override string ToString()
        {
            var text = new System.Text.StringBuilder();
            text.AppendLine(Ok
                ? $"{(Applied ? "applied" : "checked")}: {Steps.Count} step(s), {Warnings.Count} warning(s)"
                : $"{Problems.Count} problem(s); nothing was written");
            foreach (string problem in Problems) text.AppendLine("  problem  " + problem);
            foreach (string warning in Warnings) text.AppendLine("  warning  " + warning);
            foreach (var step in Steps) text.AppendLine("  " + step);
            return text.ToString();
        }
    }

    /// <summary>
    /// Turns a build plan (a JSON document: every asset of a game, every field, how they connect) into the
    /// game's assets, without anyone writing code or clicking through inspectors.
    ///
    /// <see cref="Check"/> builds the whole plan in memory and reports every mistake it finds — an unknown
    /// block, a field the block does not have, a value of the wrong kind, a reference to something the plan
    /// never defines, a state with two ways out — together with one plain-language sentence per block.
    /// <see cref="Apply"/> runs the same check first and writes only a plan that has no problems. A file that
    /// already exists with the same type is updated in place, so it keeps its identity and whatever points
    /// at it (a scene, another asset) still does. Before writing, the output folder is copied aside;
    /// <see cref="Restore"/> puts it back.
    ///
    /// The format is described in Documentation/BUILD_PLAN_FORMAT.md, with an example in Documentation/BuildPlanExample.
    ///
    /// Batch mode: <c>-executeMethod Mustaverse.DEAL.EditorTools.BuildPlan.DealBuildPlanExecutor.ApplyBatch
    /// -dealPlan &lt;file&gt; -dealPlanOut &lt;folder&gt;</c> (add <c>-dealPlanCheckOnly</c> to write nothing).
    /// </summary>
    public static class DealBuildPlanExecutor
    {
        public const int Format = 1;
        private const string RestoreRoot = "Library/DealBuildPlan/RestorePoints";
        private const int RestorePointsKept = 10;

        // ── Entry points ───────────────────────────────────────────────────────────

        /// <summary> Builds the plan in memory only. Nothing in the project changes. </summary>
        public static DealBuildPlanReport Check(string json, DealBuildPlanOptions options)
        {
            var report = new DealBuildPlanReport();
            using (var run = new Run(report, options ?? new DealBuildPlanOptions(), write: false))
                run.Execute(json);
            return report;
        }

        /// <summary> Checks the plan, then writes it. A plan with problems writes nothing. </summary>
        public static DealBuildPlanReport Apply(string json, DealBuildPlanOptions options)
        {
            options ??= new DealBuildPlanOptions();
            var check = Check(json, options);
            if (!check.Ok) return check;
            if (string.IsNullOrEmpty(options.OutputFolder))
            {
                check.Problems.Add("no output folder was given");
                return check;
            }

            var report = new DealBuildPlanReport();
            if (options.TakeRestorePoint) report.RestorePoint = TakeRestorePoint(options.OutputFolder);
            using (var run = new Run(report, options, write: true))
                run.Execute(json);
            report.Applied = report.Ok;
            return report;
        }

        public static DealBuildPlanReport ApplyFile(string planPath, string outputFolder, bool checkOnly = false)
        {
            var options = new DealBuildPlanOptions
            {
                OutputFolder = outputFolder,
                PlanFolder = Path.GetDirectoryName(planPath)?.Replace('\\', '/'),
            };
            string json = File.ReadAllText(Path.GetFullPath(planPath)); // resolves a package's virtual Packages/ path
            return checkOnly ? Check(json, options) : Apply(json, options);
        }

        public static void ApplyBatch()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name)
            {
                int at = Array.IndexOf(args, name);
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
            }
            string plan = Arg("-dealPlan"), output = Arg("-dealPlanOut");
            bool checkOnly = args.Contains("-dealPlanCheckOnly");
            if (plan == null || (output == null && !checkOnly))
            {
                Debug.LogError("[DealBuildPlan] usage: -dealPlan <file> -dealPlanOut <folder> [-dealPlanCheckOnly]");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }
            var report = ApplyFile(plan, output, checkOnly);
            if (report.Ok) Debug.Log("[DealBuildPlan] " + report);
            else Debug.LogError("[DealBuildPlan] " + report);
            if (Application.isBatchMode) EditorApplication.Exit(report.Ok ? 0 : 1);
        }

        // ── Restore points ─────────────────────────────────────────────────────────

        /// <summary> Copies the output folder aside. Returns the restore point's path. </summary>
        public static string TakeRestorePoint(string outputFolder)
        {
            outputFolder = outputFolder.Replace('\\', '/').TrimEnd('/');
            string point = $"{RestoreRoot}/{DateTime.Now:yyyyMMdd-HHmmss-fff}";
            Directory.CreateDirectory(point);
            bool existed = Directory.Exists(outputFolder);
            File.WriteAllLines(point + "/manifest.txt", new[] { outputFolder, existed ? "existed" : "absent" });
            if (existed) CopyFolder(outputFolder, point + "/content");
            if (File.Exists(outputFolder + ".meta")) File.Copy(outputFolder + ".meta", point + "/folder.meta", true);

            // Old restore points are not kept forever
            var all = Directory.GetDirectories(RestoreRoot).OrderBy(d => d, StringComparer.Ordinal).ToList();
            for (int i = 0; i < all.Count - RestorePointsKept; i++) Directory.Delete(all[i], true);
            return point;
        }

        /// <summary> Puts the output folder back exactly as it was when the restore point was taken. </summary>
        public static void Restore(string restorePoint)
        {
            var manifest = File.ReadAllLines(restorePoint + "/manifest.txt");
            string outputFolder = manifest[0];
            bool existed = manifest.Length > 1 && manifest[1] == "existed";

            if (Directory.Exists(outputFolder)) Directory.Delete(outputFolder, true);
            if (existed)
            {
                CopyFolder(restorePoint + "/content", outputFolder);
                if (File.Exists(restorePoint + "/folder.meta")) File.Copy(restorePoint + "/folder.meta", outputFolder + ".meta", true);
            }
            else if (File.Exists(outputFolder + ".meta")) File.Delete(outputFolder + ".meta");
            AssetDatabase.Refresh();

            // An apply that stopped before it saved has changed objects in memory only. Their files come back
            // with the same bytes, so the editor would keep the changed objects and the next save would write
            // them out again. Read every restored asset from disk.
            if (!existed) return;
            foreach (string file in Directory.GetFiles(outputFolder, "*.asset", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                foreach (var loaded in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (loaded != null && !(loaded is GameObject) && !(loaded is Component)) Resources.UnloadAsset(loaded);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }

        private static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
            foreach (string folder in Directory.GetDirectories(from)) CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
        }

        // ── One run over a plan ────────────────────────────────────────────────────

        private sealed class Entry
        {
            public string Id;
            public string TypeName;
            public Type Type;
            public string Name;
            public string Folder;
            public DealJson.Obj Fields;
            public Entry Parent;            // set for a part stored inside another asset
            public Object Instance;
            public string Path;
            public string Change;
            // decks
            public Object CopyOf;           // a card copied from a template card
            /// <summary> Parts found in the file before this apply, by "name|type"; the ones the plan still has are reused. </summary>
            public Dictionary<string, Object> OldParts;
        }

        private sealed class Run : IDisposable
        {
            private readonly DealBuildPlanReport _report;
            private readonly DealBuildPlanOptions _options;
            private readonly bool _write;
            private readonly List<Entry> _entries = new List<Entry>();
            private readonly Dictionary<string, Entry> _byId = new Dictionary<string, Entry>(StringComparer.Ordinal);
            private readonly List<Object> _temporary = new List<Object>();
            private readonly HashSet<string> _written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private DealJson.Obj _values = new DealJson.Obj();
            private string _game = "Game";
            private string _output;

            public Run(DealBuildPlanReport report, DealBuildPlanOptions options, bool write)
            {
                _report = report;
                _options = options;
                _write = write;
                _output = (options.OutputFolder ?? "").Replace('\\', '/').TrimEnd('/');
            }

            public void Dispose()
            {
                foreach (var temporary in _temporary) if (temporary) Object.DestroyImmediate(temporary);
                _temporary.Clear();
            }

            private void Problem(string text) => _report.Problems.Add(text);

            public void Execute(string json)
            {
                DealJson.Obj plan;
                try { plan = DealJson.Parse(json) as DealJson.Obj; }
                catch (DealJson.ParseException e) { Problem("the plan is not valid JSON: " + e.Message); return; }
                if (plan == null) { Problem("the plan has to be a JSON object"); return; }

                if (!(plan.TryGetValue("format", out var format) && format is long f && f == Format))
                    Problem($"\"format\" has to be {Format}; this plan says {Show(format)}");
                if (plan.TryGetValue("game", out var game) && game is string g && g.Length > 0) _game = g;
                foreach (string key in plan.Order)
                    if (!KnownSections.Contains(key)) Problem($"unknown section \"{key}\"; the sections are {string.Join(", ", KnownSections)}");

                ReadValues(plan);
                ReadAssets(plan);
                ReadDecks(plan);
                ReadStates(plan);
                ReadFlow(plan);
                ReadDefinition(plan);
                if (!_report.Ok) return;

                if (_write) PrepareFolders();
                foreach (var entry in _entries)
                {
                    Create(entry);
                    if (_write && entry.Instance != null && _options.Written != null)
                        _options.Written(new DealBuildPlanStep { Change = entry.Change, Id = entry.Id, Type = entry.Type.Name, Path = entry.Path ?? "", Sentence = "" });
                }
                // Parts a file used to hold that the plan no longer has
                foreach (var entry in _entries)
                {
                    if (entry.OldParts == null) continue;
                    foreach (var leftover in entry.OldParts.Values)
                    {
                        AssetDatabase.RemoveObjectFromAsset(leftover);
                        Object.DestroyImmediate(leftover, true);
                    }
                    entry.OldParts = null;
                }
                if (!_report.Ok) return;
                if (_write) _options.Stage?.Invoke("fields");
                foreach (var entry in _entries) Fill(entry);
                if (_write) _options.Stage?.Invoke("flow");
                CheckFlow(plan);
                if (!_report.Ok) return;

                foreach (var entry in _entries)
                {
                    var step = new DealBuildPlanStep
                    {
                        Change = entry.Change, Id = entry.Id, Type = entry.Type.Name, Path = entry.Path ?? "",
                        Sentence = Sentence(entry.Instance),
                    };
                    _report.Steps.Add(step);
                    _options.Inspect?.Invoke(step, entry.Instance);
                    if (_write) _report.Assets[entry.Id] = entry.Instance;
                }

                if (_write)
                {
                    _options.Stage?.Invoke("save");
                    foreach (var entry in _entries) EditorUtility.SetDirty(entry.Instance);
                    AssetDatabase.SaveAssets();
                    ReportFilesLeftAlone();
                }
            }

            private static readonly string[] KnownSections = { "format", "game", "summary", "values", "assets", "decks", "states", "flow", "definition" };

            // ── Reading the sections into entries ──────────────────────────────────

            private void ReadValues(DealJson.Obj plan)
            {
                if (plan.TryGetValue("values", out var values))
                {
                    if (values is DealJson.Obj obj) _values = obj;
                    else Problem("\"values\" has to be an object of named values");
                }
                if (_options.Values == null) return;
                foreach (var pair in _options.Values) _values.Put(pair.Key, FromCode(pair.Value));
            }

            /// <summary> A value handed in from code, as the reader would have produced it. </summary>
            private static object FromCode(object value)
            {
                switch (value)
                {
                    case int i: return (long)i;
                    case short s: return (long)s;
                    case byte b: return (long)b;
                    case float f: return (double)f;
                    case Enum e: return e.ToString().Replace(", ", "|");
                    default: return value;
                }
            }

            /// <summary> Replaces every "$Name" string by a copy of the named value. "$$text" is the text "$text". </summary>
            private object Expand(object value, string where, int depth = 0)
            {
                switch (value)
                {
                    case string text when text.StartsWith("$$", StringComparison.Ordinal):
                        return text.Substring(1);
                    case string text when text.Length > 1 && text[0] == '$':
                        string name = text.Substring(1);
                        if (!_values.TryGetValue(name, out var named))
                        {
                            Problem($"{where}: there is no value named \"{name}\" in \"values\"");
                            return null;
                        }
                        if (depth > 16) { Problem($"{where}: the value \"{name}\" refers to itself"); return null; }
                        return Expand(DealJson.DeepCopy(named), where, depth + 1);
                    case DealJson.Obj obj:
                        var expanded = new DealJson.Obj();
                        foreach (string key in obj.Order) expanded.Put(key, Expand(obj[key], where + "." + key, depth));
                        return expanded;
                    case List<object> list:
                        var items = new List<object>(list.Count);
                        for (int i = 0; i < list.Count; i++) items.Add(Expand(list[i], $"{where}[{i}]", depth));
                        return items;
                    default:
                        return value;
                }
            }

            private Entry Add(string id, string typeName, DealJson.Obj fields, string where, string name = null, string folder = null, Entry parent = null)
            {
                var entry = new Entry { Id = id, TypeName = typeName, Fields = fields ?? new DealJson.Obj(), Name = name ?? id, Folder = folder, Parent = parent };
                if (string.IsNullOrEmpty(id)) { Problem($"{where}: an \"id\" is needed"); return entry; }
                if (_byId.ContainsKey(id)) { Problem($"{where}: the id \"{id}\" is used twice"); return entry; }
                entry.Type = ResolveType(typeName, where);
                if (entry.Type == null) return entry;
                if (entry.Folder == null) entry.Folder = DefaultFolder(entry.Type);
                _byId[id] = entry;
                _entries.Add(entry);
                return entry;
            }

            private void ReadAssets(DealJson.Obj plan)
            {
                if (!plan.TryGetValue("assets", out var raw)) return;
                if (!(raw is List<object> assets)) { Problem("\"assets\" has to be a list"); return; }
                for (int i = 0; i < assets.Count; i++)
                {
                    string where = $"assets[{i}]";
                    if (!(assets[i] is DealJson.Obj asset)) { Problem($"{where} has to be an object"); continue; }
                    string id = asset.TryGetValue("id", out var rawId) ? rawId as string : null;
                    if (id != null) where = $"asset \"{id}\"";
                    foreach (string key in asset.Order)
                        if (key != "id" && key != "type" && key != "name" && key != "folder" && key != "fields" && key != "parts")
                            Problem($"{where}: unknown key \"{key}\" (an asset has id, type, name, folder, fields, parts)");
                    var entry = Add(id, asset.TryGetValue("type", out var type) ? type as string : null,
                        ObjectOrNull(asset, "fields", where), where,
                        asset.TryGetValue("name", out var name) ? name as string : null,
                        asset.TryGetValue("folder", out var folder) ? folder as string : null);

                    if (!asset.TryGetValue("parts", out var rawParts)) continue;
                    if (!(rawParts is List<object> parts)) { Problem($"{where}: \"parts\" has to be a list"); continue; }
                    for (int p = 0; p < parts.Count; p++)
                    {
                        if (!(parts[p] is DealJson.Obj part)) { Problem($"{where}: parts[{p}] has to be an object"); continue; }
                        string partId = part.TryGetValue("id", out var rawPartId) ? rawPartId as string : null;
                        string partWhere = $"{where}, part \"{partId}\"";
                        Add(partId == null ? null : id + "/" + partId, part.TryGetValue("type", out var partType) ? partType as string : null,
                            ObjectOrNull(part, "fields", partWhere), partWhere, partId, "", entry);
                    }
                }
            }

            private DealJson.Obj ObjectOrNull(DealJson.Obj holder, string key, string where)
            {
                if (!holder.TryGetValue(key, out var value) || value == null) return null;
                if (value is DealJson.Obj obj) return obj;
                Problem($"{where}: \"{key}\" has to be an object");
                return null;
            }

            /// <summary>
            /// A deck is a card source filled from a template's cards, either the template's own card assets
            /// or copies of them that can carry extra traits.
            /// </summary>
            private void ReadDecks(DealJson.Obj plan)
            {
                if (!plan.TryGetValue("decks", out var raw)) return;
                if (!(raw is List<object> decks)) { Problem("\"decks\" has to be a list"); return; }
                for (int i = 0; i < decks.Count; i++)
                {
                    string where = $"decks[{i}]";
                    if (!(decks[i] is DealJson.Obj deck)) { Problem($"{where} has to be an object"); continue; }
                    string id = deck.TryGetValue("id", out var rawId) ? rawId as string : null;
                    if (id != null) where = $"deck \"{id}\"";
                    foreach (string key in deck.Order)
                        if (Array.IndexOf(DeckKeys, key) < 0) Problem($"{where}: unknown key \"{key}\" (a deck has {string.Join(", ", DeckKeys)})");

                    var fields = new DealJson.Obj();
                    if (deck.TryGetValue("displayName", out var displayName)) fields.Put("displayName", displayName);
                    if (deck.TryGetValue("index", out var index)) fields.Put("Index", index);
                    var tile = Add(id, nameof(TileSO), fields, where, folder: deck.TryGetValue("folder", out var folder) ? folder as string : "");

                    var template = LoadExternal(deck.TryGetValue("cardsFrom", out var from) ? from as string : null, typeof(TileSO), where + ".cardsFrom") as TileSO;
                    if (template == null || template.CardPool == null)
                    {
                        Problem($"{where}: \"cardsFrom\" has to name an existing card source, e.g. \"plan:../Cards/StandardDeck.asset\"");
                        continue;
                    }

                    bool copy = deck.TryGetValue("copyCards", out var rawCopy) && rawCopy is bool b && b;
                    var extra = deck.TryGetValue("addTraits", out var rawExtra) ? rawExtra as List<object> : null;
                    if (extra != null && extra.Count > 0 && !copy)
                        Problem($"{where}: \"addTraits\" changes the cards, so \"copyCards\" has to be true (the template's own cards are never changed)");

                    var cards = new List<object>();
                    if (!copy)
                    {
                        // The template's own card assets, used as they are
                        foreach (var card in template.CardPool) cards.Add(card);
                    }
                    else
                    {
                        string cardFolder = deck.TryGetValue("cardFolder", out var rawCardFolder) && rawCardFolder is string cf ? cf : "Cards";
                        string format = deck.TryGetValue("cardName", out var rawFormat) && rawFormat is string cn ? cn : "{suit}_{number:00}";
                        foreach (var original in template.CardPool)
                        {
                            if (original == null) continue;
                            string cardName = CardName(format, original);
                            string cardId = id + "/" + cardName;
                            if (_byId.ContainsKey(cardId)) { Problem($"{where}: \"cardName\" gives two cards the name \"{cardName}\""); break; }
                            var traits = new List<object>();
                            if (extra != null)
                                for (int t = 0; t < extra.Count; t++)
                                    if (extra[t] is DealJson.Obj rule && CardMatches(rule, original, $"{where}.addTraits[{t}]"))
                                    {
                                        var entry = new DealJson.Obj();
                                        entry.Put("name", rule.TryGetValue("name", out var entryName) ? entryName : "");
                                        entry.Put("traitInfo", rule.TryGetValue("trait", out var trait) ? trait : null);
                                        traits.Add(entry);
                                    }
                            var cardEntry = new Entry
                            {
                                Id = cardId, TypeName = original.GetType().Name, Type = original.GetType(), Name = cardName,
                                Folder = cardFolder, CopyOf = original,
                                Fields = new DealJson.Obj(),
                            };
                            if (traits.Count > 0) cardEntry.Fields.Put("+Traits.props", traits);
                            _byId[cardId] = cardEntry;
                            _entries.Add(cardEntry);
                            cards.Add(cardId);
                        }
                    }
                    if (tile.Fields != null) tile.Fields.Put("CardPool", cards);
                }
            }

            private static readonly string[] DeckKeys = { "id", "displayName", "index", "folder", "cardsFrom", "copyCards", "cardFolder", "cardName", "addTraits" };

            private static string CardName(string format, CardSO card) =>
                format.Replace("{suit}", card.Suit().ToString())
                      .Replace("{number:00}", card.Number().ToString("00", CultureInfo.InvariantCulture))
                      .Replace("{number}", card.Number().ToString(CultureInfo.InvariantCulture));

            private bool CardMatches(DealJson.Obj rule, CardSO card, string where)
            {
                foreach (string key in rule.Order)
                    if (key != "numbers" && key != "suits" && key != "name" && key != "trait")
                        Problem($"{where}: unknown key \"{key}\" (numbers, suits, name, trait)");
                if (rule.TryGetValue("numbers", out var numbers) && numbers is List<object> ns && !ns.Any(n => n is long l && l == card.Number())) return false;
                if (rule.TryGetValue("suits", out var suits) && suits is List<object> ss && !ss.Any(s => s is string name && name == card.Suit().ToString())) return false;
                return true;
            }

            /// <summary> "Name": [entry actions]  or  "Name": {"entry": [...], "exit": [...], "update": [...]}. </summary>
            private void ReadStates(DealJson.Obj plan)
            {
                if (!plan.TryGetValue("states", out var raw)) return;
                if (!(raw is DealJson.Obj states)) { Problem("\"states\" has to be an object: state name → its steps"); return; }
                foreach (string name in states.Order)
                {
                    string where = $"state \"{name}\"";
                    var fields = new DealJson.Obj();
                    object entry = null, exit = null, update = null;
                    if (states[name] is List<object> steps) entry = steps;
                    else if (states[name] is DealJson.Obj lists)
                    {
                        foreach (string key in lists.Order)
                            if (key != "entry" && key != "exit" && key != "update") Problem($"{where}: unknown key \"{key}\" (entry, exit, update)");
                        lists.TryGetValue("entry", out entry);
                        lists.TryGetValue("exit", out exit);
                        lists.TryGetValue("update", out update);
                    }
                    else { Problem($"{where} has to be a list of steps, or an object with entry / exit / update lists"); continue; }
                    fields.Put("entryActions", entry ?? new List<object>());
                    fields.Put("exitActions", exit ?? new List<object>());
                    fields.Put("updateActions", update ?? new List<object>());
                    Add(name, nameof(ScriptableState), fields, where);
                }
            }

            /// <summary> {"id": …, "transitions": [{"from": state, "if": [conditions], "then": state, "else": state}]}. </summary>
            private void ReadFlow(DealJson.Obj plan)
            {
                if (!plan.TryGetValue("flow", out var raw)) return;
                if (!(raw is DealJson.Obj flow)) { Problem("\"flow\" has to be an object"); return; }
                foreach (string key in flow.Order)
                    if (key != "id" && key != "transitions" && key != "folder") Problem($"flow: unknown key \"{key}\" (id, folder, transitions)");
                var transitions = new List<object>();
                if (flow.TryGetValue("transitions", out var rawList) && rawList is List<object> list)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (!(list[i] is DealJson.Obj t)) { Problem($"flow.transitions[{i}] has to be an object"); continue; }
                        foreach (string key in t.Order)
                            if (key != "from" && key != "if" && key != "then" && key != "else")
                                Problem($"flow.transitions[{i}]: unknown key \"{key}\" (from, if, then, else)");
                        if (t.TryGetValue("if", out var ifList) && ifList is List<object> ifItems && ifItems.Any(c => c == null))
                            Problem($"flow.transitions[{i}]: \"if\" has an empty entry. A missing condition is skipped, so the transition would not wait for it; name the condition or remove the entry");
                        var transition = new DealJson.Obj();
                        transition.Put("OriginState", t.TryGetValue("from", out var from) ? from : null);
                        transition.Put("Conditions", t.TryGetValue("if", out var conditions) && conditions != null ? conditions : new List<object>());
                        transition.Put("TrueState", t.TryGetValue("then", out var then) ? then : null);
                        transition.Put("FalseState", t.TryGetValue("else", out var otherwise) ? otherwise : null);
                        transitions.Add(transition);
                    }
                }
                else Problem("flow: \"transitions\" has to be a list");
                var fields = new DealJson.Obj();
                fields.Put("transitions", transitions);
                Add(flow.TryGetValue("id", out var id) && id is string s ? s : _game + "_Flow", nameof(ScriptableStateMachine), fields, "flow",
                    folder: flow.TryGetValue("folder", out var folder) ? folder as string : "");
            }

            private void ReadDefinition(DealJson.Obj plan)
            {
                if (!plan.TryGetValue("definition", out var raw)) return;
                if (!(raw is DealJson.Obj definition)) { Problem("\"definition\" has to be an object"); return; }
                foreach (string key in definition.Order)
                    if (key != "id" && key != "fields" && key != "folder") Problem($"definition: unknown key \"{key}\" (id, folder, fields)");
                Add(definition.TryGetValue("id", out var id) && id is string s ? s : _game + "_GlobalInfo", nameof(GlobalInfoSO),
                    ObjectOrNull(definition, "fields", "definition"), "definition",
                    folder: definition.TryGetValue("folder", out var folder) ? folder as string : "");
            }

            // ── Types ──────────────────────────────────────────────────────────────

            private static Dictionary<string, List<Type>> _typesByName;

            private Type ResolveType(string name, string where)
            {
                if (string.IsNullOrEmpty(name)) { Problem($"{where}: a \"type\" is needed"); return null; }
                if (_typesByName == null)
                {
                    _typesByName = new Dictionary<string, List<Type>>(StringComparer.Ordinal);
                    foreach (var type in TypeCache.GetTypesDerivedFrom<ScriptableObject>())
                    {
                        if (type.IsAbstract || type.IsGenericTypeDefinition) continue;
                        // Editor windows, inspectors and the like are not game data
                        if (typeof(EditorWindow).IsAssignableFrom(type) || typeof(UnityEditor.Editor).IsAssignableFrom(type)) continue;
                        foreach (string key in new[] { type.Name, type.FullName })
                        {
                            if (key == null) continue;
                            if (!_typesByName.TryGetValue(key, out var list)) _typesByName[key] = list = new List<Type>();
                            if (!list.Contains(type)) list.Add(type);
                        }
                    }
                }
                if (!_typesByName.TryGetValue(name, out var found))
                {
                    Problem($"{where}: there is no block or data type called \"{name}\"");
                    return null;
                }
                if (found.Count > 1)
                {
                    Problem($"{where}: \"{name}\" could be {string.Join(" or ", found.Select(t => t.FullName))}; write the full name");
                    return null;
                }
                return found[0];
            }

            private static string DefaultFolder(Type type)
            {
                if (typeof(ScriptableAction).IsAssignableFrom(type)) return "Action";
                if (typeof(ScriptableCondition).IsAssignableFrom(type)) return "Condition";
                if (typeof(ScriptableState).IsAssignableFrom(type)) return "State";
                if (typeof(ModifierEffect).IsAssignableFrom(type)) return "Effect";
                if (typeof(ModifierCondition).IsAssignableFrom(type)) return "Condition";
                if (typeof(TraitInfo).IsAssignableFrom(type)) return "Trait";
                if (typeof(CardSO).IsAssignableFrom(type)) return "Cards";
                return "";
            }

            // ── Creating ───────────────────────────────────────────────────────────

            private void PrepareFolders()
            {
                var folders = new HashSet<string>(StringComparer.Ordinal) { _output };
                foreach (var entry in _entries)
                    if (entry.Parent == null) folders.Add(string.IsNullOrEmpty(entry.Folder) ? _output : _output + "/" + entry.Folder);
                foreach (string folder in folders) Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }

            private void Create(Entry entry)
            {
                if (entry.Parent == null)
                {
                    entry.Path = (string.IsNullOrEmpty(entry.Folder) ? _output : _output + "/" + entry.Folder) + "/" + entry.Name + ".asset";
                    if (!_written.Add(entry.Path)) { Problem($"\"{entry.Id}\" and another asset would both be written to {entry.Path}"); return; }
                }

                if (!_write)
                {
                    entry.Instance = entry.CopyOf != null ? Object.Instantiate(entry.CopyOf) : ScriptableObject.CreateInstance(entry.Type);
                    entry.Instance.name = entry.Name;
                    entry.Instance.hideFlags = HideFlags.HideAndDontSave;
                    _temporary.Add(entry.Instance);
                    entry.Change = "check";
                    return;
                }

                if (entry.Parent != null)
                {
                    // A part lives inside its parent's file. One that was there before under the same name
                    // and type is overwritten in place, so what points at it inside the file still does.
                    var blank = ScriptableObject.CreateInstance(entry.Type);
                    string key = entry.Name + "|" + entry.Type.FullName;
                    if (entry.Parent.OldParts != null && entry.Parent.OldParts.TryGetValue(key, out var old))
                    {
                        entry.Parent.OldParts.Remove(key);
                        EditorUtility.CopySerialized(blank, old);
                        Object.DestroyImmediate(blank);
                        entry.Instance = old;
                    }
                    else
                    {
                        entry.Instance = blank;
                        AssetDatabase.AddObjectToAsset(entry.Instance, entry.Parent.Instance);
                    }
                    entry.Instance.name = entry.Name;
                    entry.Path = entry.Parent.Path;
                    entry.Change = entry.Parent.Change;
                    return;
                }

                var fresh = entry.CopyOf != null ? Object.Instantiate(entry.CopyOf) : ScriptableObject.CreateInstance(entry.Type);
                var existing = AssetDatabase.LoadMainAssetAtPath(entry.Path);
                if (existing != null && existing.GetType() == entry.Type)
                {
                    // Same file, same type: overwrite the values and keep the identity, so a scene or
                    // another asset that points here still does
                    entry.OldParts = new Dictionary<string, Object>(StringComparer.Ordinal);
                    foreach (var part in AssetDatabase.LoadAllAssetsAtPath(entry.Path))
                    {
                        if (part == null || part == existing) continue;
                        string key = part.name + "|" + part.GetType().FullName;
                        if (!entry.OldParts.ContainsKey(key)) { entry.OldParts[key] = part; continue; }
                        AssetDatabase.RemoveObjectFromAsset(part);
                        Object.DestroyImmediate(part, true);
                    }
                    EditorUtility.CopySerialized(fresh, existing);
                    Object.DestroyImmediate(fresh);
                    entry.Instance = existing;
                    entry.Change = "update";
                }
                else
                {
                    if (existing != null || File.Exists(entry.Path)) AssetDatabase.DeleteAsset(entry.Path);
                    AssetDatabase.CreateAsset(fresh, entry.Path);
                    entry.Instance = fresh;
                    entry.Change = "create";
                }
                entry.Instance.name = entry.Name;
            }

            private void ReportFilesLeftAlone()
            {
                if (!Directory.Exists(_output)) return;
                foreach (string file in Directory.GetFiles(_output, "*.asset", SearchOption.AllDirectories))
                {
                    string path = file.Replace('\\', '/');
                    if (!_written.Contains(path)) _report.Warnings.Add($"{path} is in the output folder but not in the plan; it was left alone");
                }
            }

            // ── Filling in fields ──────────────────────────────────────────────────

            private void Fill(Entry entry)
            {
                string where = $"\"{entry.Id}\" ({entry.Type.Name})";
                foreach (string key in entry.Fields.Order)
                {
                    int problemsBefore = _report.Problems.Count;
                    object value = Expand(entry.Fields[key], $"{where}.{key}");
                    // A value that could not be found is one mistake, not also a field of the wrong kind
                    if (_report.Problems.Count > problemsBefore) continue;
                    if (key.StartsWith("+", StringComparison.Ordinal)) Append(entry.Instance, key.Substring(1), value, where);
                    else SetField(entry.Instance, key, value, where);
                }
            }

            /// <summary> "+a.b": add the given items to the list at that path instead of replacing it (cards copied from a template keep their own traits). </summary>
            private void Append(object target, string path, object value, string where)
            {
                string[] segments = path.Split('.');
                for (int i = 0; i < segments.Length - 1 && target != null; i++)
                {
                    var step = SerializedField(target.GetType(), segments[i]);
                    target = step?.GetValue(target);
                }
                var field = target == null ? null : SerializedField(target.GetType(), segments[segments.Length - 1]);
                if (field == null) { Problem($"{where}: cannot find \"{path}\""); return; }
                if (!(field.GetValue(target) is IList list) || !(value is List<object> items)) { Problem($"{where}: \"{path}\" is not a list"); return; }
                Type element = ElementType(field.FieldType);
                for (int i = 0; i < items.Count; i++)
                {
                    object converted = Convert(items[i], element, $"{where}.{path}[+{i}]", out bool ok);
                    if (ok) list.Add(converted);
                }
            }

            private void SetField(object target, string name, object value, string where)
            {
                var field = SerializedField(target.GetType(), name);
                if (field == null)
                {
                    var hidden = AnyField(target.GetType(), name);
                    Problem(hidden != null
                        ? $"{where}: \"{name}\" exists but is not stored with the asset, so setting it would be lost"
                        : $"{where}: there is no field \"{name}\". Its fields are: {string.Join(", ", SerializedFields(target.GetType()).Select(f => f.Name))}");
                    return;
                }
                object converted = Convert(value, field.FieldType, $"{where}.{name}", out bool ok);
                if (ok) field.SetValue(target, converted);
            }

            private static IEnumerable<FieldInfo> SerializedFields(Type type)
            {
                for (var t = type; t != null && t != typeof(ScriptableObject) && t != typeof(Object) && t != typeof(object); t = t.BaseType)
                    foreach (var field in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (IsStored(field)) yield return field;
            }

            private static bool IsStored(FieldInfo field)
            {
                if (field.IsStatic || field.IsLiteral || field.IsInitOnly) return false;
                if (field.IsDefined(typeof(NonSerializedAttribute), false)) return false;
                if (typeof(Delegate).IsAssignableFrom(field.FieldType)) return false;
                return field.IsPublic || field.IsDefined(typeof(SerializeField), false) || field.IsDefined(typeof(SerializeReference), false);
            }

            private static FieldInfo SerializedField(Type type, string name) => SerializedFields(type).FirstOrDefault(f => f.Name == name);

            private static FieldInfo AnyField(Type type, string name)
            {
                for (var t = type; t != null; t = t.BaseType)
                {
                    var field = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (field != null) return field;
                }
                return null;
            }

            private static Type ElementType(Type collection)
            {
                if (collection.IsArray) return collection.GetElementType();
                if (collection.IsGenericType && collection.GetGenericTypeDefinition() == typeof(List<>)) return collection.GetGenericArguments()[0];
                return null;
            }

            /// <summary> A JSON value as a value of <paramref name="target"/>; <paramref name="ok"/> is false when it does not fit (the problem is recorded). </summary>
            private object Convert(object value, Type target, string where, out bool ok)
            {
                ok = true;

                if (typeof(Object).IsAssignableFrom(target)) return Reference(value, target, where, out ok);

                if (target == typeof(string))
                {
                    if (value == null) return "";
                    if (value is string s) return s;
                    return Fail(value, "text", where, out ok);
                }
                if (target == typeof(bool))
                {
                    if (value is bool b) return b;
                    return Fail(value, "true or false", where, out ok);
                }
                if (target.IsEnum) return EnumValue(value, target, where, out ok);
                if (target == typeof(int) || target == typeof(long) || target == typeof(short) || target == typeof(byte) || target == typeof(uint))
                {
                    if (value is long l) return System.Convert.ChangeType(l, target, CultureInfo.InvariantCulture);
                    if (value is double d && d == Math.Floor(d)) return System.Convert.ChangeType(d, target, CultureInfo.InvariantCulture);
                    return Fail(value, "a whole number", where, out ok);
                }
                if (target == typeof(float) || target == typeof(double))
                {
                    if (value is long l) return System.Convert.ChangeType(l, target, CultureInfo.InvariantCulture);
                    if (value is double d) return System.Convert.ChangeType(d, target, CultureInfo.InvariantCulture);
                    return Fail(value, "a number", where, out ok);
                }
                if (target == typeof(Vector2) || target == typeof(Vector3) || target == typeof(Vector4) || target == typeof(Color))
                    return Numbers(value, target, where, out ok);

                Type element = ElementType(target);
                if (element != null)
                {
                    if (value == null) value = new List<object>();
                    if (!(value is List<object> items)) return Fail(value, "a list", where, out ok);
                    IList list = target.IsArray ? Array.CreateInstance(element, items.Count) : (IList)Activator.CreateInstance(target);
                    for (int i = 0; i < items.Count; i++)
                    {
                        object item = Convert(items[i], element, $"{where}[{i}]", out bool itemOk);
                        if (!itemOk) { ok = false; continue; }
                        if (target.IsArray) list[i] = item; else list.Add(item);
                    }
                    return list;
                }

                if ((target.IsClass || target.IsValueType) && !target.IsPrimitive && !target.IsAbstract)
                {
                    object instance = NewInstance(target);
                    if (value == null) return instance;
                    if (!(value is DealJson.Obj obj)) return Fail(value, $"an object ({target.Name})", where, out ok);
                    foreach (string key in obj.Order)
                    {
                        var field = SerializedField(target, key);
                        if (field == null)
                        {
                            Problem($"{where}: {target.Name} has no field \"{key}\". Its fields are: {string.Join(", ", SerializedFields(target).Select(f => f.Name))}");
                            ok = false;
                            continue;
                        }
                        object converted = Convert(obj[key], field.FieldType, $"{where}.{key}", out bool fieldOk);
                        if (fieldOk) field.SetValue(instance, converted); else ok = false;
                    }
                    return instance;
                }

                Problem($"{where}: values of type {target.Name} cannot be written by a plan yet");
                ok = false;
                return null;
            }

            /// <summary>
            /// A new object with its declared defaults. A class without an empty constructor is built
            /// through its shortest one, with each argument at its default, so field defaults still apply.
            /// </summary>
            private static object NewInstance(Type type)
            {
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                if (type.IsValueType || type.GetConstructor(any, null, Type.EmptyTypes, null) != null)
                    return Activator.CreateInstance(type, true);
                var constructor = type.GetConstructors(any).OrderBy(c => c.GetParameters().Length).FirstOrDefault();
                if (constructor == null) return System.Runtime.Serialization.FormatterServices.GetUninitializedObject(type);
                var arguments = constructor.GetParameters()
                    .Select(p => p.HasDefaultValue ? p.DefaultValue : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null)
                    .ToArray();
                return constructor.Invoke(arguments);
            }

            private object Fail(object value, string expected, string where, out bool ok)
            {
                Problem($"{where}: {expected} was expected, but the plan gives {Show(value)}");
                ok = false;
                return null;
            }

            private object EnumValue(object value, Type target, string where, out bool ok)
            {
                ok = true;
                if (value is long number) return Enum.ToObject(target, number);
                if (value is string text)
                {
                    long combined = 0;
                    foreach (string raw in text.Split('|', ','))
                    {
                        string name = raw.Trim();
                        if (name.Length == 0) continue;
                        if (!Enum.IsDefined(target, name))
                        {
                            Problem($"{where}: \"{name}\" is not one of {string.Join(", ", Enum.GetNames(target))}");
                            ok = false;
                            return null;
                        }
                        combined |= System.Convert.ToInt64(Enum.Parse(target, name), CultureInfo.InvariantCulture);
                    }
                    return Enum.ToObject(target, combined);
                }
                return Fail(value, $"one of {string.Join(", ", Enum.GetNames(target))}", where, out ok);
            }

            private object Numbers(object value, Type target, string where, out bool ok)
            {
                ok = true;
                int count = target == typeof(Vector2) ? 2 : target == typeof(Vector3) ? 3 : 4;
                if (!(value is List<object> items) || items.Count != count || items.Any(i => !(i is long) && !(i is double)))
                    return Fail(value, $"a list of {count} numbers", where, out ok);
                var n = items.Select(i => System.Convert.ToSingle(i, CultureInfo.InvariantCulture)).ToArray();
                if (target == typeof(Vector2)) return new Vector2(n[0], n[1]);
                if (target == typeof(Vector3)) return new Vector3(n[0], n[1], n[2]);
                if (target == typeof(Vector4)) return new Vector4(n[0], n[1], n[2], n[3]);
                return new Color(n[0], n[1], n[2], n[3]);
            }

            /// <summary> null, the id of something this plan makes, or "kind:path" for an asset that already exists. </summary>
            private object Reference(object value, Type target, string where, out bool ok)
            {
                ok = true;
                if (value == null) return null;
                // A reference that is already an object: a deck's own template cards
                if (value is Object direct)
                {
                    if (target.IsInstanceOfType(direct)) return direct;
                    return Fail(value, target.Name, where, out ok);
                }
                if (!(value is string text) || text.Length == 0)
                    return Fail(value, $"the id of a {target.Name}", where, out ok);

                if (_byId.TryGetValue(text, out var entry))
                {
                    if (entry.Instance == null) { ok = false; return null; }
                    if (target.IsInstanceOfType(entry.Instance)) return entry.Instance;
                    Problem($"{where}: \"{text}\" is a {entry.Type.Name}, but a {target.Name} is needed here");
                    ok = false;
                    return null;
                }
                if (text.IndexOf(':') > 0)
                {
                    var external = LoadExternal(text, target, where);
                    if (external == null) ok = false;
                    return external;
                }
                Problem($"{where}: nothing in the plan is called \"{text}\"");
                ok = false;
                return null;
            }

            /// <summary>
            /// "plan:relative/path" (from the plan's folder), "deal:path" (from the framework's folder),
            /// "asset:Assets/…" (a project path) or "guid:…".
            /// </summary>
            private Object LoadExternal(string reference, Type target, string where)
            {
                if (string.IsNullOrEmpty(reference)) return null;
                int colon = reference.IndexOf(':');
                string kind = colon > 0 ? reference.Substring(0, colon) : "";
                string rest = colon > 0 ? reference.Substring(colon + 1) : reference;
                string path;
                switch (kind)
                {
                    case "asset": path = rest; break;
                    case "guid": path = AssetDatabase.GUIDToAssetPath(rest); break;
                    case "plan":
                        if (string.IsNullOrEmpty(_options.PlanFolder)) { Problem($"{where}: \"{reference}\" needs the plan's folder, and none was given"); return null; }
                        path = Normalize(_options.PlanFolder + "/" + rest);
                        break;
                    case "deal":
                        string root = FrameworkRoot();
                        if (root == null) { Problem($"{where}: cannot find the framework's folder for \"{reference}\""); return null; }
                        path = Normalize(root + "/" + rest);
                        break;
                    default:
                        Problem($"{where}: \"{reference}\" has to start with plan:, deal:, asset: or guid:");
                        return null;
                }
                var asset = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath(path, target);
                if (asset == null && kind == "guid" && string.IsNullOrEmpty(path))
                    Problem($"{where}: nothing in this project has the asset id in \"{reference}\"; import the package or sample it comes from");
                else if (asset == null) Problem($"{where}: there is no {target.Name} at \"{reference}\" ({path})");
                return asset;
            }

            private static string Normalize(string path)
            {
                var parts = new List<string>();
                foreach (string part in path.Replace('\\', '/').Split('/'))
                {
                    if (part == "." || part.Length == 0) continue;
                    if (part == ".." && parts.Count > 0) parts.RemoveAt(parts.Count - 1);
                    else parts.Add(part);
                }
                return string.Join("/", parts);
            }

            private static string FrameworkRoot()
            {
                foreach (string guid in AssetDatabase.FindAssets("Mustaverse.DEAL.Runtime t:AssemblyDefinitionAsset"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                    const string tail = "/Core/Runtime/Mustaverse.DEAL.Runtime.asmdef";
                    if (path.EndsWith(tail, StringComparison.Ordinal)) return path.Substring(0, path.Length - tail.Length);
                }
                return null;
            }

            // ── Flow ───────────────────────────────────────────────────────────────

            private void CheckFlow(DealJson.Obj plan)
            {
                if (!(plan.TryGetValue("flow", out var raw) && raw is DealJson.Obj flow)) return;
                if (!(flow.TryGetValue("transitions", out var rawList) && rawList is List<object> list)) return;

                var leaves = new Dictionary<string, int>(StringComparer.Ordinal);
                var reachable = new HashSet<string>(StringComparer.Ordinal);
                string first = null;
                for (int i = 0; i < list.Count; i++)
                {
                    if (!(list[i] is DealJson.Obj t)) continue;
                    string from = t.TryGetValue("from", out var f) ? f as string : null;
                    if (string.IsNullOrEmpty(from)) { Problem($"flow.transitions[{i}]: \"from\" is needed"); continue; }
                    if (first == null) first = from;
                    if (leaves.TryGetValue(from, out int earlier))
                        Problem($"flow.transitions[{i}]: \"{from}\" already has a way out (transition {earlier}). Only the first is ever used; branch with \"then\" and \"else\" of one transition");
                    else leaves[from] = i;
                    foreach (string side in new[] { "then", "else" })
                        if (t.TryGetValue(side, out var to) && to is string target) reachable.Add(target);
                }
                if (first == null) return;
                reachable.Add(first);
                foreach (var entry in _entries)
                    if (entry.Type == typeof(ScriptableState) && !reachable.Contains(entry.Id))
                        _report.Warnings.Add($"nothing leads to the state \"{entry.Id}\"");
            }

            // ── Text ───────────────────────────────────────────────────────────────

            private static string Sentence(Object instance)
            {
                if (!(instance is IDealBlock block)) return "";
                try { return block.Describe() ?? ""; }
                catch (Exception) { return ""; }
            }

            private static string Show(object value)
            {
                switch (value)
                {
                    case null: return "nothing";
                    case string s: return "\"" + s + "\"";
                    case bool b: return b ? "true" : "false";
                    case DealJson.Obj _: return "an object";
                    case List<object> _: return "a list";
                    default: return System.Convert.ToString(value, CultureInfo.InvariantCulture);
                }
            }
        }
    }
}
