using System;
using UnityEngine;

namespace Mustaverse.DEAL.EditorTools.DefaultTable
{
    /// <summary>
    /// Where the builder seats players when the layout gives no places: the local player at the lower left with a
    /// large hand beside the badge, the others around the table clockwise with a small hand each.
    /// </summary>
    public static class DealTableSeating
    {
        private enum Hand { Below, Beside }

        // Places for the other players, clockwise from the lower left. Pixels from the centre of a 1920 x 1080
        // screen; the pads of the table art lie around (±200, 207), the shoe at (505, 300).
        private static readonly (Vector2 at, Hand hand)[] Wide =
        {
            (new Vector2(-720, -60), Hand.Below),
            (new Vector2(-560, 130), Hand.Below),
            (new Vector2(-560, 320), Hand.Beside),
            (new Vector2(-200, 325), Hand.Beside),
            (new Vector2(100, 330), Hand.Beside),
            (new Vector2(420, 130), Hand.Below),
            (new Vector2(680, -60), Hand.Below),
        };

        // The same for an upright 1080 x 1920 screen.
        private static readonly (Vector2 at, Hand hand)[] Upright =
        {
            (new Vector2(-400, -420), Hand.Below),
            (new Vector2(-400, -60), Hand.Below),
            (new Vector2(-400, 330), Hand.Beside),
            (new Vector2(-150, 640), Hand.Beside),
            (new Vector2(190, 640), Hand.Beside),
            (new Vector2(330, 330), Hand.Below),
            (new Vector2(330, -60), Hand.Below),
        };

        // Which of those places the others take, by how many others there are (1 to 7).
        private static readonly int[][] Pick =
        {
            new[] { 3 },
            new[] { 1, 5 },
            new[] { 1, 3, 5 },
            new[] { 1, 2, 4, 5 },
            new[] { 0, 1, 3, 5, 6 },
            new[] { 0, 1, 2, 4, 5, 6 },
            new[] { 0, 1, 2, 3, 4, 5, 6 },
        };

        public static SeatLayout[] Around(int seats, TableOrientation orientation)
        {
            if (seats < DealTableLayout.MinSeats || seats > DealTableLayout.MaxSeats)
                throw new ArgumentOutOfRangeException(nameof(seats), $"seats must be {DealTableLayout.MinSeats} to {DealTableLayout.MaxSeats}");
            var upright = orientation == TableOrientation.Portrait;
            var places = upright ? Upright : Wide;
            var result = new SeatLayout[seats];
            result[0] = new SeatLayout
            {
                position = upright ? new Vector2(-330, -760) : new Vector2(-560, -250),
                handOffset = new Vector2(165, 5),
                handScale = 0.9f,
                handSpacing = -112f,
            };
            if (seats == 1) return result;
            var pick = Pick[seats - 2];
            for (var i = 1; i < seats; i++)
            {
                var (at, hand) = places[pick[i - 1]];
                result[i] = new SeatLayout
                {
                    position = at,
                    handOffset = hand == Hand.Below ? new Vector2(-35, -85) : new Vector2(125, 0),
                    handScale = 0.5f,
                    handSpacing = -138f,
                };
            }
            return result;
        }
    }
}
