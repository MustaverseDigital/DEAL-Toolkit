using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Mustaverse.DEAL
{
    [CreateAssetMenu(fileName = "NewTile", menuName = "DEAL/Data/Tile")]
    public class TileSO : ScriptableObject
    {
        [Tooltip("Designer-friendly label shown in ActionActorParams dropdowns. Falls back to asset filename if empty.")]
        public string displayName;

        /// <summary>Display label for editor UI. Returns displayName if set, otherwise asset filename.</summary>
        public string Label => string.IsNullOrEmpty(displayName) ? name : displayName;

        public int Index;
        public List<CardSO> CardPool;

        [Tooltip("FlatList: equal-probability draw from CardPool.\nWeighted: proportional-probability draw from WeightedCardPool.")]
        public TilePoolMode Pool_Mode;

        [Tooltip("Entries used when Pool_Mode = Weighted. Each entry carries a CardSO and an integer weight.")]
        public List<WeightedCardEntry> WeightedCardPool;

        public delegate void ShuffleEvent();
        public ShuffleEvent OnShuffleEvent;

        public delegate void DealEvent(int index);
        public DealEvent OnDealEvent;

        public delegate void AddCardEvent(BaseCard card);
        public AddCardEvent OnAddCardEvent;
    }
}
