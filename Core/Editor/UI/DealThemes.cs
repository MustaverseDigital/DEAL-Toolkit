using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.EditorTools.UI
{
    /// <summary>
    /// Themes for DEAL's editor tools. A theme is a style sheet named <c>DealTheme_&lt;Name&gt;.uss</c>,
    /// anywhere in the project, that only sets the <c>--deal-*</c> variables on <c>:root</c>.
    /// The choice is kept in the user's own editor settings (<see cref="EditorPrefs"/>), never in the project.
    /// </summary>
    /// <remarks>
    /// A window themes itself with one call in <c>CreateGUI</c>: <c>DealThemes.Attach(rootVisualElement);</c>
    /// From then on the components sheet and the current theme are on that root, and the theme sheet is
    /// swapped the moment <see cref="Current"/> changes.
    /// </remarks>
    public static class DealThemes
    {
        /// <summary>The theme used when nothing is chosen, or the chosen one is no longer in the project.</summary>
        public const string DefaultTheme = "Site";

        /// <summary>File name prefix of a theme sheet.</summary>
        public const string FilePrefix = "DealTheme_";

        /// <summary>File name of the sheet that holds every component rule.</summary>
        public const string ComponentsSheetName = "DealComponents";

        /// <summary>The <see cref="EditorPrefs"/> key that keeps the choice.</summary>
        public const string PrefsKey = "Mustaverse.DEAL.UI.Theme";

        /// <summary>Class put on every attached root; it gives the panel its own ground and text colour.</summary>
        public const string RootClass = "deal-root";

        /// <summary>Raised with the new theme's name after <see cref="Current"/> changed and every attached root was updated.</summary>
        public static event Action<string> Changed;

        private static readonly List<WeakReference<VisualElement>> Attached = new List<WeakReference<VisualElement>>();

        /// <summary>
        /// Names of the themes found in the project (the part of the file name after <c>DealTheme_</c>),
        /// <see cref="DefaultTheme"/> first, then by name.
        /// </summary>
        public static IReadOnlyList<string> Names
        {
            get
            {
                var names = new List<string>(FindThemePaths().Keys);
                names.Sort((a, b) =>
                {
                    bool aDefault = string.Equals(a, DefaultTheme, StringComparison.OrdinalIgnoreCase);
                    bool bDefault = string.Equals(b, DefaultTheme, StringComparison.OrdinalIgnoreCase);
                    if (aDefault != bDefault) return aDefault ? -1 : 1;
                    return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
                });
                return names;
            }
        }

        /// <summary>
        /// The theme in use. Reading it gives the stored choice if that theme is in the project, otherwise
        /// <see cref="DefaultTheme"/>. Setting it stores the choice, swaps the sheet on every attached root and
        /// raises <see cref="Changed"/> when the theme in use actually changes.
        /// </summary>
        public static string Current
        {
            get => Resolve(EditorPrefs.GetString(PrefsKey, DefaultTheme));
            set
            {
                if (string.IsNullOrEmpty(value)) value = DefaultTheme;
                string before = Current;
                EditorPrefs.SetString(PrefsKey, value);
                string after = Current;
                if (string.Equals(before, after, StringComparison.Ordinal)) return;
                ApplyToAttached(after);
                Changed?.Invoke(after);
            }
        }

        /// <summary>The choice as stored, even when that theme is gone. Empty when nothing was chosen.</summary>
        public static string StoredChoice => EditorPrefs.GetString(PrefsKey, "");

        /// <summary>True when a theme of this name is in the project.</summary>
        public static bool Exists(string name) => !string.IsNullOrEmpty(name) && FindThemePaths().ContainsKey(name);

        /// <summary>The style sheet of the named theme, or null.</summary>
        public static StyleSheet Sheet(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return FindThemePaths().TryGetValue(name, out var path) ? AssetDatabase.LoadAssetAtPath<StyleSheet>(path) : null;
        }

        /// <summary>Project path of the named theme's sheet, or null.</summary>
        public static string SheetPath(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return FindThemePaths().TryGetValue(name, out var path) ? path : null;
        }

        /// <summary>The sheet that holds every component rule (<c>DealComponents.uss</c>).</summary>
        public static StyleSheet ComponentsSheet
        {
            get
            {
                string path = ComponentsSheetPath;
                return path != null ? AssetDatabase.LoadAssetAtPath<StyleSheet>(path) : null;
            }
        }

        /// <summary>Project path of <c>DealComponents.uss</c>, or null.</summary>
        public static string ComponentsSheetPath
        {
            get
            {
                foreach (var guid in AssetDatabase.FindAssets(ComponentsSheetName + " t:StyleSheet"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (IsUss(path) && Path.GetFileNameWithoutExtension(path) == ComponentsSheetName) return path;
                }
                return null;
            }
        }

        /// <summary>
        /// Themes <paramref name="root"/>: adds the components sheet and the current theme's sheet, and keeps
        /// the theme sheet in step with <see cref="Current"/>. Calling it again on the same root is harmless.
        /// </summary>
        public static void Attach(VisualElement root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            root.AddToClassList(RootClass);
            var components = ComponentsSheet;
            if (components != null && !root.styleSheets.Contains(components)) root.styleSheets.Add(components);
            Apply(root, Current);
            if (!IsAttached(root)) Attached.Add(new WeakReference<VisualElement>(root));
        }

        /// <summary>Stops keeping <paramref name="root"/> in step; its sheets stay as they are.</summary>
        public static void Detach(VisualElement root)
        {
            for (int i = Attached.Count - 1; i >= 0; i--)
            {
                if (!Attached[i].TryGetTarget(out var target) || target == root) Attached.RemoveAt(i);
            }
        }

        /// <summary>The theme sheet currently on <paramref name="root"/>, or null.</summary>
        public static StyleSheet ThemeSheetOn(VisualElement root)
        {
            if (root == null) return null;
            for (int i = 0; i < root.styleSheets.count; i++)
            {
                var sheet = root.styleSheets[i];
                if (IsThemeSheet(sheet)) return sheet;
            }
            return null;
        }

        private static bool IsAttached(VisualElement root)
        {
            foreach (var reference in Attached)
            {
                if (reference.TryGetTarget(out var target) && target == root) return true;
            }
            return false;
        }

        private static void ApplyToAttached(string theme)
        {
            for (int i = Attached.Count - 1; i >= 0; i--)
            {
                if (Attached[i].TryGetTarget(out var root)) Apply(root, theme);
                else Attached.RemoveAt(i);
            }
        }

        private static void Apply(VisualElement root, string theme)
        {
            for (int i = root.styleSheets.count - 1; i >= 0; i--)
            {
                var sheet = root.styleSheets[i];
                if (IsThemeSheet(sheet)) root.styleSheets.Remove(sheet);
            }
            var next = Sheet(theme);
            if (next != null) root.styleSheets.Add(next);

            // Drawn marks paint with their resolved colour; ask them to paint again with the new one.
            root.Query<DealMark>().ForEach(mark => mark.MarkDirtyRepaint());
        }

        private static bool IsThemeSheet(StyleSheet sheet) =>
            sheet != null && sheet.name.StartsWith(FilePrefix, StringComparison.Ordinal);

        private static string Resolve(string stored)
        {
            if (Exists(stored)) return Canonical(stored);
            return DefaultTheme;
        }

        private static string Canonical(string name)
        {
            foreach (var key in FindThemePaths().Keys)
            {
                if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) return key;
            }
            return name;
        }

        private static bool IsUss(string path) => path.EndsWith(".uss", StringComparison.OrdinalIgnoreCase);

        /// <summary>Theme name → sheet path. Two files with the same theme name: the first found wins.</summary>
        private static Dictionary<string, string> FindThemePaths()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var guid in AssetDatabase.FindAssets(FilePrefix + " t:StyleSheet"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!IsUss(path)) continue;
                string file = Path.GetFileNameWithoutExtension(path);
                if (!file.StartsWith(FilePrefix, StringComparison.Ordinal)) continue;
                string name = file.Substring(FilePrefix.Length);
                if (name.Length == 0 || map.ContainsKey(name)) continue;
                map.Add(name, path);
            }
            return map;
        }
    }
}
