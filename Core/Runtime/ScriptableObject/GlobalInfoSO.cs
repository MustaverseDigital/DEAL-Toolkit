using System.Collections;
using System.Collections.Generic;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Whose hands a screen shows face up when one device plays several seats (computer players, or
    /// people taking turns on the same device). It only decides what is drawn: the device always knows
    /// the cards of the seats it plays, otherwise it could not play them.
    /// </summary>
    public enum LocalHandVisibility
    {
        /// Only the local player's own hand. Computer players hold their cards face down.
        OwnSeatOnly = 0,
        /// Every hand on this device is face up (teaching, debugging, open-hand games).
        Open = 1,
        /// Only the hand of the seat whose turn it is: pass the device around the table.
        CurrentPlayerOnly = 2,
    }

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

        [Tooltip("Whose hands this screen shows face up when several seats are played on one device. " +
                 "Seats played on other devices are always face down here.")]
        public LocalHandVisibility LocalHands = LocalHandVisibility.OwnSeatOnly;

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
