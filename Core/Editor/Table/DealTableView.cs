using System;
using System.Collections.Generic;
using System.Globalization;
using Mustaverse.DEAL.EditorTools.UI;
using UnityEngine.UIElements;

namespace Mustaverse.DEAL.EditorTools.Table
{
    /// <summary>
    /// Builds the schematic view of a <see cref="DealTable"/>: one block per group, cards as chips, values as
    /// "name number" chips, the seat whose turn it is marked, long piles cut short with "+N". Built only
    /// from <see cref="DealUi"/>, so the theme on the window decides every colour.
    /// </summary>
    public static class DealTableView
    {
        /// <summary>A pile longer than this shows only its first <see cref="ShownWhenCut"/> cards until opened.</summary>
        public const int CutAbove = 16;
        public const int ShownWhenCut = 13;

        /// <summary>How the view reads and what it remembers between builds.</summary>
        public sealed class Options
        {
            /// <summary>Picks the English or the Chinese text.</summary>
            public Func<string, string, string> Say = (en, zh) => en;
            /// <summary>Keys of piles the user opened in full.</summary>
            public HashSet<string> Expanded = new HashSet<string>(StringComparer.Ordinal);
            /// <summary>Called when the user opens or closes a long pile; the caller rebuilds.</summary>
            public Action<string, bool> OnExpand;
        }

        /// <summary>The whole table: a summary line, then one block per group.</summary>
        public static VisualElement Build(DealTable table, DealTableMarks marks, Options options)
        {
            options ??= new Options();
            marks ??= new DealTableMarks();
            var say = options.Say;
            var root = DealUi.Stack();
            root.AddToClassList("deal-table");

            var summary = DealUi.Chips(
                DealUi.ValueChip(say("state", "狀態"), string.IsNullOrEmpty(table.State) ? "—" : table.State, marks.StateChanged),
                DealUi.ValueChip(say("turn", "輪到"), TurnText(table, say), marks.TurnChanged),
                DealUi.ValueChip(say("cards on the table", "桌上的牌"), table.CardCount.ToString(CultureInfo.InvariantCulture)));
            root.Add(summary);

            var tiles = DealUi.Tiles();
            foreach (var group in table.Groups) tiles.Add(Group(table, group, marks, options));
            if (table.Units.Count > 0 || table.Statuses.Count > 0) tiles.Add(UnitsAndStatuses(table, marks, say));
            root.Add(tiles);
            return root;
        }

        /// <summary>The title of a group's block, e.g. "Seat 2 · Ann · you".</summary>
        public static string GroupTitle(DealTableGroup group, Func<string, string, string> say)
        {
            switch (group.Kind)
            {
                case DealTableGroupKind.Table: return say("Table", "桌面");
                case DealTableGroupKind.Sources: return say("Card sources", "牌源");
                case DealTableGroupKind.Other: return say("Between piles", "移動中");
            }
            var parts = new List<string> { say("Seat ", "座位 ") + group.Seat };
            if (!string.IsNullOrEmpty(group.PlayerName)) parts.Add(group.PlayerName);
            bool calledYou = string.Equals(group.PlayerName, "you", StringComparison.OrdinalIgnoreCase);
            if (group.IsLocal && !calledYou) parts.Add(say("you", "你"));
            if (group.IsComputer) parts.Add(say("computer", "電腦"));
            return string.Join(" · ", parts);
        }

        private static string TurnText(DealTable table, Func<string, string, string> say)
        {
            if (table.Turn < 0) return "—";
            foreach (var g in table.Groups)
                if (g.Kind == DealTableGroupKind.Seat && g.Seat == table.Turn)
                    return GroupTitle(g, say);
            return say("seat ", "座位 ") + table.Turn;
        }

        private static VisualElement Group(DealTable table, DealTableGroup group, DealTableMarks marks, Options options)
        {
            var say = options.Say;
            var card = DealUi.Card(GroupTitle(group, say));
            card.AddToClassList("deal-table__group");
            card.name = "group-" + group.Key;
            bool turn = group.Kind == DealTableGroupKind.Seat && group.Seat == table.Turn;
            DealUi.MarkCard(card, turn);
            if (turn) card.Add(DealUi.Row(DealUi.Badge(say("their turn", "輪到這個座位"), DealMeaning.Flow)));
            if (group.Piles.Count == 0) card.Add(DealUi.Text(say("No piles.", "沒有牌堆。"), DealTextStyle.Secondary));
            foreach (var pile in group.Piles) Pile(card, pile, marks, options);
            return card;
        }

