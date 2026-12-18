using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools.DefaultTable
{
    /// <summary> Which way the screen is held. </summary>
    public enum TableOrientation
    {
        Landscape,
        Portrait,
    }

    /// <summary> What a pile on the table is for. Each seat's own hand is described by the seats, not here. </summary>
    public enum TablePileRole
    {
        /// <summary> A pile the table holds for everyone (a discard pile, a board, a pot): one of the game's system decks. </summary>
        Shared,

        /// <summary> Where cards are drawn from (the card shoe): one of the game's tiles. </summary>
        Draw,
    }

    /// <summary> Where a pile lies. </summary>
    public enum TablePilePlace
    {
        /// <summary> The builder chooses: shared piles take the pads of the table art first, a draw pile goes to the shoe. </summary>
        Auto,

        /// <summary> On the first pad the table art draws (lower left of the middle). </summary>
        FirstPad,

        /// <summary> On the second pad the table art draws (upper right of the middle). </summary>
        SecondPad,

        /// <summary> At <see cref="TablePileLayout.position"/>. </summary>
        At,
    }

    /// <summary> One pile of the table. </summary>
    [Serializable]
    public class TablePileLayout
    {
        [Tooltip("Object name. Empty keeps the name the table art gives that place.")]
        public string name = "";

        public TablePileRole role = TablePileRole.Shared;

        public TablePilePlace place = TablePilePlace.Auto;

        [Tooltip("Centre of the pile from the centre of the screen, in pixels of a 1920 x 1080 screen. Used when Place is At.")]
        public Vector2 position;

        [Tooltip("Size of the cards in this pile: 1 = full size.")]
        public float scale = 1f;

        [Tooltip("Space between two cards side by side. Negative = they overlap (a card is 162 wide).")]
        public float spacing = -156f;

        [Tooltip("How many cards side by side the pile is sized for. Cards are laid from its left edge.")]
        public int cardsAcross = 1;
    }

    /// <summary> Where one seat sits and how its hand lies. </summary>
    [Serializable]
    public class SeatLayout
    {
        [Tooltip("Centre of the player badge from the centre of the screen.")]
        public Vector2 position;

        [Tooltip("Centre of the hand, from the centre of the badge.")]
        public Vector2 handOffset;

        [Tooltip("Size of the cards in the hand: 1 = full size.")]
        public float handScale = 0.5f;

        [Tooltip("Space between two cards of the hand. Negative = they overlap.")]
        public float handSpacing = -138f;
    }

    /// <summary>
    /// What a table looks like, as plain data: how many seats, which piles lie on the table and what each is for,
    /// and which way the screen is held. <see cref="DealTableBuilder"/> turns it into a scene that can be played.
    /// Everything here can be written to and read from JSON (<see cref="ToJson"/>, <see cref="FromJson"/>).
    /// </summary>
    [Serializable]
    public class DealTableLayout
    {
        public const int MinSeats = 1, MaxSeats = 8;

        public TableOrientation orientation = TableOrientation.Landscape;

        [Tooltip("Number of seats. The first one is the local player's.")]
        public int seats = 2;

        [Tooltip("Hands per seat (the game's Deck Per Player).")]
        public int handsPerSeat = 1;

        [Tooltip("Where each seat sits. Empty = placed around the table by the builder; otherwise one entry per seat.")]
        public SeatLayout[] seatPlaces = new SeatLayout[0];

        [Tooltip("The table's own piles. Shared piles in the order of the game's system decks, draw piles in the order of its tiles.")]
        public TablePileLayout[] piles = new TablePileLayout[0];

        [Tooltip("Seed of the shuffles and draws: the same seed deals the same game again. 0 = a different game every time.")]
        public int seed;

        public string ToJson(bool pretty = true) => JsonUtility.ToJson(this, pretty);

        public static DealTableLayout FromJson(string json)
        {
            var layout = JsonUtility.FromJson<DealTableLayout>(json);
            layout.seatPlaces ??= new SeatLayout[0];
            layout.piles ??= new TablePileLayout[0];
            return layout;
        }

        /// <summary>
        /// The table a game needs, read from its game data: a seat per player, a shared pile per system deck, a draw
        /// pile per tile, one or more hands per seat. Everything else is left to the builder.
        /// </summary>
        public static DealTableLayout For(GlobalInfoSO game)
        {
            var layout = new DealTableLayout
            {
                seats = Mathf.Clamp(game != null ? game.MaxPlayerCount : 2, MinSeats, MaxSeats),
                handsPerSeat = Mathf.Max(1, game != null ? game.DeckPerPlayer : 1),
            };
            var piles = new List<TablePileLayout>();
            if (game != null && game.SystemDecks != null)
            {
                // A pile is named after its deck; decks used for more than one pile are numbered.
                var names = game.SystemDecks.Select(d => d != null && !string.IsNullOrEmpty(d.name) ? d.name : "Shared Pile").ToArray();
                for (var i = 0; i < names.Length; i++)
                {
                    var name = names[i];
                    if (names.Count(n => n == name) > 1) name += " " + (names.Take(i).Count(n => n == names[i]) + 1);
                    piles.Add(new TablePileLayout { name = name, role = TablePileRole.Shared });
                }
            }
            if (game != null && game.Tiles != null)
                for (var i = 0; i < game.Tiles.Length; i++)
                    piles.Add(new TablePileLayout { name = i == 0 ? "" : (game.Tiles[i] != null ? game.Tiles[i].name : "Draw Pile " + i), role = TablePileRole.Draw });
            layout.piles = piles.ToArray();
            return layout;
        }

        /// <summary> What is wrong with this layout, in plain words; empty when it can be built. </summary>
        public List<string> Problems()
        {
            var problems = new List<string>();
            if (seats < MinSeats || seats > MaxSeats) problems.Add($"seats must be {MinSeats} to {MaxSeats} (is {seats})");
            if (handsPerSeat < 1 || handsPerSeat > 3) problems.Add($"hands per seat must be 1 to 3 (is {handsPerSeat})");
            if (seatPlaces != null && seatPlaces.Length != 0 && seatPlaces.Length != seats)
                problems.Add($"seat places: give one per seat ({seats}) or none (given {seatPlaces.Length})");
            var piles = this.piles ?? new TablePileLayout[0];
            int first = 0, second = 0;
            var names = new HashSet<string>();
            foreach (var pile in piles)
            {
                if (pile == null) { problems.Add("a pile is empty"); continue; }
                if (pile.place == TablePilePlace.FirstPad) first++;
                if (pile.place == TablePilePlace.SecondPad) second++;
                if ((pile.place == TablePilePlace.FirstPad || pile.place == TablePilePlace.SecondPad) && pile.role != TablePileRole.Shared)
                    problems.Add($"pile '{pile.name}': only a shared pile can lie on a pad");
                if (pile.scale <= 0f) problems.Add($"pile '{pile.name}': scale must be above 0");
                if (pile.cardsAcross < 1) problems.Add($"pile '{pile.name}': cards across must be 1 or more");
                if (!string.IsNullOrEmpty(pile.name) && !names.Add(pile.name)) problems.Add($"two piles are named '{pile.name}'");
            }
            if (first > 1) problems.Add("more than one pile on the first pad");
            if (second > 1) problems.Add("more than one pile on the second pad");
            return problems;
        }
    }
}
