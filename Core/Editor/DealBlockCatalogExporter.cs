using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mustaverse.DEAL.Blocks;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools
{
    /// <summary>
    /// Writes the block catalogue (<see cref="DealBlockCatalog"/>) to files: a JSON list for tools and
    /// two Markdown pages for people (English and Traditional Chinese).
    ///
    /// <see cref="ExportFramework"/> writes the framework's own blocks into its Documentation folder;
    /// <see cref="IsFrameworkUpToDate"/> tells whether those files still match the code, so a forgotten
    /// re-export is caught. A game calls <see cref="Export"/> with its own assemblies and folder to get
    /// the same pages for the blocks it added.
    ///
    /// Batch mode: <c>-executeMethod Mustaverse.DEAL.EditorTools.DealBlockCatalogExporter.ExportFrameworkBatch</c>
    /// and <c>…VerifyFrameworkBatch</c> (exit code 1 when the files are out of date).
    /// </summary>
    public static class DealBlockCatalogExporter
    {
        public const string JsonFile = "Catalog/blocks.json";
        public const string EnglishFile = "BLOCKS.md";
        public const string ChineseFile = "BLOCKS.zh-TW.md";

        private static readonly string[] FrameworkAssemblies = { "Mustaverse.DEAL.Runtime", "Mustaverse.DEAL.Poker" };

        /// <summary>The framework's Documentation folder, wherever the framework is installed.</summary>
        public static string FrameworkDocumentationFolder()
        {
            foreach (var guid in AssetDatabase.FindAssets("Mustaverse.DEAL.Runtime t:AssemblyDefinitionAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (!path.EndsWith("/Core/Runtime/Mustaverse.DEAL.Runtime.asmdef", StringComparison.Ordinal)) continue;
                return path.Substring(0, path.Length - "/Core/Runtime/Mustaverse.DEAL.Runtime.asmdef".Length) + "/Documentation";
            }
            return null;
        }

        public static Assembly[] LoadedFrameworkAssemblies() =>
            AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => FrameworkAssemblies.Contains(a.GetName().Name))
                .ToArray();

        /// <summary>The three files for <paramref name="assemblies"/>, keyed by path relative to the output folder.</summary>
        public static Dictionary<string, string> Render(IEnumerable<Assembly> assemblies, string englishTitle, string chineseTitle)
        {
            var catalog = DealBlockCatalog.Build(assemblies);
            return new Dictionary<string, string>
            {
                [JsonFile] = DealBlockCatalog.ToJson(catalog),
                [EnglishFile] = DealBlockCatalog.ToMarkdown(catalog, DealLanguage.English, englishTitle),
                [ChineseFile] = DealBlockCatalog.ToMarkdown(catalog, DealLanguage.TraditionalChinese, chineseTitle),
            };
        }

        /// <summary>Writes the catalogue of <paramref name="assemblies"/> into <paramref name="folder"/>. Returns the files written.</summary>
        public static List<string> Export(IEnumerable<Assembly> assemblies, string folder, string englishTitle, string chineseTitle)
        {
            var written = new List<string>();
            foreach (var file in Render(assemblies, englishTitle, chineseTitle))
            {
                string path = folder.TrimEnd('/') + "/" + file.Key;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, file.Value, new System.Text.UTF8Encoding(false));
                written.Add(path);
            }
            AssetDatabase.Refresh();
            return written;
        }

        /// <summary>Whether the files in <paramref name="folder"/> match what the code produces now.</summary>
        public static bool IsUpToDate(IEnumerable<Assembly> assemblies, string folder, string englishTitle, string chineseTitle,
                                      out string message)
        {
            var stale = new List<string>();
            foreach (var file in Render(assemblies, englishTitle, chineseTitle))
            {
                string path = folder.TrimEnd('/') + "/" + file.Key;
                if (!File.Exists(path) || Normalize(File.ReadAllText(path)) != Normalize(file.Value)) stale.Add(file.Key);
            }
            message = stale.Count == 0
                ? $"block catalogue in {folder} is up to date"
                : $"block catalogue in {folder} is out of date ({string.Join(", ", stale)}) — export it again";
            return stale.Count == 0;
        }

        private const string FrameworkTitle = "DEAL building blocks";
        private const string FrameworkTitleZh = "DEAL 積木目錄";

        public static List<string> ExportFramework()
        {
            string folder = FrameworkDocumentationFolder();
            if (folder == null) throw new InvalidOperationException("DEAL's Core/Runtime assembly definition was not found.");
            var written = Export(LoadedFrameworkAssemblies(), folder, FrameworkTitle, FrameworkTitleZh);
            var missing = DealBlockCatalog.MissingSummaries(DealBlockCatalog.Build(LoadedFrameworkAssemblies()));
            Debug.Log($"[DealBlockCatalog] wrote {written.Count} files to {folder}" +
                      (missing.Count > 0 ? $"; {missing.Count} block(s) have no description yet: {string.Join(", ", missing.Select(m => m.type))}" : ""));
            return written;
        }

        public static bool IsFrameworkUpToDate(out string message)
        {
            string folder = FrameworkDocumentationFolder();
            if (folder == null)
            {
                message = "DEAL's Core/Runtime assembly definition was not found";
                return false;
            }
            return IsUpToDate(LoadedFrameworkAssemblies(), folder, FrameworkTitle, FrameworkTitleZh, out message);
        }

        public static void ExportFrameworkBatch()
        {
            ExportFramework();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        public static void VerifyFrameworkBatch()
        {
            bool ok = IsFrameworkUpToDate(out string message);
            if (ok) Debug.Log("[DealBlockCatalog] " + message);
            else Debug.LogError("[DealBlockCatalog] " + message);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        private static string Normalize(string text) => text.Replace("\r\n", "\n");
    }
}
