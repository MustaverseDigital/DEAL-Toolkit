using TMPro;
using UnityEngine;

namespace Mustaverse.DEAL.Samples.TexasHoldem
{
    /// <summary>
    /// Two lines of text beside a seat. The first is the player's chips, with what they have set
    /// aside for this hand. The second says where they stand in the hand: on the button, folded,
    /// all in, how much they have bet this round, and at the showdown the hand they hold.
    /// It only reads stored values; it changes nothing.
    /// </summary>
    public class SeatStatusLabel : MonoBehaviour
    {
        [Tooltip("The seat's hand: the pile that carries the player's values.")]
        [SerializeField] private CardHolder hand;

        [Tooltip("The table pile that carries the showdown value.")]
        [SerializeField] private CardHolder table;

        [SerializeField] private TMP_Text label;

        [Header("Names of the values")]
        [SerializeField] private string chipsValue = "Chips";
        [SerializeField] private string asideValue = "Aside";
        [SerializeField] private string betValue = "Bet";
        [SerializeField] private string foldedValue = "Folded";
        [SerializeField] private string buttonValue = "Button";
        [SerializeField] private string showdownValue = "Showdown";
        [SerializeField] private string handNameValue = "myRankCategory";

        private string _shown;

        private void LateUpdate()
        {
            if (hand == null || label == null) return;

            string status;
            if (Number(hand, foldedValue) >= 1) status = "FOLDED";
            else if (Number(table, showdownValue) >= 1) status = Text(hand, handNameValue).ToUpperInvariant();
            else if (Number(hand, betValue) > 0) status = (Number(hand, chipsValue) == 0 ? "ALL IN " : "BET ") + Number(hand, betValue);
            else status = "";

            var chips = "<color=#FFEB80>Chips " + Number(hand, chipsValue) + "</color>";
            var aside = Number(hand, asideValue);
            if (aside > 0) chips += " <size=75%>+" + aside + " aside</size>";
            var line = chips + "\n" + (Number(hand, buttonValue) >= 1 ? (status.Length > 0 ? "DEALER - " + status : "DEALER") : status);

            if (line == _shown) return;
            _shown = line;
            label.text = line;
        }

        private static int Number(CardHolder pile, string key)
        {
            if (pile == null || string.IsNullOrEmpty(key)) return 0;
            pile.CustomProperties.TryGetValue(key, out var property);
            return property != null && property.value is int number ? number : 0;
        }

        private static string Text(CardHolder pile, string key)
        {
            if (pile == null || string.IsNullOrEmpty(key)) return "";
            pile.CustomProperties.TryGetValue(key, out var property);
            return property != null && property.value is string text ? text : "";
        }
    }
}
