using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Scoring;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary> What an <see cref="AwardPointToWinnerAction"/> compares to decide the winner. </summary>
    public enum AwardPointBasis
    {
        /// <summary> One stored whole number on each side. </summary>
        StoredValue = 0,
        /// <summary> The cards of each side, scored by a counter. </summary>
        CardScore = 1,
    }

    /// <summary>
    /// Compares two sides and adds 1 to a tally on the winner (on both when tied). An action, not a test.
    /// Replaces the former Compare Property and Compare Card Value actions.
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Scoring/Award Point To Winner", fileName = "AwardPointToWinnerAction")]
    [DealBlock(DealBlockIntent.Score,
        "Adds 1 to a tally on whichever of two sides has the higher (or lower) stored number or card score, or on both when tied; it awards a point and tests nothing.",
        "比較雙方的一個儲存數值或牌分，把較大（或較小）那方的計數加 1，平手時雙方各加 1；這是給分的動作，不是判斷條件。")]
    public class AwardPointToWinnerAction : ScriptableAction
    {
        [Tooltip("Stored Value: compare one stored whole number on each side. Card Score: compare each side's cards, scored by a counter.")]
        [SerializeField] private AwardPointBasis compare = AwardPointBasis.StoredValue;

        [SerializeField] protected ActionActorParams subjectActorParams;
        [Tooltip("Stored Value only: name of the first side's value.")]
        [SerializeField] private string subjectPropertyName;
        [Tooltip("Card Score only: which of the first side's cards are scored, and how.")]
        [SerializeField] protected CheckScale subjectCheckScale;
        [SerializeField] protected ScoreCounterSO subjectCounter;
        [SerializeField] protected int[] subjectCounterParams;

        [SerializeField] protected ComparePatternType compareType;

        [SerializeField] protected ActionActorParams controlActorParams;
        [Tooltip("Stored Value only: name of the second side's value.")]
        [SerializeField] private string controlPropertyName;
        [Tooltip("Card Score only: which of the second side's cards are scored, and how.")]
        [SerializeField] protected CheckScale controlCheckScale;
        [SerializeField] protected ScoreCounterSO controlCounter;
        [SerializeField] protected int[] controlCounterParams;

        [Tooltip("Name of the tally that gets the point. A tally that does not exist yet starts at 0.")]
        [SerializeField] private string outputPropertyName;

        public override void Execute(DealFSM smc)
        {
            var subjectDeck = smc.GetActorDeck(subjectActorParams)[0];
            var controlDeck = smc.GetActorDeck(controlActorParams)[0];

            int subjectValue, controlValue;
            if (compare == AwardPointBasis.CardScore)
            {
                subjectValue = ScoreCounterSO.Evaluate(subjectCounter, CardsOf(subjectDeck, subjectCheckScale), subjectCounterParams);
                controlValue = ScoreCounterSO.Evaluate(controlCounter, CardsOf(controlDeck, controlCheckScale), controlCounterParams);
            }
            else if (!TryWholeNumber(subjectDeck, subjectPropertyName, out subjectValue) ||
                     !TryWholeNumber(controlDeck, controlPropertyName, out controlValue))
            {
                return;
            }

            if (!TryWholeNumber(subjectDeck, outputPropertyName, out var subjectScore) ||
                !TryWholeNumber(controlDeck, outputPropertyName, out var controlScore))
            {
                return;
            }

            if (subjectValue > controlValue)
            {
                if (compareType.HasFlag(ComparePatternType.PointLarger)) subjectScore++;
                else if (compareType.HasFlag(ComparePatternType.PointSmaller)) controlScore++;
            }
            else if (subjectValue < controlValue)
            {
                if (compareType.HasFlag(ComparePatternType.PointLarger)) controlScore++;
                else if (compareType.HasFlag(ComparePatternType.PointSmaller)) subjectScore++;
            }
            else if (compareType.HasFlag(ComparePatternType.PointEqual))
            {
                subjectScore++;
                controlScore++;
            }

            subjectDeck.SetCustomProperties(outputPropertyName, subjectScore);
            controlDeck.SetCustomProperties(outputPropertyName, controlScore);
        }

        private static BaseCard[] CardsOf(CardHolder deck, CheckScale scale)
        {
            if (scale == CheckScale.CurrentBuffer) return deck.CardPickBuffer.ToArray();
            return deck.PickCards(new CardChoice { count = 0, isRevealedToPicker = false, rule = CardChoiceRule.All });
        }

        /// <summary> A value that was never set counts as 0; a value of another type stops the action. </summary>
        private static bool TryWholeNumber(CardHolder deck, string key, out int number)
        {
            number = 0;
            if (!deck.CustomProperties.TryGetValue(key, out var property) || property == null) return true;
            if (property.type != GlobalEnum.PropertyType.Int)
            {
                DealLogger.LogError(LogCategory.FSM, $"AwardPointToWinnerAction: '{key}' on '{deck.name}' is {property.type}; only whole numbers can be compared.");
                return false;
            }
            number = (int)property.value;
            return true;
        }
    }
}
