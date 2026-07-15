using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Condition that checks the current hand's poker rank.
    /// Example: "only trigger on rounds where a Flush was played"
    /// Reads the "myRankCategory" string property from the status owner (CardHolder),
    /// which is set by HandEvaluator.DescribeRankCategory() (e.g. "Flush", "Full House").
    ///
    /// Uses "contains" semantics — a Full House satisfies a "Three of a Kind"
    /// requirement, a Straight Flush satisfies Flush/Straight, etc. Mirrors the
    /// hierarchy in CheckHandPatternCondition.
    /// </summary>
    [CreateAssetMenu(fileName = "HandRankCondition", menuName = "DEAL/Status/Condition/Hand Rank")]
    public class HandRankCondition : StatusTriggerCondition
    {
        [Tooltip("The hand rank name to match (e.g. \"Flush\", \"Full House\", \"Three of a Kind\").\n" +
                 "Must match the string from HandEvaluator.DescribeRankCategory().\n" +
                 "Higher-ranked hands that contain the required pattern also match " +
                 "(e.g. Full House matches Three of a Kind).")]
        [SerializeField] private string requiredRank = "Flush";

        [Tooltip("If true, trigger when rank does NOT match (invert).")]
        [SerializeField] private bool invert = false;

        public override bool Evaluate(StatusContext ctx)
        {
            // myRankCategory is a player-scoring property on the LocalPlayer
            // CardHolder. Fail-fast for CombatantEntity-backed owners (enemies
            // do not have hand ranks).
            var holder = ctx.OwnerAsCardHolder;
            if (holder == null) return false;

            var prop = holder.GetLocalCustomProperty("myRankCategory");
            if (prop == null) return invert;

            var rank = prop.value as string;
            if (rank == null) return invert;

            bool matches = RankContains(requiredRank, rank);
            return invert ? !matches : matches;
        }

        /// <summary>
        /// Returns true if a hand of <paramref name="actual"/> rank contains the
        /// pattern specified by <paramref name="required"/>. Case-insensitive string
        /// match for canonical rank names from PHEval.Rank.DescribeRankCategory.
        /// Mirrors the hierarchy in CheckHandPatternCondition.
        /// </summary>
        private static bool RankContains(string required, string actual)
        {
            if (string.Equals(required, actual, System.StringComparison.OrdinalIgnoreCase))
                return true;

            var req = Normalize(required);
            var act = Normalize(actual);

            switch (req)
            {
                case "highcard":
                    return true; // every hand contains a high card
                case "onepair":
                case "pair":
                    return act == "twopair" || act == "threeofakind" ||
                           act == "fourofakind" || act == "fullhouse";
                case "twopair":
                    return act == "fourofakind" || act == "fullhouse";
                case "threeofakind":
                    return act == "fourofakind" || act == "fullhouse";
                case "straight":
                    return act == "straightflush";
                case "flush":
                    return act == "straightflush";
                default:
                    return false;
            }
        }

        private static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Replace(" ", "").Replace("-", "").ToLowerInvariant();
        }
    }
}
