using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Blocks
{
    /// <summary>
    /// The description every block has before anyone writes a better one: the type's one-sentence
    /// summary followed by the asset's field values. Reads fields by reflection, so it never goes
    /// stale and a block added by a game is described from the first day.
    /// </summary>
    public static class DealBlockDescriber
    {
        private const int MaxListItems = 6;

        /// <summary>"What it does (field = value, field = value)" for <paramref name="block"/>.</summary>
        public static string Generic(UnityEngine.Object block)
        {
            if (block == null) return "";
            var type = block.GetType();
            var attribute = type.GetCustomAttribute<DealBlockAttribute>(false);
            string head = attribute != null && !string.IsNullOrEmpty(attribute.SummaryIn(DealText.Language))
                ? attribute.SummaryIn(DealText.Language)
                : DisplayName(type);

            var fields = SerializedFields(type);
            if (fields.Count == 0) return head;

            var sb = new StringBuilder(head.TrimEnd('.', '。', ' '));
            sb.Append(DealText.Pick(" (", "（"));
            for (int i = 0; i < fields.Count; i++)
            {
                if (i > 0) sb.Append(DealText.Pick(", ", "，"));
                object value;
                try { value = fields[i].GetValue(block); }
                catch (Exception) { value = null; }
                sb.Append(Nicify(fields[i].Name)).Append(" = ").Append(Format(value));
            }
            sb.Append(DealText.Pick(")", "）"));
            return sb.ToString();
        }

        /// <summary>The block's name as a designer sees it: "Deal Pre" for <c>DealPreAction</c>.</summary>
        public static string DisplayName(Type type)
        {
            if (type == null) return "";
            string name = type.Name;
            foreach (var suffix in new[] { "CounterSO", "ProviderSO", "Action", "Condition", "Effect", "Status", "SO" })
            {
                if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal))
                {
                    name = name.Substring(0, name.Length - suffix.Length);
                    break;
                }
            }
            return Nicify(name);
        }

        /// <summary>
        /// The fields Unity serialises on <paramref name="type"/>, base class first, in declaration order:
        /// public instance fields and non-public ones marked <see cref="SerializeField"/>.
        /// </summary>
        public static List<FieldInfo> SerializedFields(Type type)
        {
            var chain = new List<Type>();
            for (var t = type; t != null && t != typeof(ScriptableObject) && t != typeof(UnityEngine.Object) && t != typeof(object); t = t.BaseType)
                chain.Insert(0, t);

            var fields = new List<FieldInfo>();
            foreach (var t in chain)
            {
                var declared = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                Array.Sort(declared, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
                foreach (var f in declared)
                {
                    if (f.IsStatic || f.IsInitOnly || f.IsLiteral) continue;
                    if (f.IsDefined(typeof(NonSerializedAttribute), false)) continue;
                    if (f.IsDefined(typeof(HideInInspector), false)) continue;
                    if (!f.IsPublic && !f.IsDefined(typeof(SerializeField), false) && !f.IsDefined(typeof(SerializeReference), false)) continue;
                    fields.Add(f);
                }
            }
            return fields;
        }

        /// <summary>A field value as text: names for assets and enums, "the current player" for actors, "[a, b]" for lists.</summary>
        public static string Format(object value)
        {
            if (value == null) return DealText.Pick("none", "無");
            if (value is UnityEngine.Object unityObject)
                return unityObject == null ? DealText.Pick("none", "無") : unityObject.name;
            if (value is string s) return "\"" + s + "\"";
            if (value is bool b) return b ? DealText.Pick("yes", "是") : DealText.Pick("no", "否");
            if (value is ActionActorParams actor) return DealText.Actor(actor);
            if (value is Enum) return value.ToString();
            if (value is IFormattable formattable) return formattable.ToString(null, CultureInfo.InvariantCulture);
            if (value is IEnumerable enumerable)
            {
                var sb = new StringBuilder("[");
                int count = 0;
                foreach (var item in enumerable)
                {
                    if (count == MaxListItems) { sb.Append(", …"); break; }
                    if (count > 0) sb.Append(", ");
                    sb.Append(Format(item));
                    count++;
                }
                return sb.Append(']').ToString();
            }
            return Nicify(value.GetType().Name);
        }

        /// <summary>"minStack" → "min stack", "ActionType" → "action type", "HPRatio" → "HP ratio".</summary>
        public static string Nicify(string identifier)
        {
            if (string.IsNullOrEmpty(identifier)) return "";
            identifier = identifier.TrimStart('_');
            var sb = new StringBuilder(identifier.Length + 8);
            for (int i = 0; i < identifier.Length; i++)
            {
                char c = identifier[i];
                bool upper = char.IsUpper(c);
                bool startsWord = i > 0 && upper &&
                                  (!char.IsUpper(identifier[i - 1]) ||
                                   (i + 1 < identifier.Length && char.IsLower(identifier[i + 1])));
                if (startsWord) sb.Append(' ');
                bool acronym = upper && ((i + 1 < identifier.Length && char.IsUpper(identifier[i + 1])) ||
                                         (i > 0 && char.IsUpper(identifier[i - 1]) &&
                                          (i + 1 == identifier.Length || !char.IsLower(identifier[i + 1]))));
                sb.Append(upper && !acronym && i > 0 ? char.ToLowerInvariant(c) : c);
            }
            return sb.ToString();
        }
    }
}
