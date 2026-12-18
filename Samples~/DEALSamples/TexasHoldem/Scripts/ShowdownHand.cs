using UnityEngine;

namespace Mustaverse.DEAL.Samples.TexasHoldem
{
    /// <summary>
    /// A player's two hole cards. The other players' cards lie face down, and turn face up at the
    /// showdown for everyone who has not folded. It only decides what the screen draws: the flow
    /// says when the showdown is, by setting a value on a table pile.
    /// </summary>
    public class ShowdownHand : TablePile
    {
        [Tooltip("The table pile that carries the showdown value.")]
        [SerializeField] private CardHolder table;

        [Tooltip("Name of the value on that pile that is 1 or more during the showdown.")]
        [SerializeField] private string showdownValue = "Showdown";

        [Tooltip("Name of the value on this hand that is 1 or more once its player has folded.")]
        [SerializeField] private string foldedValue = "Folded";

        private CardHolder _listeningTo;

        public override bool ShowsFaceOnThisScreen =>
            base.ShowsFaceOnThisScreen || (Number(table, showdownValue) >= 1 && Number(this, foldedValue) < 1);

        private void OnEnable()
        {
            if (table == null || _listeningTo == table) return;
            table.CustomPropertyChanged += OnTableValue;
            _listeningTo = table;
        }

        private void OnDisable()
        {
            if (_listeningTo != null) _listeningTo.CustomPropertyChanged -= OnTableValue;
            _listeningTo = null;
        }

        private void OnTableValue(string key, GenericProperty value)
        {
            if (key == showdownValue) RefreshFaces();
        }

        private static int Number(CardHolder pile, string key)
        {
            if (pile == null || string.IsNullOrEmpty(key)) return 0;
            pile.CustomProperties.TryGetValue(key, out var property);
            return property != null && property.value is int number ? number : 0;
        }
    }
}
