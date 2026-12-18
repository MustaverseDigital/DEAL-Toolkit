using TMPro;
using UnityEngine;

namespace Mustaverse.DEAL.Samples.CrazyEights
{
    /// <summary>
    /// Shows the suit a player named with an eight. It reads the same whole-number value on the discard
    /// pile that the play rule reads, and shows nothing while no suit is named.
    /// </summary>
    public class SuitToFollowLabel : MonoBehaviour
    {
        [SerializeField] private BaseDeck pile;
        [SerializeField] private string valueName = "NamedSuit";
        [SerializeField] private TMP_Text label;
        [SerializeField] private string[] suitNames = { "SPADES", "HEARTS", "DIAMONDS", "CLUBS" };

        private void LateUpdate()
        {
            if (pile == null || label == null) return;
            pile.CustomProperties.TryGetValue(valueName, out var property);
            var suit = property != null && property.value is int value ? value : -1;
            label.text = suit >= 0 && suit < suitNames.Length ? "Follow " + suitNames[suit] : "";
        }
    }
}
