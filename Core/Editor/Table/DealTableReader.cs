using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Poker;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools.Table
{
    /// <summary>
    /// Reads the running game into a <see cref="DealTable"/>. Only reads: nothing it does changes the game.
    /// </summary>
    /// <remarks>
    /// Card ids are the card's data name, with "#2", "#3" for further copies in the order they are met,
    /// so a card keeps its id while it moves between piles. A card source keeps its cards as data in a
    /// private list, read here by reflection (the engine has no public reader for it).
    /// </remarks>
    public static class DealTableReader
    {
        private static readonly FieldInfo SourceCards = typeof(BaseTile).GetField("cardPool", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo SourceDealt = typeof(BaseTile).GetField("cardBuffer", BindingFlags.Instance | BindingFlags.NonPublic);

        private static DealEngine _engine;
        private static double _lastSearch = -10;

        /// <summary>
        /// The game running in Play Mode, or null. Looks for one at most once a second, without the
        /// warning <see cref="DealEngine.Instance"/> logs when a scene has none.
        /// </summary>
        public static DealEngine FindGame()
        {
            if (!Application.isPlaying) { _engine = null; return null; }
            if (_engine != null) return _engine;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - _lastSearch < 1.0 && now >= _lastSearch) return null;
            _lastSearch = now;
            _engine = UnityEngine.Object.FindFirstObjectByType<DealEngine>();
            return _engine;
        }

        /// <summary>True while a game's flow has a state.</summary>
        public static bool IsRunning(DealEngine engine)
        {
            var flow = engine != null ? engine.StateMachineComponent : null;
            return flow != null && flow.CurrentState != null;
        }

        /// <summary>The table of <paramref name="engine"/>'s game as it is now.</summary>
        public static DealTable Read(DealEngine engine)
        {
            var table = new DealTable();
            if (engine == null) return table;
            var copies = new Dictionary<string, int>(StringComparer.Ordinal);
            var flow = engine.StateMachineComponent;
            table.State = flow != null && flow.CurrentState != null ? flow.CurrentState.name : "";
            var avatars = engine.AvatarList;
            table.Turn = Turn(flow, avatars);

            var seats = engine.PlayerDeckArray;
            if (seats != null)
                for (int s = 0; s < seats.Length; s++)
                {
                    var group = table.Group(DealTableGroupKind.Seat, s);
                    var avatar = avatars != null && s < avatars.Count ? avatars[s] : null;
                    if (avatar != null)
                    {
                        group.PlayerName = PlayerName(avatar);
                        group.IsComputer = avatar.IsAI;
                        group.IsLocal = !avatar.IsAI && Safe(() => avatar.IsMine);
                    }
                    if (seats[s] == null) continue;
                    foreach (var deck in seats[s]) AddDeck(table, DealTableGroupKind.Seat, s, deck, copies);
                }

            var decks = engine.ActiveSystemDeckArray;
            if (decks != null) foreach (var deck in decks) AddDeck(table, DealTableGroupKind.Table, -1, deck, copies);

            var sources = engine.ActiveSystemTileArray;
            if (sources != null)
                foreach (var source in sources)
                {
                    if (source == null) continue;
                    var pile = table.AddPile(DealTableGroupKind.Sources, -1, source.name);
                    AddValues(pile, source);
                    if (SourceCards?.GetValue(source) is List<CardSO> cards)
                        foreach (var so in cards) pile.Cards.Add(Card(so, copies));
                    if (SourceDealt?.GetValue(source) is List<BaseCard> dealt)
                        foreach (var card in dealt)
                            if (card != null) pile.Cards.Add(Card(card.CardSO, copies));
                }

            try
            {
                var manager = Mustaverse.DEAL.Status.StatusManager.Instance;
                if (manager != null)
                    foreach (var s in manager.ActiveStatuses)
                        table.Statuses.Add(new DealTableStatus
                        {
                            Status = s.Effect != null ? s.Effect.name : "(status)",
                            Owner = s.Owner is CardHolder holder ? holder.name : s.Owner?.RuntimeId ?? "",
                            Stacks = s.CurrentStacks,
                            Remaining = s.RemainingDuration,
                        });
            }
            catch (Exception) { /* a status manager in the middle of starting up: no statuses this time */ }

            var units = engine.EnemyEntityArray;
            if (units != null)
                foreach (var unit in units)
                    if (unit != null)
                        table.Units.Add(new DealTableUnit { Id = unit.RuntimeId ?? "", Health = unit.CurrentHP, MaxHealth = unit.MaxHP, Intent = Format(unit.CurrentIntent) });

            table.Arrange();
            return table;
        }

        /// <summary>
        /// Every pile of <paramref name="engine"/>'s game with the key <see cref="Read"/> gives it and the scene
        /// object that holds it, in the same order (for tools that want to know where a pile is on the screen).
        /// </summary>
        public static List<(string key, CardHolder holder)> PileObjects(DealEngine engine)
        {
            var result = new List<(string, CardHolder)>();
            if (engine == null) return result;
            var keys = new DealTable();
            var seats = engine.PlayerDeckArray;
            if (seats != null)
                for (int s = 0; s < seats.Length; s++)
                {
                    if (seats[s] == null) continue;
                    foreach (var deck in seats[s])
                        if (deck != null) result.Add((keys.AddPile(DealTableGroupKind.Seat, s, deck.name).Key, deck));
                }
            var decks = engine.ActiveSystemDeckArray;
            if (decks != null)
                foreach (var deck in decks)
                    if (deck != null) result.Add((keys.AddPile(DealTableGroupKind.Table, -1, deck.name).Key, deck));
            var sources = engine.ActiveSystemTileArray;
            if (sources != null)
                foreach (var source in sources)
                    if (source != null) result.Add((keys.AddPile(DealTableGroupKind.Sources, -1, source.name).Key, source));
            return result;
        }

        private static void AddDeck(DealTable table, DealTableGroupKind kind, int seat, BaseDeck deck, Dictionary<string, int> copies)
        {
            if (deck == null) return;
            var pile = table.AddPile(kind, seat, deck.name);
            AddValues(pile, deck);
            var cards = deck.DebugVisibleCardPool;
            if (cards == null) return;
            foreach (var card in cards)
                pile.Cards.Add(card != null ? Card(card.CardSO, copies) : new DealTableCard { Id = "", Name = "(missing)", Unknown = true });
        }

        private static void AddValues(DealTablePile pile, CardHolder holder)
        {
            foreach (var pair in holder.CustomProperties) pile.SetValue(pair.Key, Format(pair.Value?.value));
        }

        private static DealTableCard Card(CardSO so, Dictionary<string, int> copies)
        {
            if (HiddenCardSO.IsHidden(so))
                return new DealTableCard { Id = NextId("(hidden)", copies), Name = so != null ? so.name : "", Unknown = true };
            var suit = so.Suit();
            return new DealTableCard
            {
                Id = NextId(so.name, copies),
                Rank = so.Number(),
                Suit = suit == GlobalEnum.PokerSuit.None ? "" : suit.ToString(),
                Name = so.name,
            };
        }

        private static string NextId(string name, Dictionary<string, int> copies)
        {
            copies.TryGetValue(name, out int n);
            n++;
            copies[name] = n;
            return n == 1 ? name : name + "#" + n;
        }

        private static int Turn(DealFSM flow, List<Avatar> avatars)
        {
            if (flow == null || avatars == null || avatars.Count == 0) return -1;
            try { return avatars.IndexOf(flow.CurrentAvatar); }
            catch (Exception) { return -1; }
        }

        private static string PlayerName(Avatar avatar)
        {
            try
            {
                if (avatar.NameText != null && !string.IsNullOrEmpty(avatar.NameText.text)) return avatar.NameText.text;
            }
            catch (Exception) { /* a name text without its font yet */ }
            return avatar.name;
        }

        private static bool Safe(Func<bool> read)
        {
            try { return read(); }
            catch (Exception) { return false; }
        }

        /// <summary>A stored value as text, the same on every machine.</summary>
        public static string Format(object value)
        {
            switch (value)
            {
                case null: return "";
                case string s: return s;
                case UnityEngine.Object o: return o != null ? o.name : "";
                case float f: return f.ToString("R", CultureInfo.InvariantCulture);
                case double d: return d.ToString("R", CultureInfo.InvariantCulture);
                case System.Collections.IEnumerable list:
                    var parts = new List<string>();
                    foreach (var item in list) parts.Add(Format(item));
                    return "[" + string.Join(", ", parts) + "]";
                case IFormattable formattable: return formattable.ToString(null, CultureInfo.InvariantCulture);
                default: return value.ToString();
            }
        }
    }
}
