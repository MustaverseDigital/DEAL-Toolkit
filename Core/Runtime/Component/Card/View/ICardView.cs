namespace Mustaverse.DEAL.Card
{
    /// <summary>
    /// Interface for card views that can be initialized with a model and slot.
    /// Allows flexibility in choosing different view implementations
    /// (CardView, CardViewTween, CardViewFeel, or custom implementations).
    /// </summary>
    public interface ICardView
    {
        /// <summary>
        /// The model this view represents
        /// </summary>
        CardModel Model { get; }
        
        /// <summary>
        /// The slot this view follows
        /// </summary>
        CardSlot TargetSlot { get; }
        
        /// <summary>
        /// Initialize the view with model and slot
        /// </summary>
        /// <param name="model">The card model</param>
        /// <param name="slot">The target slot to follow</param>
        /// <param name="snapToSlot">If true, immediately snap to slot position. If false, lerp from current position.</param>
        void Initialize(CardModel model, CardSlot slot, bool snapToSlot = true);
        
        /// <summary>
        /// Set the target slot to follow
        /// </summary>
        void SetTargetSlot(CardSlot slot);
        
        /// <summary>
        /// Whether the view is currently being dragged
        /// </summary>
        bool IsDragging { get; }
        
        /// <summary>
        /// Start dragging the card
        /// </summary>
        void StartDrag(UnityEngine.Vector3 worldPointerPos, float screenZ);
        
        /// <summary>
        /// Update drag position
        /// </summary>
        void UpdateDrag(UnityEngine.Vector3 worldPointerPos);
        
        /// <summary>
        /// End drag and return to slot
        /// </summary>
        void EndDrag();
        
        /// <summary>
        /// Snap immediately to slot position
        /// </summary>
        void SnapToSlot();
        
        /// <summary>
        /// Pause following behavior
        /// </summary>
        void PauseFollowing();
        
        /// <summary>
        /// Resume following behavior
        /// </summary>
        void ResumeFollowing();
    }
}

