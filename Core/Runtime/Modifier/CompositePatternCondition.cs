using Mustaverse.DEAL.Blocks;
using System;
using System.Collections.Generic;
using System.Text;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Pattern;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    /// <summary>
    /// 複合圖案條件 (composite pattern gate). Expresses multi-axis / multi-group patterns that a
    /// single SuitMatch / NumberMatch / NumberChain check cannot:
    /// <list type="bullet">
    /// <item>Two Pair    = 2 distinct NumberMatch groups, each stack ≥ 2.</item>
    /// <item>Full House  = one NumberMatch group ≥ 3 AND ≥ 2 groups ≥ 2 (trips + a second pair).</item>
    /// <item>Straight Flush = NumberChain length ≥ N AND SuitMatch stack ≥ N.</item>
    /// <item>Royal Flush = Straight Flush whose chain starts at a required Key.</item>
    /// <item>High Card   = "none of the above" — set Combine=Any + Invert.</item>
    /// </list>
    ///
    /// Reads the "myPatterns" CustomProperty (written each scoring pass by CombineEvalScoreAction
    /// via <see cref="PatternResult.Serialize"/>) off the LocalPlayer scoring deck, deserializes it,
    /// and evaluates a list of <see cref="PatternRequirement"/> combined with All/Any, optionally
    /// inverted. A single requirement makes this behave like the single-axis stack conditions, so
    /// this one type covers the whole poker-composite family without bespoke C# per hand.
    ///
    /// DEAL wording stays suit/number/chain; a game that names them differently (elements, runes) does so in its display only.
    /// </summary>
    [CreateAssetMenu(fileName = "CompositePatternCondition",
                     menuName = "DEAL/Modifier/Condition/Composite Pattern")]
    [DealBlock(DealBlockIntent.Evaluate,
        "Reads the patterns of the player's last evaluated hand, not the trait's own cards: true when its same-suit, same-number and run requirements are met, all-of or any-of; can be inverted.",
        "讀玩家最近一次評估的整手牌型，不是這個特性自己檢查的牌：同花色、同點數、連號的需求符合時成立，可設全部或任一，也可反向。")]
    public partial class CompositePatternCondition : ModifierCondition
    {
        public override string Describe()
        {
            if (!DealText.IsChinese) return DescribeForDesigner();
            if (requirements == null || requirements.Count == 0) return invert ? "永遠不成立" : "永遠成立";
            var parts = new List<string>();
            foreach (var requirement in requirements) parts.Add(requirement != null ? requirement.DescribeZh() : "?");
            string joined = string.Join(combine == CombineMode.All ? "，且" : " 或 ", parts);
            return invert ? "不符合（" + joined + "）" : joined;
        }

        /// <summary>How the requirement list is combined.</summary>
        public enum CombineMode
        {
            /// <summary>Every requirement must hold (logical AND).</summary>
            All = 0,
            /// <summary>At least one requirement must hold (logical OR).</summary>
            Any = 1,
        }

        /// <summary>
        /// One clause: "at least <see cref="minGroups"/> distinct groups of <see cref="type"/>
        /// reach <see cref="minStack"/>" (optionally restricted to a specific <see cref="requiredKey"/>).
        /// </summary>
        [Serializable]
        public class PatternRequirement
        {
            [Tooltip("Optional note for readability, e.g. \"the trips\" / \"the pair\". Not used in logic.")]
            public string label;

            [Tooltip("Which pattern axis. SuitMatch = same suit (Element), NumberMatch = same number " +
                     "(Rune), NumberChain = consecutive run (Rune Chain).")]
            public PatternType type = PatternType.NumberMatch;

            [Tooltip("Each qualifying group must reach this stack — card count for Suit/Number, " +
                     "chain length for Chain.")]
            [Min(1)] public int minStack = 2;

            [Tooltip("How many DISTINCT groups of this type must reach Min Stack. " +
                     "Two Pair = 2 groups of NumberMatch≥2; a plain pair = 1.")]
            [Min(1)] public int minGroups = 1;

            [Tooltip("When on, only groups whose Key equals Required Key are counted " +
                     "(suit int / number value / chain-start number). E.g. Royal = chain starting at 10.")]
            public bool matchKey = false;

            [Tooltip("Key required when Match Key is on.")]
            public int requiredKey = 0;

            /// <summary>Number of distinct matches of this type that satisfy the clause's thresholds.</summary>
            public int CountGroups(PatternResult result)
            {
                int n = 0;
                var matches = result.Matches;
                for (int i = 0; i < matches.Count; i++)
                {
                    var m = matches[i];
                    if (m.Type != type) continue;
                    if (m.StackCount < minStack) continue;
                    if (matchKey && m.Key != requiredKey) continue;
                    n++;
                }
                return n;
            }

            public bool IsMet(PatternResult result)
                => CountGroups(result) >= Mathf.Max(1, minGroups);

            public string Describe()
            {
                string axis = type switch
                {
                    PatternType.SuitMatch => "same-suit",
                    PatternType.NumberMatch => "same-number",
                    PatternType.NumberChain => "chain",
                    _ => type.ToString(),
                };
                var sb = new StringBuilder();
                sb.Append(Mathf.Max(1, minGroups)).Append('×').Append(axis)
                  .Append("≥").Append(minStack);
                if (matchKey) sb.Append(" (key=").Append(requiredKey).Append(')');
                if (!string.IsNullOrEmpty(label)) sb.Append(" [").Append(label).Append(']');
                return sb.ToString();
            }

            /// <summary><see cref="Describe"/> in Traditional Chinese: 「同花色 ≥ 3 張 ×2 組」.</summary>
            public string DescribeZh()
            {
                string axis = type switch
                {
                    PatternType.SuitMatch => "同花色",
                    PatternType.NumberMatch => "同點數",
                    PatternType.NumberChain => "連號",
                    _ => type.ToString(),
                };
                var sb = new StringBuilder();
                sb.Append(axis).Append(" ≥ ").Append(minStack).Append(" 張");
                if (Mathf.Max(1, minGroups) > 1) sb.Append(" ×").Append(minGroups).Append(" 組");
                if (matchKey) sb.Append("（指定 ").Append(requiredKey).Append("）");
                return sb.ToString();
            }
        }

        [Tooltip("All = every requirement must hold (AND). Any = at least one holds (OR).")]
        [SerializeField] private CombineMode combine = CombineMode.All;

        [Tooltip("Invert the final result. Combine=Any + Invert = \"none of these patterns\" " +
                 "(the High Card gate).")]
        [SerializeField] private bool invert = false;

        [SerializeField] private List<PatternRequirement> requirements = new List<PatternRequirement>();

        public override bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards)
        {
            var result = ReadLocalPlayerPatterns();
            bool pass = Matches(result, requirements, combine, invert);
            // Mirror CheckHandCondition: a failed gate clears the buffer so no downstream
            // effect fires on a non-matching hand.
            if (!pass && checkCards != null) checkCards.Clear();
            return pass;
        }

        /// <summary>
        /// Pure evaluation core — no engine state, so it is shared by a future status-side twin
        /// and directly unit-testable. Empty requirement list: All ⇒ true (vacuous), Any ⇒ false.
        /// </summary>
        public static bool Matches(PatternResult result, IReadOnlyList<PatternRequirement> reqs,
                                   CombineMode mode, bool invert)
        {
            result ??= PatternResult.Empty;

            bool combined;
            if (reqs == null || reqs.Count == 0)
            {
                combined = mode == CombineMode.All;
            }
            else if (mode == CombineMode.All)
            {
                combined = true;
                for (int i = 0; i < reqs.Count; i++)
                {
                    if (reqs[i] == null) continue;
                    if (!reqs[i].IsMet(result)) { combined = false; break; }
                }
            }
            else // Any
            {
                combined = false;
                for (int i = 0; i < reqs.Count; i++)
                {
                    if (reqs[i] != null && reqs[i].IsMet(result)) { combined = true; break; }
                }
            }

            return invert ? !combined : combined;
        }

        /// <summary>Plain-language summary for editor tooling (seeds the M3 self-describing pass).</summary>
        public string DescribeForDesigner()
        {
            if (requirements == null || requirements.Count == 0)
                return invert ? "always fails" : "always passes";

            var sb = new StringBuilder();
            sb.Append(invert ? "NOT (" : "");
            sb.Append(combine == CombineMode.All ? "ALL of: " : "ANY of: ");
            for (int i = 0; i < requirements.Count; i++)
            {
                if (i > 0) sb.Append(combine == CombineMode.All ? " AND " : " OR ");
                sb.Append(requirements[i]?.Describe() ?? "?");
            }
            if (invert) sb.Append(')');
            return sb.ToString();
        }

        /// <summary>Paid edition: the patterns of the hand being previewed, while a score preview runs.</summary>
        static partial void PreviewPatterns(ref bool previewing, ref PatternResult patterns);

        private static PatternResult ReadLocalPlayerPatterns()
        {
            // 付費版的預覽走訪中:讀 scope 裡這一手剛評好的圖案,而不是 holder 上
            // 結算時才會寫入(或殘留上一輪)的屬性。值與結算時寫入的相同。
            bool previewing = false;
            PatternResult previewed = null;
            PreviewPatterns(ref previewing, ref previewed);
            if (previewing) return previewed;

            var engine = DealEngine.Instance;
            if (engine == null || engine.StateMachineComponent == null) return PatternResult.Empty;

            var decks = engine.StateMachineComponent.GetActorDeck(
                new ActionActorParams { type = ActionActor.LocalPlayer });
            if (decks == null) return PatternResult.Empty;

            for (int i = 0; i < decks.Length; i++)
            {
                var d = decks[i];
                if (d == null) continue;
                // myPatterns is written with SetCustomProperty; fall back to the local getter
                // to match the status-side readers.
                var prop = d.GetCustomProperty("myPatterns") ?? d.GetLocalCustomProperty("myPatterns");
                if (prop?.value is string s && !string.IsNullOrEmpty(s))
                    return PatternResult.Deserialize(s);
            }
            return PatternResult.Empty;
        }
    }
}
