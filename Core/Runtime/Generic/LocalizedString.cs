using System;
using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// A serializable string wrapper that supports optional localization.
    /// When localization is enabled, resolution is delegated to a pluggable
    /// <see cref="Resolver"/> callback. If no resolver is registered the raw key is returned.
    /// This allows the DEAL core to remain independent of any localization subsystem.
    /// </summary>
    [Serializable]
    public struct LocalizedString : IEquatable<LocalizedString>
    {
        // ── Pluggable resolver ────────────────────────────────────────────
        /// <summary>
        /// Signature: (string key) → localized value.
        /// Register from your localization bootstrap to enable key resolution.
        /// </summary>
        public static Func<string, string> Resolver { get; set; }

        /// <summary>
        /// Signature: (string key, object[] args) → formatted localized value.
        /// </summary>
        public static Func<string, object[], string> ResolverWithArgs { get; set; }

        // ── Serialized fields (must match the old Mustaverse.DEAL.Localization.LocalizedString layout) ──
        [SerializeField] private bool useLocalization;
        [SerializeField] private string key;
        [SerializeField] private string rawString;
        [SerializeField] private string[] args;

        public string Key => key;
        public string RawString => rawString;
        public bool UseLocalization => useLocalization;

        /// <summary>原始參數(未解析)。給需要單獨顯示某個參數 —— 例如觸發條件名 —— 的 UI 用。</summary>
        public System.Collections.Generic.IReadOnlyList<string> Args => args ?? System.Array.Empty<string>();

        /// <summary>解析第 index 個參數:{KEY} 形式走 Resolver,其餘原樣回傳;越界回空字串。</summary>
        public string ResolveArg(int index)
        {
            if (args == null || index < 0 || index >= args.Length) return string.Empty;
            string arg = args[index];
            if (!string.IsNullOrEmpty(arg) && arg.StartsWith("{") && arg.EndsWith("}"))
            {
                string subKey = arg.Substring(1, arg.Length - 2);
                return Resolver != null ? Resolver(subKey) : subKey;
            }
            return arg ?? string.Empty;
        }

        public LocalizedString(string key, bool useLocalization = false, params string[] args)
        {
            this.key = useLocalization ? key : string.Empty;
            this.rawString = useLocalization ? string.Empty : key;
            this.useLocalization = useLocalization;
            this.args = args;
        }

        public bool IsEmpty => useLocalization ? string.IsNullOrEmpty(key) : string.IsNullOrEmpty(rawString);

        public string Resolve()
        {
            if (!useLocalization) return rawString;
            if (string.IsNullOrEmpty(key)) return string.Empty;

            if (args != null && args.Length > 0)
            {
                var processedArgs = new object[args.Length];
                for (int i = 0; i < args.Length; i++)
                {
                    string arg = args[i];
                    if (!string.IsNullOrEmpty(arg) && arg.StartsWith("{") && arg.EndsWith("}"))
                    {
                        string subKey = arg.Substring(1, arg.Length - 2);
                        processedArgs[i] = Resolver != null ? Resolver(subKey) : subKey;
                    }
                    else
                    {
                        processedArgs[i] = arg;
                    }
                }

                return ResolverWithArgs != null ? ResolverWithArgs(key, processedArgs) : key;
            }

            return Resolver != null ? Resolver(key) : key;
        }

        public override string ToString() => Resolve();

        public bool Equals(LocalizedString other) =>
            string.Equals(key, other.key, StringComparison.Ordinal) &&
            string.Equals(rawString, other.rawString, StringComparison.Ordinal) &&
            useLocalization == other.useLocalization;

        public override bool Equals(object obj) => obj is LocalizedString other && Equals(other);
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = key == null ? 0 : StringComparer.Ordinal.GetHashCode(key);
                hash = hash * 397 ^ (rawString == null ? 0 : StringComparer.Ordinal.GetHashCode(rawString));
                hash = hash * 397 ^ useLocalization.GetHashCode();
                return hash;
            }
        }

        public static implicit operator LocalizedString(string key) => new(key);
        public static implicit operator string(LocalizedString s) => s.Resolve();
    }
}

