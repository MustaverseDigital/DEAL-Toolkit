using TMPro;
using UnityEngine;

namespace Mustaverse.DEAL.UI
{
    /// <summary>
    /// Shows one stored value of a pile as text — a player's chips, the pot, a score — and nothing
    /// else. It writes the text when the value is set, not every frame, and never changes the value.
    ///
    /// Point it at a pile in the scene and name the value. For a pile that only exists once the game
    /// runs, call <see cref="Bind"/>.
    /// </summary>
    public class ValueLabel : MonoBehaviour
    {
        [Tooltip("The pile that carries the value: a player's pile for chips, a table pile for the pot.")]
        [SerializeField] private CardHolder holder;

        [Tooltip("Name of the value to show, e.g. Chips or Pot.")]
        [SerializeField] private string valueName = "Chips";

        [Tooltip("The text to write to. Left empty, a text on this object is used.")]
        [SerializeField] private TMP_Text label;

        [Tooltip("How the value is written; {0} is the value. Example: \"Pot {0}\".")]
        [SerializeField] private string format = "{0}";

        [Tooltip("What to show while the value has never been set.")]
        [SerializeField] private string textWhenUnset = "";

        private CardHolder _listeningTo;

        public CardHolder Holder => holder;
        public string ValueName => valueName;

        /// <summary> Shows another pile's value (or another value of the same pile) from now on. </summary>
        public void Bind(CardHolder newHolder, string newValueName = null)
        {
            holder = newHolder;
            if (newValueName != null) valueName = newValueName;
            Listen();
            Refresh();
        }

        /// <summary> Writes the value as it is now. </summary>
        public void Refresh()
        {
            if (label == null) label = GetComponent<TMP_Text>();
            if (label == null) return;

            GenericProperty value = null;
            if (holder != null && !string.IsNullOrEmpty(valueName)) holder.CustomProperties.TryGetValue(valueName, out value);
            label.text = value == null || value.value == null
                ? textWhenUnset
                : string.Format(string.IsNullOrEmpty(format) ? "{0}" : format, value.ToString());
        }

        private void OnEnable()
        {
            Listen();
            Refresh();
        }

        private void OnDisable() => StopListening();

        private void OnDestroy() => StopListening();

        private void Listen()
        {
            if (_listeningTo == holder) return;
            StopListening();
            if (holder == null) return;
            holder.CustomPropertyChanged += OnValueSet;
            _listeningTo = holder;
        }

        private void StopListening()
        {
            if (_listeningTo != null) _listeningTo.CustomPropertyChanged -= OnValueSet;
            _listeningTo = null;
        }

        private void OnValueSet(string key, GenericProperty value)
        {
            if (key == valueName) Refresh();
        }
    }
}
