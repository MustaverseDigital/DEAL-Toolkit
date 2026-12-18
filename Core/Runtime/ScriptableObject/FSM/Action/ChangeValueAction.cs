using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary> Where the amount a <see cref="ChangeValueAction"/> works with comes from. </summary>
    public enum ValueSource
    {
        /// <summary> The number typed on the block. </summary>
        TypedNumber = 0,
        /// <summary> A value stored on another player or pile, read when the block runs. </summary>
        AnotherValue = 1,
    }

    /// <summary> Whether a typed number is a whole number or a decimal. </summary>
    public enum ValueNumberKind
    {
        Whole = 0,
        Decimal = 1,
    }

    /// <summary>
    /// The one block that changes a stored value on players or piles. The amount is either a number typed here
    /// or another stored value. Replaces the former Update (typed whole number), Update Float (typed decimal),
    /// Modify (another value) and Copy Value (set from another value, any type) blocks.
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Value/Change Value", fileName = "ChangeValueAction")]
    [DealBlock(DealBlockIntent.Data,
        "Changes a stored value on the chosen players or piles: add, subtract, multiply, divide, set or scale, by a number typed here or by another stored value. Set from another value copies any type.",
        "改變指定對象身上的數值：加、減、乘、除、設定或乘上千分比，數量可以手填，也可以取自另一個數值；「設定」成另一個數值時任何型別都能複製。",
        Notes = "A value that does not exist yet starts at 0. Dividing by 0 leaves the value alone.",
        NotesZh = "還不存在的數值從 0 開始。除以 0 時數值維持不變。")]
    public class ChangeValueAction : ScriptableAction
    {
        [Tooltip("Whose value changes. Every chosen player or pile is changed.")]
        [SerializeField] private ActionActorParams subjectActorParams;
        [Tooltip("Name of the value to change.")]
        [SerializeField] private string propertyName;
        [Tooltip("How the value changes. Scale is per-mille: 1500 = ×1.5.")]
        [SerializeField] private NumberModifyType propertyValueAction;

        [Tooltip("Typed Number: use the number below. Another Value: read the amount from a value on another player or pile.")]
        [SerializeField] private ValueSource valueSource = ValueSource.TypedNumber;

        [Tooltip("Typed Number only. Whole: the value is a whole number. Decimal: the value is a decimal.")]
        [SerializeField] private ValueNumberKind numberKind = ValueNumberKind.Whole;
        [Tooltip("The typed whole number.")]
        [SerializeField] private int propertyValue;
        [Tooltip("The typed decimal, used when Number Kind is Decimal.")]
        [SerializeField] private float decimalValue;

        [Tooltip("Another Value only: who holds the amount.")]
        [SerializeField] private ActionActorParams refActor;
        [Tooltip("Another Value only: name of the value that holds the amount.")]
        [SerializeField] private string refActorPropertyName;

        public override string Describe()
        {
            var amount = valueSource == ValueSource.AnotherValue
                ? DealText.Pick($"the value '{refActorPropertyName}'", $"數值「{refActorPropertyName}」")
                : numberKind == ValueNumberKind.Decimal
                    ? decimalValue.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : propertyValue.ToString();
            switch (propertyValueAction)
            {
                case NumberModifyType.Add: return DealText.Pick($"add {amount} to '{propertyName}'", $"「{propertyName}」加上 {amount}");
                case NumberModifyType.Minus: return DealText.Pick($"subtract {amount} from '{propertyName}'", $"「{propertyName}」減去 {amount}");
                case NumberModifyType.Multiply: return DealText.Pick($"multiply '{propertyName}' by {amount}", $"「{propertyName}」乘以 {amount}");
                case NumberModifyType.Divide: return DealText.Pick($"divide '{propertyName}' by {amount}", $"「{propertyName}」除以 {amount}");
                case NumberModifyType.ScalePermille: return DealText.Pick($"scale '{propertyName}' by {amount} per-mille", $"「{propertyName}」乘上千分之 {amount}");
                default: return DealText.Pick($"set '{propertyName}' to {amount}", $"把「{propertyName}」設成 {amount}");
            }
        }

        public override void Execute(DealFSM smc)
        {
            var decks = smc.GetActorDeck(subjectActorParams);
            if (decks == null)
            {
                DealLogger.LogWarning(LogCategory.FSM,
                    $"ChangeValueAction '{name}': actor {subjectActorParams.type} (subDeck {subjectActorParams.subDeckIndex}) resolved to null. " +
                    "Likely LocalPlayer not initialized yet (LocalAvatarSeatIndex == -1) or specificIndex missing.");
                return;
            }

            if (valueSource == ValueSource.TypedNumber)
            {
                var typed = numberKind == ValueNumberKind.Decimal
                    ? new GenericProperty { type = GlobalEnum.PropertyType.Float, value = decimalValue }
                    : new GenericProperty { type = GlobalEnum.PropertyType.Int, value = propertyValue };
                foreach (var deck in decks) Apply(deck, typed);
                return;
            }

            var refDecks = smc.GetActorDeck(refActor);
            if (refDecks == null)
            {
                DealLogger.LogWarning(LogCategory.FSM,
                    $"ChangeValueAction '{name}': the side that holds '{refActorPropertyName}' ({refActor.type}/sub {refActor.subDeckIndex}) resolved to null. " +
                    "Likely LocalPlayer not initialized yet.");
                return;
            }
            foreach (var deck in decks)
            {
                foreach (var refDeck in refDecks)
                {
                    var amount = refDeck.GetCustomProperty(refActorPropertyName);
                    if (amount == null)
                    {
                        DealLogger.LogError(LogCategory.FSM,
                            $"ChangeValueAction '{name}': no value '{refActorPropertyName}' on '{refDeck.name}'; '{propertyName}' is left alone.");
                        continue;
                    }
                    Apply(deck, amount);
                }
            }
        }

        private void Apply(CardHolder deck, GenericProperty amount)
        {
            // Setting from another value copies it as it is, whatever its type (number, text, ...)
            if (propertyValueAction == NumberModifyType.Set && valueSource == ValueSource.AnotherValue)
            {
                deck.SetCustomProperty(propertyName, new GenericProperty { type = amount.type, value = amount.value });
                return;
            }

            var isDecimal = amount.type == GlobalEnum.PropertyType.Float;
            if (!isDecimal && amount.type != GlobalEnum.PropertyType.Int)
            {
                DealLogger.LogError(LogCategory.FSM,
                    $"ChangeValueAction '{name}': the amount for '{propertyName}' is {amount.type}, not a number; only Set can use it.");
                return;
            }

            var current = deck.GetCustomProperty(propertyName);
            if (current == null)
            {
                current = isDecimal
                    ? new GenericProperty { type = GlobalEnum.PropertyType.Float, value = 0f }
                    : new GenericProperty { type = GlobalEnum.PropertyType.Int, value = 0 };
            }
            if (current.type != amount.type)
            {
                DealLogger.LogError(LogCategory.FSM,
                    $"ChangeValueAction '{name}': '{propertyName}' on '{deck.name}' is {current.type} but the amount is {amount.type}.");
                return;
            }

            if (isDecimal)
            {
                deck.SetCustomProperty(propertyName, new GenericProperty
                {
                    type = GlobalEnum.PropertyType.Float,
                    value = ApplyDecimal((float)current.value, (float)amount.value),
                });
            }
            else
            {
                // Same op table as commands, previews and popups, so every NumberModifyType means one thing everywhere
                deck.SetCustomProperty(propertyName, new GenericProperty
                {
                    type = GlobalEnum.PropertyType.Int,
                    value = NumberModifyMath.Apply((int)current.value, propertyValueAction, (int)amount.value),
                });
            }
        }

        private float ApplyDecimal(float current, float amount)
        {
            switch (propertyValueAction)
            {
                case NumberModifyType.Add: return current + amount;
                case NumberModifyType.Minus: return current - amount;
                case NumberModifyType.Multiply: return current * amount;
                case NumberModifyType.Divide: return amount != 0f ? current / amount : current;
                case NumberModifyType.ScalePermille: return current * amount / NumberModifyMath.PermilleOne;
                case NumberModifyType.Set: return amount;
                default: return current;
            }
        }
    }
}