        private static void Pile(VisualElement parent, DealTablePile pile, DealTableMarks marks, Options options)
        {
            var say = options.Say;
            var head = DealUi.Row(
                DealUi.Text(pile.Name, DealTextStyle.Label),
                DealUi.Tag(Count(pile.Cards.Count, say), marks.PilesThatLost.Contains(pile.Key) ? DealTagKind.Card : DealTagKind.Neutral));
            head.AddToClassList("deal-table__pile-head");
            parent.Add(head);

            if (pile.Cards.Count > 0)
            {
                var chips = DealUi.Chips();
                chips.name = "cards-" + pile.Key;
                bool cut = pile.Cards.Count > CutAbove && !options.Expanded.Contains(pile.Key);
                int shown = cut ? ShownWhenCut : pile.Cards.Count;
                for (int i = 0; i < shown; i++)
                {
                    var c = pile.Cards[i];
                    chips.Add(DealUi.CardChip(DealCardText.Chip(c), Colour(c), marks.CardChanged(c.Id)));
                }
                if (cut)
                {
                    // a changed card that is cut off still shows that the pile holds something new
                    int hiddenChanged = 0;
                    for (int i = shown; i < pile.Cards.Count; i++) if (marks.CardChanged(pile.Cards[i].Id)) hiddenChanged++;
                    string more = "+" + (pile.Cards.Count - shown) + (hiddenChanged > 0 ? say($" ({hiddenChanged} new)", $"（{hiddenChanged} 張新）") : "");
                    chips.Add(DealUi.MoreChip(more, () => options.OnExpand?.Invoke(pile.Key, true)));
                }
                else if (pile.Cards.Count > CutAbove)
                {
                    chips.Add(DealUi.MoreChip(say("show less", "收起"), () => options.OnExpand?.Invoke(pile.Key, false)));
                }
                parent.Add(chips);
            }

            if (pile.Values.Count > 0)
            {
                var values = DealUi.Chips();
                values.name = "values-" + pile.Key;
                foreach (var v in pile.Values)
                {
                    bool changed = marks.ValueChanged(pile.Key, v.Name, out var before);
                    values.Add(DealUi.ValueChip(v.Name, v.Value, changed, before));
                }
                parent.Add(values);
            }
        }

        private static VisualElement UnitsAndStatuses(DealTable table, DealTableMarks marks, Func<string, string, string> say)
        {
            var card = DealUi.Card(say("Units and statuses", "單位與狀態"));
            card.AddToClassList("deal-table__group");
            if (table.Units.Count > 0)
            {
                card.Add(DealUi.Text(say("Units", "單位"), DealTextStyle.Label));
                var units = DealUi.Chips();
                foreach (var u in table.Units)
                {
                    string value = u.Health + "/" + u.MaxHealth + (string.IsNullOrEmpty(u.Intent) ? "" : " · " + u.Intent);
                    units.Add(DealUi.ValueChip(u.Id, value, marks.Units.Contains(u.Id)));
                }
                card.Add(units);
            }
            if (table.Statuses.Count > 0)
            {
                card.Add(DealUi.Text(say("Statuses", "狀態效果"), DealTextStyle.Label));
                var statuses = DealUi.Chips();
                foreach (var s in table.Statuses)
                {
                    string left = s.Remaining < 0 ? say("lasting", "持續") : say($"{s.Remaining} left", $"剩 {s.Remaining}");
                    statuses.Add(DealUi.ValueChip(s.Status + (string.IsNullOrEmpty(s.Owner) ? "" : " @ " + s.Owner), "×" + s.Stacks + " · " + left));
                }
                card.Add(statuses);
            }
            return card;
        }

        private static string Count(int n, Func<string, string, string> say) =>
            n == 0 ? say("empty", "空") : say(n == 1 ? "1 card" : n + " cards", n + " 張");

        /// <summary>The chip colour of a card.</summary>
        public static DealCardColour Colour(DealTableCard card)
        {
            if (card.Unknown) return DealCardColour.Unknown;
            if (card.Rank <= 0 || string.IsNullOrEmpty(card.Suit)) return DealCardColour.Plain;
            return DealCardText.IsRed(card.Suit) ? DealCardColour.Red : DealCardColour.Black;
        }
    }
}
