using System.Collections.Generic;
using System.Text;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Status;

namespace Mustaverse.DEAL.Blocks
{
    /// <summary>
    /// Small vocabulary shared by block descriptions, so "at least", "the current player" or "×1.5"
    /// read the same everywhere and in both languages.
    /// </summary>
    public static class DealText
    {
        /// <summary>Language used by <see cref="IDealBlock.Describe"/>. Tools set it around a pass.</summary>
        public static DealLanguage Language { get; set; } = DealLanguage.English;

        public static bool IsChinese => Language == DealLanguage.TraditionalChinese;

        /// <summary>The English or the Chinese text, by <see cref="Language"/>.</summary>
        public static string Pick(string english, string chinese) => IsChinese ? chinese : english;

        /// <summary>Runs <paramref name="body"/> with <see cref="Language"/> set, then restores it.</summary>
        public static T In<T>(DealLanguage language, System.Func<T> body)
        {
            var before = Language;
            Language = language;
            try { return body(); }
            finally { Language = before; }
        }

        /// <summary>"≥ 3" / "= 2" / "&lt; 5".</summary>
        public static string Compare(ComparisonOp op, int value) => Symbol(op) + " " + value;

        public static string Symbol(ComparisonOp op)
        {
            switch (op)
            {
                case ComparisonOp.Equal: return "=";
                case ComparisonOp.NotEqual: return "≠";
                case ComparisonOp.GreaterThan: return ">";
                case ComparisonOp.GreaterThanOrEqual: return "≥";
                case ComparisonOp.LessThan: return "<";
                case ComparisonOp.LessThanOrEqual: return "≤";
                default: return op.ToString();
            }
        }

        /// <summary>A score change as a designer writes it: "+40", "-10", "×2", "÷2", "= 250", "×1.5".</summary>
        public static string Change(NumberModifyType operation, int value)
        {
            switch (operation)
            {
                case NumberModifyType.Add: return (value >= 0 ? "+" : "") + value;
                case NumberModifyType.Minus: return (value >= 0 ? "-" : "+") + System.Math.Abs(value);
                case NumberModifyType.Multiply: return "×" + value;
                case NumberModifyType.Divide: return "÷" + value;
                case NumberModifyType.Set: return "= " + value;
                case NumberModifyType.ScalePermille: return "×" + NumberModifyMath.FormatPermille(value);
                default: return operation + " " + value;
            }
        }

        /// <summary>Who an <see cref="ActionActorParams"/> points at: "the current player", "system pile 0".</summary>
        public static string Actor(ActionActorParams actor)
        {
            if (actor == null) return Pick("nobody", "（未指定）");
            string index = actor.specificIndex != null && actor.specificIndex.Length > 0
                ? " " + string.Join(",", actor.specificIndex)
                : "";
            switch (actor.type)
            {
                case ActionActor.NextPlayer: return Pick("the next player", "下一位玩家");
                case ActionActor.CurrentPlayer: return Pick("the current player", "當前玩家");
                case ActionActor.LastPlayer: return Pick("the previous player", "上一位玩家");
                case ActionActor.SpecificPlayer: return Pick("player" + index, "玩家" + index);
                case ActionActor.AllPlayer: return Pick("every player", "所有玩家");
                case ActionActor.SystemTile: return Pick("card source" + index, "牌源" + index);
                case ActionActor.SystemDeck: return Pick("system pile" + index, "系統牌區" + index);
                case ActionActor.Host: return Pick("the host", "主機");
                case ActionActor.LocalPlayer: return Pick("the local player", "本機玩家");
                default: return Pick(actor.type + index, actor.type + index);
            }
        }

        /// <summary>"A and B and C" / "A、B 且 C".</summary>
        public static string JoinAnd(IReadOnlyList<string> parts) =>
            Join(parts, Pick(" and ", "，且"));

        /// <summary>"A or B" / "A 或 B".</summary>
        public static string JoinOr(IReadOnlyList<string> parts) =>
            Join(parts, Pick(" or ", " 或 "));

        /// <summary>"A; B" / "A；B".</summary>
        public static string JoinThen(IReadOnlyList<string> parts) =>
            Join(parts, Pick("; ", "；"));

        private static string Join(IReadOnlyList<string> parts, string separator)
        {
            if (parts == null || parts.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < parts.Count; i++)
            {
                if (string.IsNullOrEmpty(parts[i])) continue;
                if (sb.Length > 0) sb.Append(separator);
                sb.Append(parts[i]);
            }
            return sb.ToString();
        }
    }
}
