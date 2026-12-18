using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools
{
    /// <summary>
    /// Brings a project's block assets up to date after blocks were merged or renamed.
    ///
    /// A merged-away block no longer has a script, so its assets would load as "missing script". This tool
    /// rewrites those asset files as text: it points them at the block that took over and renames or adds
    /// the fields that block needs, so each asset keeps doing what it did. Assets of renamed blocks need no
    /// change (the script identity is the same); only their stored type label is refreshed.
    ///
    /// <see cref="UpgradeText"/> is the pure rule (text in, text out) and is what the tests exercise.
    /// <see cref="UpgradeFolder"/> applies it to every asset under a folder.
    ///
    /// Batch mode: <c>-executeMethod Mustaverse.DEAL.EditorTools.DealBlockUpgrade.UpgradeBatch</c>, with
    /// optional <c>-dealUpgradePath &lt;folder&gt;</c> (default: the project's Assets folder; may be given
    /// more than once) and <c>-dealUpgradeDryRun</c> (report only).
    /// </summary>
    public static class DealBlockUpgrade
    {
        public sealed class Report
        {
            /// <summary> Files that were (or, in a dry run, would be) rewritten. </summary>
            public readonly List<string> Changed = new List<string>();
            /// <summary> Files that still use a block that was removed with no replacement. </summary>
            public readonly List<string> UsesRetiredBlock = new List<string>();
            public int FilesScanned;

            public override string ToString()
            {
                var text = new StringBuilder();
                text.AppendLine($"scanned {FilesScanned} files, {Changed.Count} updated, {UsesRetiredBlock.Count} use a retired block");
                foreach (var file in Changed) text.AppendLine("  updated  " + file);
                foreach (var file in UsesRetiredBlock) text.AppendLine("  retired  " + file);
                return text.ToString();
            }
        }

        private sealed class Rule
        {
            public string OldGuid;
            public string NewGuid;
            /// <summary> Full type name of the block that takes over, for the stored type label. </summary>
            public string NewType;
            public (string from, string to)[] RenameFields = Array.Empty<(string, string)>();
            public (string key, string value)[] AddFields = Array.Empty<(string, string)>();
            /// <summary> Optional extra step on the document's lines. </summary>
            public Action<List<string>> Custom;
        }

        private const string Action = "Mustaverse.DEAL.FSM.Action.";
        private const string Condition = "Mustaverse.DEAL.FSM.Condition.";

        private const string ChangeValue = "92566f5925ba446b8eb093b0597036fd";
        private const string CompareValue = "2781261c06384c67a1c9240132f8e500";
        private const string AwardPoint = "8a80b88821a44801b8be28bff9ea26a0";
        private const string DealPre = "915c1868180d4fb6ad232e55b5b2bf76";
        private const string DealPost = "16044f79fd62470d9e13ee4434fbe3fc";
        private const string SendFlowSignal = "b318e84c4f1384bfd9dac9239a39ecac";
        private const string SetSystemLock = "edf25e8222f5f8a4b982fd99e30924e4";
        private const string CompareScore = "1e9bdabc1cb34131a3447b6131fa8e32";
        private const string WaitEvent = "54857e2c2b6944e1ab809e6140f42c79";
        private const string SuitMatch = "01f37a7003ec4d19b11c05613263f87d";

        private static readonly Rule[] Rules =
        {
            // Modify Property Int → Change Value, amount from another value
            new Rule
            {
                OldGuid = "40a44babcea94ef9a60e18bbb8e657ed", NewGuid = ChangeValue, NewType = Action + "ChangeValueAction",
                RenameFields = new[] { ("actor", "subjectActorParams"), ("actorPropertyName", "propertyName") },
                AddFields = new[] { ("valueSource", "1") },
            },
            // Update Property Float → Change Value, typed decimal
            new Rule
            {
                OldGuid = "f0e8ee2b7da74c2ea6fbbd3f56db4044", NewGuid = ChangeValue, NewType = Action + "ChangeValueAction",
                RenameFields = new[] { ("propertyValue", "decimalValue") },
                AddFields = new[] { ("numberKind", "1") },
            },
            // Copy Value (Share Property) → Change Value, set from another value
            new Rule
            {
                OldGuid = "df5b46a897984bf2ae99fa763275f9c2", NewGuid = ChangeValue, NewType = Action + "ChangeValueAction",
                RenameFields = new[]
                {
                    ("sourceActorParams", "refActor"), ("sourcePropertyName", "refActorPropertyName"),
                    ("targetActorParams", "subjectActorParams"), ("targetPropertyName", "propertyName"),
                },
                AddFields = new[] { ("propertyValueAction", "4"), ("valueSource", "1") },
            },
            // Check Player Property Float → Compare Value, typed decimal
            new Rule
            {
                OldGuid = "d7c9be5969c54ddd83beefa80e397fa7", NewGuid = CompareValue, NewType = Condition + "CompareValueCondition",
                RenameFields = new[] { ("propertyValue", "decimalValue") },
                AddFields = new[] { ("numberKind", "1") },
            },
            // Compare Player Property → Compare Value, against another value
            new Rule
            {
                OldGuid = "b9d70117bb9b44279aa890a1daa2dc12", NewGuid = CompareValue, NewType = Condition + "CompareValueCondition",
                RenameFields = new[] { ("actorPropertyName", "propertyName") },
                AddFields = new[] { ("compareWith", "1") },
            },
            // Compare Card Value → Award Point To Winner, by card score
            new Rule
            {
                OldGuid = "b9644a392ce94bda9fcfdef76b7e5ec0", NewGuid = AwardPoint, NewType = Action + "AwardPointToWinnerAction",
                RenameFields = new[] { ("propertyName", "outputPropertyName") },
                AddFields = new[] { ("compare", "1") },
            },
            // Draw Pre → Deal Pre, picking from another pile
            new Rule
            {
                OldGuid = "a6de1dbbc59447428bef92100fd95d2d", NewGuid = DealPre, NewType = Action + "DealPreAction",
                AddFields = new[] { ("pickFromAnotherPile", "1") },
            },
            // Draw Post → Deal Post, take from target
            new Rule
            {
                OldGuid = "5aad3ed29329485f874756a75aaf4d66", NewGuid = DealPost, NewType = Action + "DealPostAction",
                AddFields = new[] { ("mode", "1") },
            },
            // Deal To Dest Post → Deal Post, split among targets
            new Rule
            {
                OldGuid = "f0cd0c8454901cb488e587128a5039c3", NewGuid = DealPost, NewType = Action + "DealPostAction",
                AddFields = new[] { ("mode", "2") },
            },
            // Request Server → Send Flow Signal
            new Rule
            {
                OldGuid = "a4135baef09a24647a32afc6ad771b9a", NewGuid = SendFlowSignal, NewType = Action + "SendFlowSignalAction",
                RenameFields = new[] { ("response", "text") },
            },
            // Compare Score Against Multiple → Compare Score, against every chosen pile
            new Rule
            {
                OldGuid = "efa7f9d970834f93b87eccd660975967", NewGuid = CompareScore, NewType = Condition + "CompareScoreCondition",
                AddFields = new[] { ("control", "1") },
            },
            // Wait For Group Event → Wait Event, from every chosen player
            new Rule
            {
                OldGuid = "bbfae0f6025b409cb609ae7dfe403b50", NewGuid = WaitEvent, NewType = Condition + "WaitEventCondition",
                AddFields = new[] { ("from", "1") },
            },
            // All Same Suit → Suit Match, every card must match
            new Rule
            {
                OldGuid = "a4a30f00fd9847f49c70d2d713e6b214", NewGuid = SuitMatch, NewType = "Mustaverse.DEAL.Modifier.SuitMatchCondition",
                RenameFields = new[] { ("minCards", "minStack") },
                // 5 = no particular suit, written out so the asset does not depend on the field's default
                AddFields = new[] { ("requiredSuit", "5"), ("everyCardMustMatch", "1") },
            },
            // Set System Lock (was Update BlackBoard): a list of switches became one switch
            new Rule
            {
                OldGuid = SetSystemLock, NewGuid = SetSystemLock, NewType = Action + "SetSystemLockAction",
                Custom = ListOfSwitchesToOneSwitch,
            },
        };

        /// <summary> Blocks that were removed with nothing taking over; their assets cannot be converted. </summary>
        private static readonly Dictionary<string, string> Retired = new Dictionary<string, string>
        {
            ["84a3054583f1c4cbe8b55cba6460b7e0"] = "HandRankCondition",
            ["b40506070809a0b0c0d0e0f101112131"] = "SuitFlushCondition",
            ["1de3de8a12014d5a99a5ff2c0adc691f"] = "CheckHandPatternCondition",
        };

        /// <summary> Renamed blocks (same script identity): only the stored type label changes. </summary>
        private static readonly (string from, string to)[] RenamedTypes =
        {
            (Action + "UpdateBlackBoardAction", Action + "SetSystemLockAction"),
            (Condition + "EndOfTurnCondition", Condition + "PlayerInputDoneCondition"),
            (Condition + "CheckGameOverCondition", Condition + "EliminatedCountCondition"),
            (Condition + "CheckDefeatedCondition", Condition + "PlayerEliminatedCondition"),
            (Action + "StartCountDownAction", Action + "WaitSecondsAction"),
            (Condition + "MatchScoreMultipleCondition", Condition + "ScoreMatchesNumberCondition"),
            (Action + "ProcessStatusAction", Action + "TriggerStatusesAction"),
            (Action + "ResetTileAction", Action + "ReshuffleSourceAction"),
            (Action + "RefreshDeckAction", Action + "RelayoutPileAction"),
            ("Mustaverse.DEAL.Status.SuitStackCondition", "Mustaverse.DEAL.Status.SuitMatchStatusCondition"),
            ("Mustaverse.DEAL.Status.NumberStackCondition", "Mustaverse.DEAL.Status.NumberMatchStatusCondition"),
            ("Mustaverse.DEAL.Status.ChainLengthCondition", "Mustaverse.DEAL.Status.NumberChainStatusCondition"),
            ("Mustaverse.DEAL.Status.CounterCondition", "Mustaverse.DEAL.Status.BattleCounterStatusCondition"),
            (Action + "UpdatePlayerPropertyFetchSystemAction", Action + "SetValueFromGameAction"),
            (Action + "UpdatePlayerPropertyIntAction", Action + "ChangeValueAction"),
            (Condition + "CheckPlayerPropertyIntCondition", Condition + "CompareValueCondition"),
            (Action + "ComparePropertyAction", Action + "AwardPointToWinnerAction"),
            (Action + "UpdateStateEventAction", Action + "SendFlowSignalAction"),
        };

        private static readonly Regex ScriptLine = new Regex(@"^  m_Script: \{fileID: 11500000, guid: ([0-9a-f]{32}), type: 3\}\s*$");
        private static readonly Regex LabelLine = new Regex(@"^  m_EditorClassIdentifier: (\S+)::(\S+)\s*$");
        private const string LabelPrefix = "  m_EditorClassIdentifier:";

        // ── The rule ───────────────────────────────────────────────────────────────

        /// <summary>
        /// One asset file's text, upgraded. Returns the same string when nothing applies.
        /// <paramref name="retired"/> gets the names of removed blocks the file still uses.
        /// </summary>
        public static string UpgradeText(string yaml, List<string> retired = null)
        {
            if (string.IsNullOrEmpty(yaml)) return yaml;
            string newline = yaml.Contains("\r\n") ? "\r\n" : "\n";
            var lines = yaml.Replace("\r\n", "\n").Split('\n').ToList();

            // Each "--- !u!" header starts one object; upgrade the objects one by one
            var starts = new List<int> { 0 };
            for (int i = 0; i < lines.Count; i++)
                if (lines[i].StartsWith("--- !u!", StringComparison.Ordinal)) starts.Add(i);
            starts.Add(lines.Count);

            bool changed = false;
            var result = new List<string>(lines.Count + 8);
            for (int s = 0; s + 1 < starts.Count; s++)
            {
                var document = lines.GetRange(starts[s], starts[s + 1] - starts[s]);
                changed |= UpgradeDocument(document, retired);
                result.AddRange(document);
            }
            return changed ? string.Join(newline, result) : yaml;
        }

        private static bool UpgradeDocument(List<string> document, List<string> retired)
        {
            int scriptAt = document.FindIndex(line => ScriptLine.IsMatch(line));
            if (scriptAt < 0) return false;
            string guid = ScriptLine.Match(document[scriptAt]).Groups[1].Value;

            if (Retired.TryGetValue(guid, out string retiredName))
            {
                retired?.Add(retiredName);
                return false;
            }

            bool changed = false;
            var rule = Rules.FirstOrDefault(r => r.OldGuid == guid);
            if (rule != null)
            {
                var before = new List<string>(document);
                if (rule.NewGuid != rule.OldGuid)
                    document[scriptAt] = document[scriptAt].Replace(rule.OldGuid, rule.NewGuid);
                foreach (var (from, to) in rule.RenameFields) RenameField(document, from, to);
                rule.Custom?.Invoke(document);
                foreach (var (key, value) in rule.AddFields) AddField(document, key, value);
                SetLabel(document, rule.NewType);
                changed = !before.SequenceEqual(document);
            }

            // A renamed block: same script, stale type label
            int labelAt = document.FindIndex(line => LabelLine.IsMatch(line));
            if (labelAt >= 0)
            {
                var match = LabelLine.Match(document[labelAt]);
                foreach (var (from, to) in RenamedTypes)
                {
                    if (match.Groups[2].Value != from) continue;
                    document[labelAt] = $"{LabelPrefix} {match.Groups[1].Value}::{to}";
                    changed = true;
                    break;
                }
            }
            return changed;
        }

        /// <summary> Top-level fields of an object are indented by exactly two spaces. </summary>
        private static int FieldAt(List<string> document, string key) =>
            document.FindIndex(line => line.StartsWith("  " + key + ":", StringComparison.Ordinal));

        private static void RenameField(List<string> document, string from, string to)
        {
            int at = FieldAt(document, from);
            if (at < 0 || FieldAt(document, to) >= 0) return;
            document[at] = "  " + to + document[at].Substring(2 + from.Length);
        }

        private static void AddField(List<string> document, string key, string value)
        {
            if (FieldAt(document, key) >= 0) return;
            // After the last non-empty line, so a trailing newline stays where it was
            int at = document.Count;
            while (at > 0 && document[at - 1].Length == 0) at--;
            document.Insert(at, $"  {key}: {value}");
        }

        private static void SetLabel(List<string> document, string fullTypeName)
        {
            int at = document.FindIndex(line => LabelLine.IsMatch(line));
            if (at < 0) return; // older assets leave the label empty; nothing to refresh
            string assembly = LabelLine.Match(document[at]).Groups[1].Value;
            document[at] = $"{LabelPrefix} {assembly}::{fullTypeName}";
        }

        /// <summary> "actorParams: 01" (a list whose first entry was the switch) → "locked: 1". </summary>
        private static void ListOfSwitchesToOneSwitch(List<string> document)
        {
            int at = FieldAt(document, "actorParams");
            if (at < 0 || FieldAt(document, "locked") >= 0) return;
            string bytes = document[at].Substring("  actorParams:".Length).Trim();
            // A list of true/false is stored as two hex digits per entry
            bool locked = bytes.Length >= 2 && bytes.Substring(0, 2) != "00";
            document[at] = "  locked: " + (locked ? "1" : "0");
        }

        // ── Files ──────────────────────────────────────────────────────────────────

        private static readonly string[] Extensions = { ".asset", ".prefab", ".unity" };

        /// <summary> Upgrades every asset under <paramref name="folder"/>. With <paramref name="write"/> off, only reports. </summary>
        public static Report UpgradeFolder(string folder, bool write, Report report = null)
        {
            report ??= new Report();
            if (!Directory.Exists(folder)) return report;
            foreach (string path in Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            {
                if (!Extensions.Contains(Path.GetExtension(path))) continue;
                report.FilesScanned++;
                string text;
                try { text = File.ReadAllText(path); }
                catch (IOException) { continue; }
                // Binary or unrelated files never mention a script
                if (!text.Contains("m_Script: {fileID: 11500000")) continue;

                var retired = new List<string>();
                string upgraded = UpgradeText(text, retired);
                string shown = path.Replace('\\', '/');
                if (retired.Count > 0) report.UsesRetiredBlock.Add($"{shown} ({string.Join(", ", retired.Distinct())})");
                if (ReferenceEquals(upgraded, text) || upgraded == text) continue;
                report.Changed.Add(shown);
                if (write) File.WriteAllText(path, upgraded, new UTF8Encoding(false));
            }
            return report;
        }

        /// <summary> Upgrades the open project's Assets folder and reimports what changed. </summary>
        public static Report UpgradeProject(bool write = true)
        {
            var report = UpgradeFolder(Application.dataPath, write);
            if (write && report.Changed.Count > 0) AssetDatabase.Refresh();
            return report;
        }

        /// <summary>
        /// Menu entry: looks first (nothing written), says what it found, and rewrites the assets only
        /// after the user agrees. The full report goes to the Console.
        /// </summary>
        [MenuItem("Tools/DEAL/Blocks/Upgrade Block Assets")]
        public static void UpgradeFromMenu()
        {
            var preview = UpgradeProject(write: false);
            Debug.Log("[DealBlockUpgrade] (looked, nothing written) " + preview);
            if (preview.Changed.Count == 0)
            {
                EditorUtility.DisplayDialog("Upgrade Block Assets",
                    "No block asset needs upgrading." +
                    (preview.UsesRetiredBlock.Count > 0 ? $"\n\n{preview.UsesRetiredBlock.Count} file(s) still use a block that was removed with no replacement; they are listed in the Console." : ""),
                    "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Upgrade Block Assets",
                    $"{preview.Changed.Count} asset file(s) use blocks that were merged or renamed and will be rewritten in place. " +
                    "The list is in the Console. Commit or back up the project first.",
                    "Upgrade", "Cancel"))
                return;
            var report = UpgradeProject(write: true);
            Debug.Log("[DealBlockUpgrade] " + report);
        }

        public static void UpgradeBatch()
        {
            var args = Environment.GetCommandLineArgs();
            bool dryRun = args.Contains("-dealUpgradeDryRun");
            var folders = new List<string>();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-dealUpgradePath") folders.Add(args[i + 1]);
            if (folders.Count == 0) folders.Add(Application.dataPath);

            var report = new Report();
            foreach (string folder in folders) UpgradeFolder(folder, !dryRun, report);
            if (!dryRun && report.Changed.Count > 0) AssetDatabase.Refresh();
            Debug.Log("[DealBlockUpgrade] " + (dryRun ? "(dry run) " : "") + report);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
