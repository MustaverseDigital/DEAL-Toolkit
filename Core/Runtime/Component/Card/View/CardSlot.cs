using UnityEngine;

namespace Mustaverse.DEAL.Card
{
    /// <summary>
    /// A lightweight transform placeholder representing a card's "home" position.
    /// Position is set immediately by the layout manager - no animations.
    /// The CardView follows this slot with optional smoothing.
    /// </summary>
    public class CardSlot : MonoBehaviour
    {
        [Header("Slot State")]
        [SerializeField] private int _slotIndex;
        public int SlotIndex
        {
            get => _slotIndex;
            set => _slotIndex = value;
        }

        [Header("Bound Card")]
        [SerializeField] private CardModel _boundCard;
        public CardModel BoundCard => _boundCard;
        
        /// <summary>
        /// Reference to the view component that follows this slot (loosely typed to avoid circular deps)
        /// </summary>
        public MonoBehaviour BoundView { get; private set; }

        /// <summary>
        /// Bind a card model to this slot
        /// </summary>
        public void BindCard(CardModel card, MonoBehaviour view = null)
        {
            _boundCard = card;
            BoundView = view;
        }

        /// <summary>
        /// Unbind the current card from this slot
        /// </summary>
        public void UnbindCard()
        {
            _boundCard = null;
            BoundView = null;
        }

        /// <summary>
        /// Check if this slot has a card bound
        /// </summary>
        public bool HasCard => _boundCard != null;

        /// <summary>
        /// Set the slot's local position immediately (called by layout manager)
        /// </summary>
        public void SetLocalPosition(Vector3 position)
        {
            transform.localPosition = position;
        }

        /// <summary>
        /// Set the slot's local rotation immediately (called by layout manager)
        /// </summary>
        public void SetLocalRotation(Quaternion rotation)
        {
            transform.localRotation = rotation;
        }

        /// <summary>
        /// Set both position and rotation immediately
        /// </summary>
        public void SetLocalTransform(Vector3 position, Quaternion rotation)
        {
            transform.localPosition = position;
            transform.localRotation = rotation;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            // Draw a small indicator for the slot position in editor
            Gizmos.color = HasCard ? Color.green : Color.gray;
            Gizmos.DrawWireCube(transform.position, Vector3.one * 0.2f);
            
            // Draw forward direction
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(transform.position, transform.forward * 0.3f);
        }
#endif
    }
}

