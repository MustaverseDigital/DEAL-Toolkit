using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Mustaverse.DEAL.EditorTools.Table
{
    /// <summary>What a group of piles on the table is.</summary>
    public enum DealTableGroupKind
    {
        /// <summary>The table's own piles (a board, a discard pile, a pot).</summary>
        Table = 0,
        /// <summary>Card sources: where cards are dealt from.</summary>
        Sources = 1,
        /// <summary>The piles of one seat.</summary>
        Seat = 2,
        /// <summary>Cards that belong to no pile at this moment (a card on its way from one pile to another).</summary>
        Other = 3,
    }

    /// <summary>One card as the table window shows it.</summary>
    [Serializable]
    public sealed class DealTableCard
    {
        /// <summary>Stays the same for this card while it moves between piles.</summary>
        public string Id = "";
        /// <summary>1 (ace) to 13 (king); 0 when the card has no rank.</summary>
        public int Rank;
        /// <summary>Spade, Heart, Diamond, Club, or empty when the card has no suit.</summary>
        public string Suit = "";
        /// <summary>The card's data name, shown for a card without rank and suit.</summary>
        public string Name = "";
        /// <summary>True when this device may not see the card's data.</summary>
        public bool Unknown;

        public DealTableCard Clone() => (DealTableCard)MemberwiseClone();
    }

    /// <summary>One stored value of a pile, as text.</summary>
    [Serializable]
    public sealed class DealTableValue
    {
        public string Name = "";
        public string Value = "";
    }

    /// <summary>A pile with its cards in order (bottom first, top last) and its stored values.</summary>
    [Serializable]
    public sealed class DealTablePile
    {
        /// <summary>Unique on the table, e.g. "seat0/Hand", "table/Board", "source/Deck".</summary>
        public string Key = "";
        /// <summary>The pile's own name, e.g. "Hand".</summary>
        public string Name = "";
        public List<DealTableCard> Cards = new List<DealTableCard>();
        /// <summary>Sorted by name.</summary>
        public List<DealTableValue> Values = new List<DealTableValue>();

        public string GetValue(string name)
        {
            foreach (var v in Values) if (v.Name == name) return v.Value;
            return null;
        }

        /// <summary>Sets a value, keeping the list sorted by name.</summary>
        public void SetValue(string name, string value)
        {
            foreach (var v in Values)
            {
                if (v.Name != name) continue;
                v.Value = value ?? "";
                return;
            }
            int at = 0;
            while (at < Values.Count && string.CompareOrdinal(Values[at].Name, name) < 0) at++;
            Values.Insert(at, new DealTableValue { Name = name, Value = value ?? "" });
        }
    }

    /// <summary>A group of piles: the table's own, the card sources, or one seat's.</summary>
    [Serializable]
    public sealed class DealTableGroup
    {
        public DealTableGroupKind Kind;
        /// <summary>The seat for <see cref="DealTableGroupKind.Seat"/>, else -1.</summary>
        public int Seat = -1;
        /// <summary>The player's own name at that seat, if any.</summary>
        public string PlayerName = "";
        /// <summary>The seat is played on this device.</summary>
        public bool IsLocal;
        /// <summary>The seat is played by the computer.</summary>
        public bool IsComputer;
        public List<DealTablePile> Piles = new List<DealTablePile>();

        /// <summary>A stable key for remembering things about this group (e.g. "seat2").</summary>
        public string Key => Kind == DealTableGroupKind.Seat ? "seat" + Seat : Kind.ToString().ToLowerInvariant();

        public int CardCount
        {
            get
            {
                int n = 0;
                foreach (var p in Piles) n += p.Cards.Count;
                return n;
            }
        }
    }

    [Serializable]
    public sealed class DealTableStatus
    {
        public string Status = "";
        public string Owner = "";
        public int Stacks;
        public int Remaining;
    }

    [Serializable]
    public sealed class DealTableUnit
    {
        public string Id = "";
        public int Health;
        public int MaxHealth;
        public string Intent = "";
    }

    /// <summary>
    /// Everything on the table at one moment, described without any art: groups of piles, cards in order,
    /// stored values, whose turn it is, the flow state, statuses and units with health. The live game
    /// fills one in (<see cref="DealTableReader"/>); an add-on can hand the window one of its own.
    /// </summary>
    [Serializable]
    public sealed class DealTable
    {
        /// <summary>The flow state's name, or empty.</summary>
        public string State = "";
        /// <summary>Whose turn it is (seat index), or -1.</summary>
        public int Turn = -1;
        public List<DealTableGroup> Groups = new List<DealTableGroup>();
        public List<DealTableStatus> Statuses = new List<DealTableStatus>();
        public List<DealTableUnit> Units = new List<DealTableUnit>();

        /// <summary>The group of that kind (and seat), created when missing.</summary>
        public DealTableGroup Group(DealTableGroupKind kind, int seat = -1)
        {
            if (kind != DealTableGroupKind.Seat) seat = -1;
            foreach (var g in Groups)
                if (g.Kind == kind && g.Seat == seat) return g;
            var group = new DealTableGroup { Kind = kind, Seat = seat };
            Groups.Add(group);
            return group;
        }

        /// <summary>Adds an empty pile to the right group; its key is made unique on the table.</summary>
        public DealTablePile AddPile(DealTableGroupKind kind, int seat, string name)
        {
            string prefix = kind switch
            {
                DealTableGroupKind.Seat => "seat" + seat + "/",
                DealTableGroupKind.Sources => "source/",
                DealTableGroupKind.Other => "other/",
                _ => "table/",
            };
            string key = prefix + name;
            for (int i = 2; Pile(key) != null; i++) key = prefix + name + "#" + i;
            var pile = new DealTablePile { Key = key, Name = name ?? "" };
            Group(kind, seat).Piles.Add(pile);
            return pile;
        }

        /// <summary>The pile with that key, or null.</summary>
        public DealTablePile Pile(string key)
        {
            foreach (var g in Groups)
            foreach (var p in g.Piles)
                if (p.Key == key) return p;
            return null;
        }

        public int CardCount
        {
            get
            {
                int n = 0;
                foreach (var g in Groups) n += g.CardCount;
                return n;
            }
        }

        /// <summary>
        /// Puts the groups in reading order: the table, the card sources, the seats by number, the rest.
        /// Empty "other" groups are dropped.
        /// </summary>
        public void Arrange()
        {
            Groups.RemoveAll(g => g.Kind == DealTableGroupKind.Other && g.CardCount == 0);
            Groups.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : a.Seat.CompareTo(b.Seat));
        }

        /// <summary>A text that changes whenever anything the window shows changes.</summary>
        public string Signature()
        {
            var sb = new StringBuilder();
            sb.Append(State).Append('|').Append(Turn).Append('\n');
            foreach (var g in Groups)
            {
                sb.Append('#').Append(g.Key).Append(g.PlayerName).Append(g.IsLocal).Append(g.IsComputer).Append('\n');
                foreach (var p in g.Piles)
                {
                    sb.Append(p.Key).Append(':');
                    foreach (var c in p.Cards) sb.Append(c.Id).Append(c.Unknown ? "?" : "").Append(',');
                    foreach (var v in p.Values) sb.Append(v.Name).Append('=').Append(v.Value).Append(';');
                    sb.Append('\n');
                }
            }
            foreach (var s in Statuses) sb.Append(s.Status).Append('@').Append(s.Owner).Append(s.Stacks).Append('/').Append(s.Remaining).Append('\n');
            foreach (var u in Units) sb.Append(u.Id).Append(u.Health).Append('/').Append(u.MaxHealth).Append(u.Intent).Append('\n');
            return sb.ToString();
        }
    }

    /// <summary>What to mark as "just changed" on a table.</summary>
    public sealed class DealTableMarks
    {
        /// <summary>Ids of cards that arrived in the pile they are in.</summary>
        public readonly HashSet<string> Cards = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>"pile key|value name" → the value before (null when the value is new).</summary>
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>Keys of piles that lost cards.</summary>
        public readonly HashSet<string> PilesThatLost = new HashSet<string>(StringComparer.Ordinal);
        public bool TurnChanged;
        public bool StateChanged;
        /// <summary>Ids of units whose health or intent changed.</summary>
        public readonly HashSet<string> Units = new HashSet<string>(StringComparer.Ordinal);

        public static string ValueKey(string pileKey, string valueName) => pileKey + "|" + valueName;

        public bool IsEmpty => Cards.Count == 0 && Values.Count == 0 && PilesThatLost.Count == 0 && !TurnChanged && !StateChanged && Units.Count == 0;

        public bool CardChanged(string id) => id != null && Cards.Contains(id);

        public bool ValueChanged(string pileKey, string name, out string before) => Values.TryGetValue(ValueKey(pileKey, name), out before);
    }

    /// <summary>What changed between two moments of a table.</summary>
    public static class DealTableChanges
    {
        /// <summary>
        /// Marks every card of <paramref name="after"/> that is new or sits in another pile than in
        /// <paramref name="before"/>, every value that is new or different, piles that lost cards, and a
        /// change of turn or state. With no <paramref name="before"/> nothing is marked.
        /// </summary>
        public static DealTableMarks Between(DealTable before, DealTable after)
        {
            var marks = new DealTableMarks();
            if (before == null || after == null) return marks;

            var wasIn = new Dictionary<string, string>(StringComparer.Ordinal);
            var countBefore = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var g in before.Groups)
            foreach (var p in g.Piles)
            {
                countBefore[p.Key] = p.Cards.Count;
                foreach (var c in p.Cards)
                    if (!string.IsNullOrEmpty(c.Id)) wasIn[c.Id] = p.Key;
            }

            foreach (var g in after.Groups)
            foreach (var p in g.Piles)
            {
                foreach (var c in p.Cards)
                {
                    if (string.IsNullOrEmpty(c.Id)) continue;
                    if (!wasIn.TryGetValue(c.Id, out var pile) || pile != p.Key) marks.Cards.Add(c.Id);
                }
                var old = before.Pile(p.Key);
                foreach (var v in p.Values)
                {
                    string was = old?.GetValue(v.Name);
                    if (was == null || was != v.Value) marks.Values[DealTableMarks.ValueKey(p.Key, v.Name)] = was;
                }
            }

            // a pile lost cards when one of its cards now sits elsewhere or is gone
            var nowIn = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var g in after.Groups)
            foreach (var p in g.Piles)
            foreach (var c in p.Cards)
                if (!string.IsNullOrEmpty(c.Id)) nowIn[c.Id] = p.Key;
            foreach (var pair in wasIn)
                if (!nowIn.TryGetValue(pair.Key, out var pile) || pile != pair.Value) marks.PilesThatLost.Add(pair.Value);

            marks.TurnChanged = before.Turn != after.Turn;
            marks.StateChanged = before.State != after.State;

            var unitsBefore = new Dictionary<string, DealTableUnit>(StringComparer.Ordinal);
            foreach (var u in before.Units) unitsBefore[u.Id] = u;
            foreach (var u in after.Units)
            {
                if (!unitsBefore.TryGetValue(u.Id, out var b) || b.Health != u.Health || b.MaxHealth != u.MaxHealth || b.Intent != u.Intent)
                    marks.Units.Add(u.Id);
            }
            return marks;
        }
    }

    /// <summary>How a card reads on a chip.</summary>
    public static class DealCardText
    {
        /// <summary>"A", "2" … "10", "J", "Q", "K"; empty for a card without rank.</summary>
        public static string Rank(int rank)
        {
            switch (rank)
            {
                case 1:
                case 14: return "A";
                case 11: return "J";
                case 12: return "Q";
                case 13: return "K";
                default: return rank > 0 ? rank.ToString(CultureInfo.InvariantCulture) : "";
            }
        }

        /// <summary>♠ ♥ ♦ ♣ for the four suits; the suit's own name otherwise.</summary>
        public static string Suit(string suit)
        {
            switch (suit)
            {
                case "Spade": return "♠";
                case "Heart": return "♥";
                case "Diamond": return "♦";
                case "Club": return "♣";
                default: return suit ?? "";
            }
        }

        /// <summary>Hearts and diamonds are red.</summary>
        public static bool IsRed(string suit) => suit == "Heart" || suit == "Diamond";

        /// <summary>
        /// The chip text: rank and suit ("10♥"), "?" for an unknown card, else the card's name, cut to
        /// <paramref name="maxName"/> characters.
        /// </summary>
        public static string Chip(DealTableCard card, int maxName = 10)
        {
            if (card == null) return "";
            if (card.Unknown) return "?";
            if (card.Rank > 0 && !string.IsNullOrEmpty(card.Suit)) return Rank(card.Rank) + Suit(card.Suit);
            string name = string.IsNullOrEmpty(card.Name) ? card.Id : card.Name;
            if (name.Length > maxName) name = name.Substring(0, Math.Max(1, maxName - 1)) + "…";
            return name;
        }
    }
}
