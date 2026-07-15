using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Mustaverse.DEAL
{
    [CreateAssetMenu(fileName = "NewDeck", menuName = "DEAL/Data/Deck")]
    public class DeckSO : ScriptableObject
    {
        [Tooltip("Designer-friendly label shown in ActionActorParams dropdowns. Falls back to asset filename if empty.")]
        public string displayName;

        /// <summary>Display label for editor UI. Returns displayName if set, otherwise asset filename.</summary>
        public string Label => string.IsNullOrEmpty(displayName) ? name : displayName;

        public string ABkey;
        public int index;
        public Transform PivotTarget;
        public List<CardSO> CardPool;

        public delegate void TapEvent(BaseCard c);
        public TapEvent OnTapEvent;

        public delegate void DrawEvent();
        public DrawEvent OnDrawEvent;

        public delegate void DealEvent(BaseDeck d);
        public DealEvent OnDealEvent;

        public delegate void AddEvent(BaseCard c);
        public AddEvent OnAddEvent;
    }
}
