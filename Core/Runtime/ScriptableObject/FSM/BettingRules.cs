using System;
using System.Collections.Generic;

namespace Mustaverse.DEAL.FSM
{
    /// <summary>
    /// The arithmetic of betting, in one place. Chips are a whole-number value on a player's pile, the
    /// pot is a whole-number value on a table pile; a bet moves an amount from one to the other.
    ///
    /// Two rules hold for everything built on this:
    ///   • Chips are only ever moved, never made or lost: what leaves one value arrives in another.
    ///   • Nobody pays more than they hold. Asking for more moves everything they have (all in).
    /// </summary>
    public static class BettingRules
    {
        /// <summary> A whole-number value of a pile. A value that was never set counts as 0. </summary>
        public static int Read(CardHolder holder, string key)
        {
            if (holder == null || string.IsNullOrEmpty(key) || !holder.CustomProperties.ContainsKey(key)) return 0;
            var property = holder.GetCustomProperty(key);
            return property != null && property.type == GlobalEnum.PropertyType.Int && property.value is int value ? value : 0;
        }

        public static void Write(CardHolder holder, string key, int value)
        {
            if (holder == null || string.IsNullOrEmpty(key)) return;
            holder.SetCustomProperty(key, new GenericProperty { type = GlobalEnum.PropertyType.Int, value = value });
        }

        /// <summary>
        /// Moves up to <paramref name="amount"/> from one value to another and returns how much moved:
        /// never more than the giver holds, never less than nothing.
        /// </summary>
        public static int Move(CardHolder from, string fromKey, CardHolder to, string toKey, int amount)
        {
            if (from == null || to == null) return 0;
            var held = Math.Max(0, Read(from, fromKey));
            var moved = Math.Min(Math.Max(0, amount), held);
            if (moved == 0) return 0;

            if (ReferenceEquals(from, to) && fromKey == toKey) return moved;
            Write(from, fromKey, held - moved);
            Write(to, toKey, Read(to, toKey) + moved);
            return moved;
        }

        /// <summary>
        /// Shares <paramref name="total"/> between <paramref name="shares"/> winners as evenly as whole
        /// chips allow. Chips left over go one each to the first winners, so the shares always add up
        /// to the total.
        /// </summary>
        public static int[] Split(int total, int shares)
        {
            if (shares <= 0) return Array.Empty<int>();
            total = Math.Max(0, total);
            var result = new int[shares];
            var each = total / shares;
            var left = total % shares;
            for (var i = 0; i < shares; i++) result[i] = each + (i < left ? 1 : 0);
            return result;
        }

        /// <summary> The largest bet anyone at the table has made this round. </summary>
        public static int HighestBet(IEnumerable<CardHolder> holders, string betKey)
        {
            var highest = 0;
            if (holders == null) return highest;
            foreach (var holder in holders)
                if (holder != null) highest = Math.Max(highest, Read(holder, betKey));
            return highest;
        }

        /// <summary>
        /// Out of the hand: eliminated from the game, or folded (the value named
        /// <paramref name="foldedKey"/> is 1 or more). An empty name means nobody can fold.
        /// </summary>
        public static bool IsOut(CardHolder holder, string foldedKey)
        {
            if (holder == null) return true;
            if (holder.avatar != null && holder.avatar.IsEliminated) return true;
            return !string.IsNullOrEmpty(foldedKey) && Read(holder, foldedKey) >= 1;
        }

        /// <summary>
        /// A betting round is settled when nobody still has to put chips in: every player still in
        /// the hand has matched the highest bet or has no chips left (all in). With one player or
        /// none left in the hand there is nothing to settle.
        ///
        /// With <paramref name="actedKey"/> named, a player who has matched the highest bet must also
        /// have had a turn (that value is 1 or more). Without it a round nobody has bet in yet counts
        /// as settled, because everyone's bet is the same: zero.
        /// </summary>
        public static bool RoundIsSettled(IReadOnlyList<CardHolder> players, string betKey, string chipsKey,
            string foldedKey, string actedKey)
        {
            if (players == null) return true;
            var highest = HighestBet(players, betKey);
            var stillIn = 0;
            var settled = true;
            foreach (var player in players)
            {
                if (IsOut(player, foldedKey)) continue;
                stillIn++;
                if (Read(player, chipsKey) <= 0) continue; // all in: cannot be asked for more
                if (Read(player, betKey) < highest) settled = false;
                else if (!string.IsNullOrEmpty(actedKey) && Read(player, actedKey) < 1) settled = false;
            }
            return stillIn <= 1 || settled;
        }

        /// <summary> Every pile the actors point at, each once, in the order given. </summary>
        public static List<CardHolder> Holders(DealFSM smc, params ActionActorParams[] actors)
        {
            var result = new List<CardHolder>();
            if (smc == null || actors == null) return result;
            foreach (var actor in actors)
            {
                if (actor == null) continue;
                var piles = smc.GetActorDeck(actor);
                if (piles == null) continue;
                foreach (var pile in piles)
                    if (pile != null && !result.Contains(pile)) result.Add(pile);
            }
            return result;
        }
    }
}
