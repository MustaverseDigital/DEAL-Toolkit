using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mustaverse.DEAL.EditorTools.BuildPlan;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools.PlanCard
{
    /// <summary> One line of what an apply did, in the order it happened. </summary>
    [Serializable]
    public sealed class DealPlanLine
    {
        /// <summary> "create", "update" (a file written), or a stage: "fields", "flow", "save". </summary>
        public string What;
        public string Id;
        public string Type;
        /// <summary> Project path of the file written; empty for a stage. </summary>
        public string Path;

        public bool IsFile => !string.IsNullOrEmpty(Path);
    }

    /// <summary>
    /// One apply of a plan and what it leaves behind: the restore point taken before anything was written, every
    /// step as it happened, how it ended, and a fingerprint of the output folder right after, so files changed
    /// later by hand can be named before a restore throws them away.
    /// </summary>
    [Serializable]
    public sealed class DealPlanApplication
    {
        public string PlanPath;
        public string OutputFolder;
        public string RestorePoint;
        /// <summary> When the restore point was taken (local time, as the executor names its folder). </summary>
        public string RestorePointTime;
        public List<DealPlanLine> Lines = new List<DealPlanLine>();
        public bool Succeeded;
        /// <summary> Why it stopped, when it did not succeed: the executor's problems or the error that stopped it. </summary>
        public string Failure;
        public int Created;
        public int Updated;
        [SerializeField] private List<string> fingerprintPaths = new List<string>();
        [SerializeField] private List<string> fingerprintHashes = new List<string>();

        /// <summary>
        /// Where the last apply is kept: in the project's Library, next to the executor's restore points, so the
        /// way back survives closing the editor and nothing is left in this machine's settings.
        /// </summary>
        public static string StorePath = "Library/DealBuildPlan/PlanCard/last-apply.json";

        public DateTime? RestorePointTaken =>
            DateTime.TryParseExact(RestorePointTime, "yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : (DateTime?)null;

        /// <summary>
        /// Applies <paramref name="json"/>. A restore point of the output folder is taken first. <paramref name="onLine"/>
        /// hears each step as it happens; if it (or anything else) throws, the apply stops where it is, nothing is
        /// tried again, and <see cref="Lines"/> says what was already done.
        /// </summary>
        public static DealPlanApplication Apply(string json, DealBuildPlanOptions options, string planPath, Action<DealPlanLine> onLine)
        {
            var run = new DealPlanApplication { PlanPath = planPath, OutputFolder = DealPlanPreview.NormalizeFolder(options.OutputFolder) };
            void Add(DealPlanLine line)
            {
                run.Lines.Add(line);
                onLine?.Invoke(line);
            }

            try
            {
                run.RestorePoint = DealBuildPlanExecutor.TakeRestorePoint(run.OutputFolder);
                run.RestorePointTime = Path.GetFileName(run.RestorePoint);
                Remember(run);

                var apply = new DealBuildPlanOptions
                {
                    OutputFolder = run.OutputFolder,
                    PlanFolder = options.PlanFolder,
                    Values = options.Values,
                    TakeRestorePoint = false,
                    Written = step => Add(new DealPlanLine { What = step.Change, Id = step.Id, Type = step.Type, Path = step.Path }),
                    Stage = stage => Add(new DealPlanLine { What = stage }),
                };
                var report = DealBuildPlanExecutor.Apply(json, apply);
                if (!report.Ok)
                {
                    run.Failure = string.Join("\n", report.Problems);
                    Remember(run);
                    return run;
                }
                run.Succeeded = true;
            }
            catch (Exception e)
            {
                run.Failure = e.Message;
                // Whatever was written stays as it is until the user chooses to restore
                AssetDatabase.Refresh();
                Remember(run);
                return run;
            }

            // A part is written into its file after the file itself: each file counts once, by its first line
            var files = run.Lines.Where(l => l.IsFile).GroupBy(l => l.Path, StringComparer.Ordinal).Select(g => g.First()).ToList();
            run.Created = files.Count(l => l.What == "create");
            run.Updated = files.Count(l => l.What == "update");
            run.TakeFingerprint();
            Remember(run);
            return run;
        }

        // ── Files changed after the apply ──────────────────────────────────────────

        private void TakeFingerprint()
        {
            fingerprintPaths.Clear();
            fingerprintHashes.Clear();
            foreach (var pair in Fingerprint(OutputFolder))
            {
                fingerprintPaths.Add(pair.Key);
                fingerprintHashes.Add(pair.Value);
            }
        }

        /// <summary>
        /// Files in the output folder that differ from how the apply left them: changed, added or deleted since.
        /// Restoring throws these changes away, so they are named first. Empty when the apply did not finish
        /// (there is no "after" to compare with).
        /// </summary>
        public List<string> ChangedSinceApply()
        {
            var changed = new List<string>();
            if (!Succeeded) return changed;
            AssetDatabase.SaveAssets();
            var now = Fingerprint(OutputFolder);
            var then = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < fingerprintPaths.Count; i++) then[fingerprintPaths[i]] = fingerprintHashes[i];
            foreach (var pair in now)
                if (!then.TryGetValue(pair.Key, out var hash) || hash != pair.Value) changed.Add(pair.Key);
            foreach (var path in then.Keys)
                if (!now.ContainsKey(path)) changed.Add(path);
            changed.Sort(StringComparer.Ordinal);
            return changed;
        }

        private static Dictionary<string, string> Fingerprint(string folder)
        {
            var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return hashes;
            using (var sha = SHA1.Create())
                foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                    hashes[file.Replace('\\', '/')] = Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file)));
            return hashes;
        }

        // ── Restoring ──────────────────────────────────────────────────────────────

        public bool CanRestore => !string.IsNullOrEmpty(RestorePoint) && Directory.Exists(RestorePoint);

        /// <summary> Puts the output folder back as it was before the apply (the executor's restore), and forgets this apply. </summary>
        public void Restore()
        {
            DealBuildPlanExecutor.Restore(RestorePoint);
            Forget();
        }

        // ── Kept in the project (a script reload, Play Mode or a restart must not lose the way back) ──

        private static void Remember(DealPlanApplication run)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StorePath) ?? ".");
            File.WriteAllText(StorePath, JsonUtility.ToJson(run, true));
        }

        /// <summary> The last apply in this project that can still be restored (its restore point is still there), or null. </summary>
        public static DealPlanApplication Last()
        {
            if (!File.Exists(StorePath)) return null;
            try
            {
                var run = JsonUtility.FromJson<DealPlanApplication>(File.ReadAllText(StorePath));
                return run != null && run.CanRestore ? run : null;
            }
            catch (Exception) { return null; }
        }

        public static void Forget()
        {
            if (File.Exists(StorePath)) File.Delete(StorePath);
        }
    }
}
