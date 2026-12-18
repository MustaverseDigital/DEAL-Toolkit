using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Modifier;
using Mustaverse.DEAL.Scoring;
using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.Blocks
{
    /// <summary>One serialised field of a block, as a designer sees it in the inspector.</summary>
    [Serializable]
    public class DealBlockField
    {
        public string name = "";
        public string type = "";
        public string tooltip = "";
        /// <summary>The choices, when the field is an enum.</summary>
        public string[] options = Array.Empty<string>();
    }

    /// <summary>One building block: what it is, what it does, how to create it, what it asks for.</summary>
    [Serializable]
    public class DealBlockEntry
    {
        public string type = "";
        public string fullName = "";
        public string assembly = "";
        /// <summary><see cref="DealBlockKind"/> by name.</summary>
        public string kind = "";
        /// <summary><see cref="DealBlockIntent"/> by name; empty when the block has no <see cref="DealBlockAttribute"/>.</summary>
        public string intent = "";
        /// <summary>A shared base that cannot be created as an asset.</summary>
        public bool isAbstract;
        public string baseType = "";
        public string summary = "";
        public string summaryZh = "";
        public string notes = "";
        public string notesZh = "";
        /// <summary>Path under Assets ▸ Create; empty when the block is not offered there.</summary>
        public string createMenu = "";
        /// <summary>The block writes its own sentence instead of the generic one.</summary>
        public bool describesItself;
        public DealBlockField[] fields = Array.Empty<DealBlockField>();
    }

    [Serializable]
    public class DealBlockCatalogData
    {
        public int formatVersion = 1;
        public DealBlockEntry[] blocks = Array.Empty<DealBlockEntry>();
    }

    /// <summary>
    /// The catalogue of building blocks, built from the code by reflection: every type that plugs into
    /// one of the block sockets (<see cref="DealBlockKind"/>), with its <see cref="DealBlockAttribute"/>
    /// sentence, its create-menu path and its fields with their tooltips.
    ///
    /// It is generated, never written by hand, so it cannot disagree with the code. The same data feeds
    /// the JSON a tool or an automated helper reads to pick an existing block instead of writing a new
    /// one, and the Markdown a designer reads. A game calls <see cref="Build"/> with its own assemblies
    /// to get the same thing for the blocks it added.
    /// </summary>
    public static class DealBlockCatalog
    {
        private static readonly (Type type, DealBlockKind kind)[] Sockets =
        {
            (typeof(ModifierCondition), DealBlockKind.CardCondition),
            (typeof(ModifierEffect), DealBlockKind.CardEffect),
            (typeof(StatusSO), DealBlockKind.Status),
            (typeof(StatusTriggerCondition), DealBlockKind.StatusCondition),
            (typeof(ScriptableAction), DealBlockKind.FlowAction),
            (typeof(ScriptableCondition), DealBlockKind.FlowCondition),
            (typeof(ScoreCounterSO), DealBlockKind.ScoreCounter),
            (typeof(SystemPropertyProviderSO), DealBlockKind.PropertyProvider),
        };

        /// <summary>
        /// Which socket <paramref name="type"/> plugs into; false when it is not a block (or is a socket itself).
        /// A ScriptableObject that plugs into no socket but carries a <see cref="DealBlockAttribute"/> is data a
        /// block reads (<see cref="DealBlockKind.DataAsset"/>).
        /// </summary>
        public static bool TryGetKind(Type type, out DealBlockKind kind)
        {
            kind = default;
            if (type == null || !type.IsClass || type.IsGenericTypeDefinition) return false;
            foreach (var socket in Sockets)
            {
                if (type == socket.type) return false;
                if (socket.type.IsAssignableFrom(type))
                {
                    kind = socket.kind;
                    return true;
                }
            }
            if (typeof(ScriptableObject).IsAssignableFrom(type) && type.GetCustomAttribute<DealBlockAttribute>(false) != null)
            {
                kind = DealBlockKind.DataAsset;
                return true;
            }
            return false;
        }

        /// <summary>Every block type in <paramref name="assemblies"/>, sorted by kind and then by name.</summary>
        public static List<Type> FindBlockTypes(IEnumerable<Assembly> assemblies)
        {
            var found = new List<Type>();
            if (assemblies == null) return found;
            foreach (var assembly in assemblies)
            {
                if (assembly == null) continue;
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                foreach (var type in types)
                {
                    if (type != null && TryGetKind(type, out _)) found.Add(type);
                }
            }
            found.Sort((a, b) =>
            {
                TryGetKind(a, out var ka);
                TryGetKind(b, out var kb);
                int byKind = ((int)ka).CompareTo((int)kb);
                if (byKind != 0) return byKind;
                int byName = string.CompareOrdinal(a.Name, b.Name);
                return byName != 0 ? byName : string.CompareOrdinal(a.FullName, b.FullName);
            });
            return found;
        }

        public static DealBlockCatalogData Build(IEnumerable<Assembly> assemblies)
        {
            var entries = new List<DealBlockEntry>();
            foreach (var type in FindBlockTypes(assemblies))
            {
                // A base class cannot be created as an asset, so it is not something a reader can pick
                if (type.IsAbstract) continue;
                entries.Add(Describe(type));
            }
            return new DealBlockCatalogData { blocks = entries.ToArray() };
        }

        /// <summary>The catalogue entry for one block type.</summary>
        public static DealBlockEntry Describe(Type type)
        {
            TryGetKind(type, out var kind);
            var attribute = type.GetCustomAttribute<DealBlockAttribute>(false);
            var menu = type.GetCustomAttribute<CreateAssetMenuAttribute>(false);
            var entry = new DealBlockEntry
            {
                type = type.Name,
                fullName = type.FullName ?? type.Name,
                assembly = type.Assembly.GetName().Name,
                kind = kind.ToString(),
                intent = attribute != null ? attribute.Intent.ToString() : "",
                isAbstract = type.IsAbstract,
                baseType = type.BaseType != null ? type.BaseType.Name : "",
                summary = attribute != null ? attribute.Summary : "",
                summaryZh = attribute != null ? attribute.SummaryZh : "",
                notes = attribute != null ? attribute.Notes : "",
                notesZh = attribute != null ? attribute.NotesZh : "",
                createMenu = menu != null && !string.IsNullOrEmpty(menu.menuName) ? menu.menuName : "",
                describesItself = DescribesItself(type),
            };

            var fields = new List<DealBlockField>();
            foreach (var field in DealBlockDescriber.SerializedFields(type))
            {
                var tooltip = field.GetCustomAttribute<TooltipAttribute>(false);
                var fieldType = field.FieldType;
                var elementType = fieldType.IsArray ? fieldType.GetElementType() : fieldType;
                fields.Add(new DealBlockField
                {
                    name = field.Name,
                    type = TypeName(fieldType),
                    tooltip = tooltip != null ? OneLine(tooltip.tooltip) : "",
                    options = elementType != null && elementType.IsEnum ? Enum.GetNames(elementType) : Array.Empty<string>(),
                });
            }
            entry.fields = fields.ToArray();
            return entry;
        }

        /// <summary>Creatable blocks that have no sentence yet, or only one language of it.</summary>
        public static List<DealBlockEntry> MissingSummaries(DealBlockCatalogData data)
        {
            var missing = new List<DealBlockEntry>();
            if (data == null) return missing;
            foreach (var block in data.blocks)
            {
                if (block.isAbstract) continue;
                if (string.IsNullOrWhiteSpace(block.summary) || string.IsNullOrWhiteSpace(block.summaryZh)) missing.Add(block);
            }
            return missing;
        }

        public static string ToJson(DealBlockCatalogData data) =>
            JsonUtility.ToJson(data, true).Replace("\r\n", "\n") + "\n";

        // ─── Markdown ────────────────────────────────────────────────

        private static readonly DealBlockIntent[] IntentOrder =
        {
            DealBlockIntent.Setup, DealBlockIntent.DealAndDraw, DealBlockIntent.MoveAndDiscard,
            DealBlockIntent.TurnAndFlow, DealBlockIntent.PlayerChoice, DealBlockIntent.Evaluate,
            DealBlockIntent.Score, DealBlockIntent.Betting, DealBlockIntent.CardChange, DealBlockIntent.Status, DealBlockIntent.Combat,
            DealBlockIntent.WinLose, DealBlockIntent.Presentation, DealBlockIntent.Data,
        };

        public static string IntentTitle(DealBlockIntent intent, DealLanguage language)
        {
            bool zh = language == DealLanguage.TraditionalChinese;
            switch (intent)
            {
                case DealBlockIntent.Setup: return zh ? "準備牌局" : "Set up the table";
                case DealBlockIntent.DealAndDraw: return zh ? "發牌與抽牌" : "Deal and draw";
                case DealBlockIntent.MoveAndDiscard: return zh ? "移牌、棄牌、回收" : "Move, discard, recycle";
                case DealBlockIntent.TurnAndFlow: return zh ? "回合與流程" : "Turns and flow";
                case DealBlockIntent.PlayerChoice: return zh ? "讓玩家做決定" : "Ask the player";
                case DealBlockIntent.Evaluate: return zh ? "判定與比較" : "Judge and compare";
                case DealBlockIntent.Score: return zh ? "計分" : "Score";
                case DealBlockIntent.Betting: return zh ? "下注與籌碼" : "Bets and chips";
                case DealBlockIntent.CardChange: return zh ? "改變牌面" : "Change the cards";
                case DealBlockIntent.Status: return zh ? "持續狀態" : "Lasting effects";
                case DealBlockIntent.Combat: return zh ? "戰鬥單位與傷害" : "Units and damage";
                case DealBlockIntent.WinLose: return zh ? "勝負" : "Win and lose";
                case DealBlockIntent.Presentation: return zh ? "畫面表現" : "Tell the screen";
                case DealBlockIntent.Data: return zh ? "數值讀寫" : "Stored values";
                default: return intent.ToString();
            }
        }

        public static string KindTitle(DealBlockKind kind, DealLanguage language)
        {
            bool zh = language == DealLanguage.TraditionalChinese;
            switch (kind)
            {
                case DealBlockKind.CardCondition: return zh ? "卡片條件" : "Card condition";
                case DealBlockKind.CardEffect: return zh ? "卡片效果" : "Card effect";
                case DealBlockKind.Status: return zh ? "狀態" : "Status";
                case DealBlockKind.StatusCondition: return zh ? "狀態觸發條件" : "Status condition";
                case DealBlockKind.FlowAction: return zh ? "流程動作" : "Flow action";
                case DealBlockKind.FlowCondition: return zh ? "流程條件" : "Flow condition";
                case DealBlockKind.ScoreCounter: return zh ? "計分方式" : "Score counter";
                case DealBlockKind.PropertyProvider: return zh ? "系統數值來源" : "Value provider";
                case DealBlockKind.DataAsset: return zh ? "積木讀的資料" : "Data for a block";
                default: return kind.ToString();
            }
        }

        /// <summary>
        /// The catalogue as a page a designer can read: grouped by what they want to get done, one row
        /// per block with what it does, where to create it and what it asks for.
        /// </summary>
        public static string ToMarkdown(DealBlockCatalogData data, DealLanguage language, string title)
        {
            bool zh = language == DealLanguage.TraditionalChinese;
            var sb = new StringBuilder();
            sb.Append("# ").Append(title).Append("\n\n");
            sb.Append(zh
                ? "> 這份文件是從程式碼自動產生的，請不要手動修改。要改說明，就改該積木類別上的 `[DealBlock]`，再重新匯出。\n\n"
                : "> Generated from the code. Do not edit by hand: change the `[DealBlock]` attribute on the block's class and export again.\n\n");

            // Data a block reads is listed with the blocks it serves but not counted as a block.
            int creatable = 0;
            foreach (var block in data.blocks)
                if (!block.isAbstract && block.kind != nameof(DealBlockKind.DataAsset)) creatable++;
            sb.Append(zh
                ? $"共 {creatable} 種可以建立的積木，依「想做什麼」分組。每一種積木都是一個資產：在 Project 視窗按右鍵 ▸ Create，照「建立選單」的路徑建立，再填欄位。\n\n"
                : $"{creatable} blocks you can create, grouped by what you want to get done. Each block is an asset: right-click in the Project window ▸ Create, follow the menu path, then fill in the fields.\n\n");

            foreach (var intent in IntentOrder)
            {
                var group = new List<DealBlockEntry>();
                foreach (var block in data.blocks)
                    if (!block.isAbstract && block.intent == intent.ToString()) group.Add(block);
                if (group.Count == 0) continue;
                AppendGroup(sb, IntentTitle(intent, language), group, language);
            }

            var unlabelled = new List<DealBlockEntry>();
            foreach (var block in data.blocks)
                if (!block.isAbstract && string.IsNullOrEmpty(block.intent)) unlabelled.Add(block);
            if (unlabelled.Count > 0)
                AppendGroup(sb, zh ? "還沒有說明的積木" : "Blocks without a description yet", unlabelled, language);

            return sb.ToString();
        }

        private static void AppendGroup(StringBuilder sb, string heading, List<DealBlockEntry> group, DealLanguage language)
        {
            bool zh = language == DealLanguage.TraditionalChinese;
            sb.Append("## ").Append(heading).Append("\n\n");
            sb.Append(zh ? "| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |\n" : "| Block | Kind | What it does | Create menu | Fields |\n");
            sb.Append("|---|---|---|---|---|\n");
            foreach (var block in group)
            {
                Enum.TryParse(block.kind, out DealBlockKind kind);
                string summary = zh && !string.IsNullOrEmpty(block.summaryZh) ? block.summaryZh : block.summary;
                string notes = zh && !string.IsNullOrEmpty(block.notesZh) ? block.notesZh : block.notes;
                if (string.IsNullOrEmpty(summary)) summary = zh ? "（還沒有說明）" : "(no description yet)";
                if (!string.IsNullOrEmpty(notes)) summary += "<br>" + (zh ? "注意：" : "Note: ") + notes;

                var fields = new StringBuilder();
                foreach (var field in block.fields)
                {
                    if (fields.Length > 0) fields.Append("<br>");
                    fields.Append('`').Append(field.name).Append('`');
                    if (!string.IsNullOrEmpty(field.tooltip)) fields.Append(": ").Append(field.tooltip);
                }

                sb.Append("| `").Append(block.type).Append("` | ")
                  .Append(KindTitle(kind, language)).Append(" | ")
                  .Append(Cell(summary)).Append(" | ")
                  .Append(string.IsNullOrEmpty(block.createMenu) ? "—" : Cell(block.createMenu.Replace("/", " ▸ "))).Append(" | ")
                  .Append(fields.Length == 0 ? "—" : Cell(fields.ToString())).Append(" |\n");
            }
            sb.Append('\n');
        }

        // ─── helpers ─────────────────────────────────────────────────

        private static bool DescribesItself(Type type)
        {
            var method = type.GetMethod("Describe", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            if (method == null) return false;
            foreach (var socket in Sockets)
                if (method.DeclaringType == socket.type) return false;
            return true;
        }

        private static string TypeName(Type type)
        {
            if (type == null) return "";
            if (type.IsArray) return TypeName(type.GetElementType()) + "[]";
            if (type.IsGenericType)
            {
                var args = type.GetGenericArguments();
                var names = new string[args.Length];
                for (int i = 0; i < args.Length; i++) names[i] = TypeName(args[i]);
                string name = type.Name;
                int tick = name.IndexOf('`');
                if (tick >= 0) name = name.Substring(0, tick);
                return name + "<" + string.Join(", ", names) + ">";
            }
            if (type == typeof(int)) return "int";
            if (type == typeof(float)) return "float";
            if (type == typeof(bool)) return "bool";
            if (type == typeof(string)) return "string";
            return type.Name;
        }

        private static string OneLine(string text) =>
            string.IsNullOrEmpty(text) ? "" : text.Replace("\r", "").Replace("\n\n", " ").Replace("\n", " ").Trim();

        private static string Cell(string text) =>
            string.IsNullOrEmpty(text) ? "" : text.Replace("|", "\\|").Replace("\r", "").Replace("\n", " ");
    }
}
