using System.Collections;
using System.Collections.Generic;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL
{
    [CreateAssetMenu(fileName = "GlobalInfo", menuName = "DEAL/Data/Global Info")]
    public class GlobalInfoSO : ScriptableObject
    {
        public string ABkey
        {
            get
            {
                return name;
            }
        }
        public string GameName = "Poker";

        [Header("Player Settings")]
        public string AvatarPrefabPath;
        public int MaxPlayerCount;
        public int DeckPerPlayer;
        public bool EnableLocalMultiplayer = false;

        #region Tile definition
        [Header("Tile Settings")]
        public TileSO[] Tiles;

        #endregion

        #region Deck definitions
        [Header("Deck Settings")]
        public DeckSO[] SystemDecks;
        public DeckSO[] PlayerDecks;
        #endregion

        #region Card definitions
        [Header("Card Settings")]
        public string cardPrefabPath;
        #endregion

        #region State Machine
        [Header("State Machine"), SerializeField]
        private ScriptableStateMachine stateMachine;
        public ScriptableStateMachine StateMachine
        {
            get => stateMachine;
        }
        #endregion

        [Header("Network Mode")]
        public bool NetworkMode = false;
    }
}
