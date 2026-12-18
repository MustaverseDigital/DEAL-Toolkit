using System;
using System.Linq;
using Mustaverse.DEAL.Blocks;
using UnityEditor;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools.UI
{
    /// <summary>Preferences &gt; DEAL: which theme DEAL's editor tools use. Stored per user, never in the project.</summary>
    internal static class DealThemeSettings
    {
        [SettingsProvider]
        public static SettingsProvider Create()
        {
            return new SettingsProvider("Preferences/DEAL", SettingsScope.User)
            {
                label = "DEAL",
                keywords = new[] { "DEAL", "Theme", "UI" },
                guiHandler = _ => Draw(),
            };
        }

        private static void Draw()
        {
            var names = DealThemes.Names.ToArray();
            if (names.Length == 0)
            {
                EditorGUILayout.HelpBox(DealText.Pick(
                    "No theme found. Theme sheets are named DealTheme_<Name>.uss.",
                    "找不到主題。主題檔的名稱是 DealTheme_<名稱>.uss。"), MessageType.Warning);
                return;
            }

            string current = DealThemes.Current;
            int index = Math.Max(0, Array.IndexOf(names, current));
            EditorGUILayout.Space(6);
            int picked = EditorGUILayout.Popup(new GUIContent(DealText.Pick("Theme", "主題")), index, names);
            if (picked != index) DealThemes.Current = names[picked];

            string stored = DealThemes.StoredChoice;
            if (!string.IsNullOrEmpty(stored) && !DealThemes.Exists(stored))
            {
                EditorGUILayout.HelpBox(DealText.Pick(
                    $"The chosen theme \"{stored}\" is not in this project; using {DealThemes.DefaultTheme}.",
                    $"選擇的主題「{stored}」不在這個專案裡，改用 {DealThemes.DefaultTheme}。"), MessageType.Info);
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(DealText.Pick(
                "To add a theme, copy a DealTheme_*.uss file, rename it, change its values and put it anywhere in the project.",
                "要加主題：複製一個 DealTheme_*.uss，改名、改數值，放在專案任何地方。"), EditorStyles.wordWrappedMiniLabel);

            if (GUILayout.Button(DealText.Pick("Open UI Gallery", "開啟介面樣式表"), GUILayout.Width(180)))
                DealUiGalleryWindow.Open();
        }
    }
}
