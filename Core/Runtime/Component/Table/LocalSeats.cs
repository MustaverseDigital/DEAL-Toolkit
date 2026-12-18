using System.Collections;
using Mustaverse.DEAL.Utility;
using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Fills the remaining seats of a table on one device. The engine seats one player by itself; a game
    /// for several seats that runs on a single device needs the others spawned, which is all this does.
    /// With "Enable Local Multiplayer" off in the game's Global Info, the extra seats are computer players.
    /// </summary>
    public class LocalSeats : MonoBehaviour
    {
        [Tooltip("Seed for shuffles and draws. 0 = a different game every time.")]
        [SerializeField] private int seed;

        [Tooltip("Size of the player badges on this table.")]
        [SerializeField] private float avatarScale = 1f;

        [Tooltip("Badge colour of the seat whose turn it is, and of the others.")]
        [SerializeField] private Color turnColor = new Color(1f, 0.78f, 0.2f);
        [SerializeField] private Color waitingColor = new Color(0.12f, 0.16f, 0.2f, 0.85f);

        private void Awake()
        {
            if (seed != 0) RNGProvider.Initialize(seed);
        }

        private IEnumerator Start()
        {
            // The engine seats the first player in its own Start; wait until that has happened.
            yield return null;

            var engine = DealEngine.Instance;
            var seats = engine.Table.SeatArray;
            for (var i = engine.AvatarList.Count; i < engine.GlobalInfoSO.MaxPlayerCount; i++)
                engine.SpawnAvatar();

            // The game started when the last seat filled, and the engine has now numbered the seats
            // (by network id, not by spawn order). Put every avatar on its own seat, and turn the table
            // so the local player sits where the scene drew the first seat.
            var places = new Vector2[seats.Length];
            var handPlaces = new Vector2[seats.Length];
            var handScales = new Vector3[seats.Length];
            for (var i = 0; i < seats.Length; i++)
            {
                places[i] = Place(seats[i]).anchoredPosition;
                handPlaces[i] = Place(HandOf(seats[i])).anchoredPosition;
                handScales[i] = HandOf(seats[i]).transform.localScale;
            }

            var local = Mathf.Max(0, engine.LocalAvatarSeatIndex);
            for (var i = 0; i < seats.Length; i++)
            {
                var seat = seats[(local + i) % seats.Length];
                Place(seat).anchoredPosition = places[i];
                Place(HandOf(seat)).anchoredPosition = handPlaces[i];
                HandOf(seat).transform.localScale = handScales[i];
            }

            foreach (var avatar in engine.AvatarList)
            {
                if (avatar.SeatId < 0 || avatar.SeatId >= seats.Length) continue;
                avatar.transform.SetParent(seats[avatar.SeatId].transform, false);
                avatar.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                avatar.transform.localScale = Vector3.one * avatarScale;
                avatar.transform.SetAsFirstSibling();
            }
        }

        /// <summary> Lights the badge of the seat whose turn it is. </summary>
        private void LateUpdate()
        {
            var engine = DealEngine.Instance;
            if (engine == null || engine.StateMachineComponent == null || engine.StateMachineComponent.CurrentState == null) return;
            var current = engine.StateMachineComponent.CurrentAvatar;
            foreach (var avatar in engine.AvatarList)
            {
                if (avatar == null || !avatar.TryGetComponent<UnityEngine.UI.Image>(out var badge)) continue;
                badge.color = avatar == current ? turnColor : waitingColor;
                if (avatar.NameText != null) avatar.NameText.color = avatar == current ? Color.black : Color.white;
            }
        }

        private static BaseDeck HandOf(BaseSeat seat) => seat.GetComponentInChildren<BaseDeck>(true);

        private static RectTransform Place(Component c) => (RectTransform)c.transform;
    }
}
