using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Mustaverse.DEAL.Pattern
{
    /// <summary>
    /// 圖案評估結果 (result of a <see cref="PatternEvaluator"/> pass).
    /// Holds every match with a stable ordering (Type asc, then Key asc) and
    /// round-trips through <see cref="Serialize"/> / <see cref="Deserialize"/>
    /// so it can be snapshotted into a CustomProperty for status conditions.
    /// </summary>
    public class PatternResult
    {
        private readonly List<PatternMatch> _matches;

        /// <summary>Every match with StackCount &gt;= 1 (chains &gt;= 2), ordered by Type then Key.</summary>
        public IReadOnlyList<PatternMatch> Matches => _matches;

        public PatternResult(List<PatternMatch> matches)
        {
            _matches = matches ?? new List<PatternMatch>();
        }

        /// <summary>Empty result — never null, never throws.</summary>
        public static PatternResult Empty => new PatternResult(new List<PatternMatch>());

        /// <summary>
        /// Returns the highest-<c>StackCount</c> match of the given type.
        /// Ties broken by lowest Key (matches list ordering).
        /// </summary>
        public bool TryGetBest(PatternType type, out PatternMatch match)
        {
            bool found = false;
            match = default;
            for (int i = 0; i < _matches.Count; i++)
            {
                var m = _matches[i];
                if (m.Type != type) continue;
                if (!found || m.StackCount > match.StackCount)
                {
                    match = m;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>Returns the match of the given type and key, if present.</summary>
        public bool TryGet(PatternType type, int key, out PatternMatch match)
        {
            match = default;
            for (int i = 0; i < _matches.Count; i++)
            {
                if (_matches[i].Type == type && _matches[i].Key == key)
                {
                    match = _matches[i];
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Stable, ordered serialization: entries joined with '|'.
        /// SuitMatch   → "S:{key}:{stack}"
        /// NumberMatch → "N:{key}:{stack}"
        /// NumberChain → "C:{startKey}:{stack}:{cardCount}"
        /// ExactMatch  → "E:{composedKey}:{stack}"          (V2; key = number*100+suit)
        /// SuitChain   → "SC:{composedKey}:{stack}:{cardCount}" (V2)
        /// Ordered by Type asc then Key asc (matches list is already ordered).
        /// V2 group multiplicity = repeated identical entries (one per group).
        /// Pre-v2 readers ignore the unknown E/SC tokens.
        /// </summary>
        public string Serialize()
        {
            if (_matches.Count == 0) return string.Empty;

            var sb = new StringBuilder(_matches.Count * 8);
            for (int i = 0; i < _matches.Count; i++)
            {
                if (i > 0) sb.Append('|');
                var m = _matches[i];
                switch (m.Type)
                {
                    case PatternType.SuitMatch:
                        sb.Append("S:").Append(m.Key).Append(':').Append(m.StackCount);
                        break;
                    case PatternType.NumberMatch:
                        sb.Append("N:").Append(m.Key).Append(':').Append(m.StackCount);
                        break;
                    case PatternType.NumberChain:
                        sb.Append("C:").Append(m.Key).Append(':').Append(m.StackCount)
                          .Append(':').Append(m.CardCount);
                        break;
                    case PatternType.ExactMatch:
                        sb.Append("E:").Append(m.Key).Append(':').Append(m.StackCount);
                        break;
                    case PatternType.SuitChain:
                        sb.Append("SC:").Append(m.Key).Append(':').Append(m.StackCount)
                          .Append(':').Append(m.CardCount);
                        break;
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// Parse a <see cref="Serialize"/> string back into a result.
        /// Malformed / empty input yields an empty result (never throws, never null).
        /// </summary>
        public static PatternResult Deserialize(string s)
        {
            var matches = new List<PatternMatch>();
            if (string.IsNullOrEmpty(s)) return new PatternResult(matches);

            var entries = s.Split('|');
            foreach (var entry in entries)
            {
                if (string.IsNullOrEmpty(entry)) continue;
                var parts = entry.Split(':');
                if (parts.Length < 3) continue;

                switch (parts[0])
                {
                    case "S":
                        if (TryParse(parts[1], out int sKey) && TryParse(parts[2], out int sStack))
                            matches.Add(new PatternMatch
                            {
                                Type = PatternType.SuitMatch,
                                Key = sKey,
                                StackCount = sStack,
                                CardCount = sStack,
                            });
                        break;
                    case "N":
                        if (TryParse(parts[1], out int nKey) && TryParse(parts[2], out int nStack))
                            matches.Add(new PatternMatch
                            {
                                Type = PatternType.NumberMatch,
                                Key = nKey,
                                StackCount = nStack,
                                CardCount = nStack,
                            });
                        break;
                    case "C":
                        if (parts.Length >= 4 &&
                            TryParse(parts[1], out int cKey) &&
                            TryParse(parts[2], out int cStack) &&
                            TryParse(parts[3], out int cCards))
                            matches.Add(new PatternMatch
                            {
                                Type = PatternType.NumberChain,
                                Key = cKey,
                                StackCount = cStack,
                                CardCount = cCards,
                            });
                        break;
                    case "E":
                        if (TryParse(parts[1], out int eKey) && TryParse(parts[2], out int eStack))
                            matches.Add(new PatternMatch
                            {
                                Type = PatternType.ExactMatch,
                                Key = eKey,
                                StackCount = eStack,
                                CardCount = eStack,
                            });
                        break;
                    case "SC":
                        if (parts.Length >= 4 &&
                            TryParse(parts[1], out int scKey) &&
                            TryParse(parts[2], out int scStack) &&
                            TryParse(parts[3], out int scCards))
                            matches.Add(new PatternMatch
                            {
                                Type = PatternType.SuitChain,
                                Key = scKey,
                                StackCount = scStack,
                                CardCount = scCards,
                            });
                        break;
                }
            }
            return new PatternResult(matches);
        }

        private static bool TryParse(string s, out int value)
            => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
