using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.FSM.Action;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    /// <summary>
    /// The one flow condition that compares a stored value. The other side is either a number typed here
    /// or a value stored on another player or pile. Replaces the former Check Int, Check Float and
    /// Compare Player Property conditions.
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Compare Value", fileName = "CompareValue_Condition")]
    [DealBlock(DealBlockIntent.Data,
        "True when a stored number on every chosen player or pile is greater than, less than or equal to a number typed here or another stored value, as selected.",
        "所有指定對象身上的數值，與這裡填的數字或另一個儲存的數值比較（大於、小於、等於）都成立時成立。",
        Notes = "Against a typed number, a pile that lacks the value fails. Against another value, a missing value counts as 0.",
        NotesZh = "和手填的數字比時，沒有這個數值的對象不成立；和另一個數值比時，不存在的數值視為 0。")]
    public class CompareValueCondition : ScriptableCondition
    {
        [Tooltip("Whose value is checked. Every chosen player or pile has to pass.")]
        [SerializeField] private ActionActorParams subjectActorParams;
        [Tooltip("Name of the value to check.")]
        [SerializeField] private string propertyName;
        [SerializeField] private ComparePatternType compareType = ComparePatternType.PointEqual;

        [Tooltip("Typed Number: compare with the number below. Another Value: compare with a value on another player or pile.")]
        [SerializeField] private ValueSource compareWith = ValueSource.TypedNumber;

        [Tooltip("Typed Number only. Whole: the value is a whole number. Decimal: the value is a decimal.")]
        [SerializeField] private ValueNumberKind numberKind = ValueNumberKind.Whole;
        [Tooltip("The typed whole number.")]
        [SerializeField] private int propertyValue;
        [Tooltip("The typed decimal, used when Number Kind is Decimal.")]
        [SerializeField] private float decimalValue;

        [Tooltip("Another Value only: who holds the value to compare with (its first pile).")]
        [SerializeField] private ActionActorParams controlActorParams;
        [Tooltip("Another Value only: name of the value to compare with.")]
        [SerializeField] private string controlPropertyName;

        public override string Describe()
        {
            var other = compareWith == ValueSource.AnotherValue
                ? DealText.Pick($"the value '{controlPropertyName}'", $"數值「{controlPropertyName}」")
                : numberKind == ValueNumberKind.Decimal
                    ? decimalValue.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : propertyValue.ToString();
            return DealText.Pick($"'{propertyName}' compared with {other} ({compareType})", $"「{propertyName}」與 {other} 比較（{compareType}）");
        }

        public override bool Verify(DealFSM smc)
        {
            var decks = smc.GetActorDeck(subjectActorParams);
            if (decks == null) return false;

            if (compareWith == ValueSource.TypedNumber)
            {
                foreach (var deck in decks)
                {
                    if (!deck.CustomProperties.TryGetValue(propertyName, out var subject) || subject == null)
                    {
                        DealLogger.LogError(LogCategory.FSM, $"False, no such property {propertyName} in {deck.name}");
                        return false;
                    }
                    if (!TryNumber(subject, out var subjectNumber))
                    {
                        DealLogger.LogError(LogCategory.FSM, $"CompareValueCondition '{name}': '{propertyName}' in {deck.name} is {subject.type}, not a number.");
                        return false;
                    }
                    // double on both branches: an int pushed through float loses digits above 16,777,216
                    double typed = numberKind == ValueNumberKind.Decimal ? (double)decimalValue : propertyValue;
                    if (!Holds(subjectNumber, typed)) return false;
                }
                return true;
            }

            var controlDecks = smc.GetActorDeck(controlActorParams);
            if (controlDecks == null || controlDecks.Length == 0) return false;
            var controlDeck = controlDecks[0];
            if (!controlDeck.CustomProperties.TryGetValue(controlPropertyName, out var control) || control == null)
            {
                DealLogger.LogError(LogCategory.FSM, $"controlPropertyName {controlPropertyName} not found on control {controlActorParams.type}.");
                control = new GenericProperty { type = GlobalEnum.PropertyType.Int, value = 0 };
            }
            if (!TryNumber(control, out var controlNumber))
            {
                DealLogger.LogError(LogCategory.FSM, $"CompareValueCondition '{name}': '{controlPropertyName}' is {control.type}, not a number.");
                return false;
            }
            foreach (var deck in decks)
            {
                if (!deck.CustomProperties.TryGetValue(propertyName, out var subject) || subject == null)
                {
                    DealLogger.LogError(LogCategory.FSM, $"actorPropertyName {propertyName} not found on actor {subjectActorParams.type}.");
                    subject = new GenericProperty { type = GlobalEnum.PropertyType.Int, value = 0 };
                }
                if (!TryNumber(subject, out var subjectNumber))
                {
                    DealLogger.LogError(LogCategory.FSM, $"CompareValueCondition '{name}': '{propertyName}' in {deck.name} is {subject.type}, not a number.");
                    return false;
                }
                if (!Holds(subjectNumber, controlNumber)) return false;
            }
            return true;
        }

        // Whole numbers go through double unchanged (every int fits), so one comparison serves both kinds
        private static bool TryNumber(GenericProperty property, out double number)
        {
            switch (property.type)
            {
                case GlobalEnum.PropertyType.Int: number = (int)property.value; return true;
                case GlobalEnum.PropertyType.Float: number = (float)property.value; return true;
                default: number = 0; return false;
            }
        }

        private bool Holds(double subject, double control) =>
            (compareType.HasFlag(ComparePatternType.PointLarger) && subject > control) ||
            (compareType.HasFlag(ComparePatternType.PointSmaller) && subject < control) ||
            (compareType.HasFlag(ComparePatternType.PointEqual) && subject == control);
    }
}
