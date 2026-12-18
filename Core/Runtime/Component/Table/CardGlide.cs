using UnityEngine;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Makes a card travel to its place instead of jumping there. The layout moves the card itself in
    /// one step; this lets the visible part of the card follow smoothly. It changes nothing in the
    /// rules or the timing of the game.
    /// </summary>
    public class CardGlide : MonoBehaviour
    {
        [Tooltip("Higher is quicker. 10 covers most of the way in about a quarter of a second.")]
        [SerializeField] private float speed = 10f;

        private Transform _visual;
        private Vector3 _shown;
        private bool _placed;
        private bool _moving;

        private static int _movingCount;

        /// <summary> True while any card on the table is still gliding to its place. </summary>
        public static bool AnyMoving => _movingCount > 0;

        private void SetMoving(bool moving)
        {
            if (moving == _moving) return;
            _moving = moving;
            _movingCount += moving ? 1 : -1;
        }

        private void OnDisable() => SetMoving(false);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCount() => _movingCount = 0;

        public void StartFrom(Vector3 worldPosition)
        {
            _shown = worldPosition;
            _placed = true;
        }

        private void LateUpdate()
        {
            if (_visual == null)
            {
                _visual = transform.childCount > 0 ? transform.GetChild(0) : null;
                if (_visual == null) return;
            }

            var target = transform.position;
            if (!_placed)
            {
                _shown = target;
                _placed = true;
            }

            _shown = Vector3.Lerp(_shown, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
            if ((_shown - target).sqrMagnitude < 0.0001f) _shown = target;
            _visual.position = _shown;
            SetMoving(_shown != target);
        }
    }
}
