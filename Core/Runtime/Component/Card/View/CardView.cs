using UnityEngine;

namespace Mustaverse.DEAL.Card
{
    /// <summary>
    /// Defines which axis the card face points toward
    /// </summary>
    public enum CardFaceAxis
    {
        /// <summary>Card faces forward (Z+), slot rotation used directly</summary>
        Forward,
        /// <summary>Card faces right (X+), applies -90° Y rotation to slot</summary>
        Right,
        /// <summary>Card faces left (X-), applies +90° Y rotation to slot</summary>
        Left,
        /// <summary>Card faces up (Y+), applies -90° X rotation to slot</summary>
        Up,
        /// <summary>Card faces down (Y-), applies +90° X rotation to slot</summary>
        Down,
        /// <summary>Card faces backward (Z-), applies 180° Y rotation to slot</summary>
        Back,
        /// <summary>Use custom rotation offset</summary>
        Custom
    }

    /// <summary>
    /// Visual representation of a card that smoothly follows its target CardSlot.
    /// Handles all visual states including selection offset and drag behavior.
    /// This base implementation uses pure Unity (no external dependencies).
    /// For enhanced tweening, use CardViewTween subclass with DOTween.
    /// </summary>
    public class CardView : MonoBehaviour, ICardView
    {
        #region References
        
        [Header("Target")]
        [SerializeField] protected CardSlot _targetSlot;
        public CardSlot TargetSlot => _targetSlot;
        
        [Header("Model Reference")]
        [SerializeField] private CardModel _model;
        public CardModel Model => _model;
        
        #endregion

        #region Orientation Settings
        
        [Header("Card Orientation")]
        [Tooltip("Which axis the card's face points toward. Use this when card prefab orientation differs from slot orientation.")]
        public CardFaceAxis cardFaceAxis = CardFaceAxis.Forward;
        
        [Tooltip("Custom rotation offset applied to slot rotation. Only used when cardFaceAxis is Custom.")]
        public Vector3 customRotationOffset = Vector3.zero;
        
        #endregion

        #region Follow Settings
        
        [Header("Follow Settings")]
        [Tooltip("How fast the view follows the slot. Higher = snappier.")]
        public float followSpeed = 15f;
        
        [Tooltip("Distance threshold below which we snap instead of lerp")]
        public float snapThreshold = 0.01f;
        
        [Tooltip("Duration for smooth transitions (used for return-to-slot animations)")]
        public float transitionDuration = 0.15f;
        
        #endregion

        #region Selection Settings
        
        [Header("Selection Offset")]
        [Tooltip("Offset applied when card is selected (local space of slot)")]
        public Vector3 selectedOffset = new Vector3(0, 0, -0.5f);
        
        [Tooltip("How fast the selection offset transitions")]
        public float selectionTransitionSpeed = 10f;
        
        #endregion

        #region Drag State
        
        [Header("Drag State (Read-Only)")]
        [SerializeField] protected bool _isDragging;
        public bool IsDragging => _isDragging;
        
        /// <summary>
        /// Whether the view is currently moving towards its target slot position.
        /// Returns false when the card has reached (or snapped to) its destination.
        /// </summary>
        public bool IsMoving
        {
            get
            {
                if (_targetSlot == null) return false;
                if (_isDragging) return false;
                if (_isReturningToSlot) return true;
                
                // Check if position is close enough to target
                Vector3 targetPos = GetTargetPosition();
                float distance = Vector3.Distance(transform.position, targetPos);
                return distance > snapThreshold;
            }
        }
        
        protected Vector3 _dragOffset;
        protected float _dragScreenZ;
        protected Quaternion _preDragRotation;
        
        #endregion

        #region Internal State
        
        protected Vector3 _currentSelectionOffset;
        protected Vector3 _targetSelectionOffset;
        protected bool _isFollowing = true;
        
        // For smooth return-to-slot animation (pure Unity implementation)
        protected bool _isReturningToSlot;
        protected Vector3 _returnStartPos;
        protected Quaternion _returnStartRot;
        protected float _returnProgress;
        protected float _returnDuration;
        
        #endregion

        #region Unity Lifecycle
        
        protected virtual void OnEnable()
        {
            SubscribeToModelEvents();
        }
        
        protected virtual void OnDisable()
        {
            UnsubscribeFromModelEvents();
            StopTransitions();
        }
        
        protected virtual void Update()
        {
            if (_targetSlot == null) return;
            
            UpdateSelectionOffset();
            
            if (_isDragging) return;
            
            if (_isReturningToSlot)
            {
                UpdateReturnToSlot();
            }
            else if (_isFollowing)
            {
                UpdateFollowPosition();
                UpdateFollowRotation();
            }
        }
        
        #endregion

        #region Initialization
        
        /// <summary>
        /// Initialize the view with model and slot
        /// </summary>
        /// <param name="model">The card model</param>
        /// <param name="slot">The target slot to follow</param>
        /// <param name="snapToSlot">If true, immediately snap to slot position. If false, lerp from current position.</param>
        public virtual void Initialize(CardModel model, CardSlot slot, bool snapToSlot = true)
        {
            _model = model;
            SetTargetSlot(slot);
            SubscribeToModelEvents();
            
            // Snap to initial position only if requested
            if (snapToSlot && slot != null)
            {
                transform.position = slot.transform.position;
                transform.rotation = GetTargetRotation();
            }
            
            // Ensure following is enabled so the card will lerp to slot if not snapping
            _isFollowing = true;
        }
        
        /// <summary>
        /// Set the target slot to follow
        /// </summary>
        public virtual void SetTargetSlot(CardSlot slot)
        {
            _targetSlot = slot;
        }
        
        #endregion

        #region Model Event Subscription
        
        protected virtual void SubscribeToModelEvents()
        {
            if (_model == null) return;
            
            _model.OnSelectionChanged += OnModelSelectionChanged;
            _model.OnSlotIndexChanged += OnModelSlotIndexChanged;
            _model.OnDataChanged += OnModelDataChanged;
        }
        
        protected virtual void UnsubscribeFromModelEvents()
        {
            if (_model == null) return;
            
            _model.OnSelectionChanged -= OnModelSelectionChanged;
            _model.OnSlotIndexChanged -= OnModelSlotIndexChanged;
            _model.OnDataChanged -= OnModelDataChanged;
        }
        
        protected virtual void OnModelSelectionChanged(bool isSelected)
        {
            _targetSelectionOffset = isSelected ? selectedOffset : Vector3.zero;
            OnSelectionVisualChanged(isSelected);
        }
        
        protected virtual void OnModelSlotIndexChanged(int oldIndex, int newIndex)
        {
            // Slot position will change, view will follow automatically
        }
        
        protected virtual void OnModelDataChanged()
        {
            RefreshVisuals();
        }
        
        #endregion

        #region Following Logic
        
        protected virtual void UpdateSelectionOffset()
        {
            _currentSelectionOffset = Vector3.Lerp(
                _currentSelectionOffset, 
                _targetSelectionOffset, 
                selectionTransitionSpeed * Time.deltaTime
            );
        }
        
        protected virtual void UpdateFollowPosition()
        {
            if (_targetSlot == null) return;
            
            Vector3 targetPos = GetTargetPosition();
            float distance = Vector3.Distance(transform.position, targetPos);
            
            if (distance < snapThreshold)
            {
                transform.position = targetPos;
            }
            else
            {
                transform.position = Vector3.Lerp(
                    transform.position, 
                    targetPos, 
                    followSpeed * Time.deltaTime
                );
            }
        }
        
        protected virtual void UpdateFollowRotation()
        {
            if (_targetSlot == null) return;
            
            Quaternion targetRot = GetTargetRotation();
            float angleDiff = Quaternion.Angle(transform.rotation, targetRot);
            
            if (angleDiff < 0.5f)
            {
                transform.rotation = targetRot;
            }
            else
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, 
                    targetRot, 
                    followSpeed * Time.deltaTime
                );
            }
        }
        
        /// <summary>
        /// Pure Unity implementation of smooth return-to-slot animation
        /// </summary>
        protected virtual void UpdateReturnToSlot()
        {
            if (_targetSlot == null)
            {
                _isReturningToSlot = false;
                return;
            }
            
            _returnProgress += Time.deltaTime / _returnDuration;
            
            if (_returnProgress >= 1f)
            {
                transform.position = GetTargetPosition();
                transform.rotation = GetTargetRotation();
                _isReturningToSlot = false;
                _isFollowing = true;
                OnReturnToSlotComplete();
                return;
            }
            
            // Smooth easing (ease out quad)
            float t = 1f - (1f - _returnProgress) * (1f - _returnProgress);
            
            transform.position = Vector3.Lerp(_returnStartPos, GetTargetPosition(), t);
            transform.rotation = Quaternion.Slerp(_returnStartRot, GetTargetRotation(), t);
        }
        
        /// <summary>
        /// Start a smooth transition back to the slot position
        /// </summary>
        protected virtual void StartReturnToSlot(float duration = -1f)
        {
            if (_targetSlot == null) return;
            
            _returnStartPos = transform.position;
            _returnStartRot = transform.rotation;
            _returnProgress = 0f;
            _returnDuration = duration > 0 ? duration : transitionDuration;
            _isReturningToSlot = true;
            _isFollowing = false;
        }
        
        /// <summary>
        /// Called when return-to-slot animation completes. Override for custom behavior.
        /// </summary>
        protected virtual void OnReturnToSlotComplete()
        {
            // Override in subclass if needed
        }
        
        /// <summary>
        /// Stop any ongoing transitions
        /// </summary>
        protected virtual void StopTransitions()
        {
            _isReturningToSlot = false;
        }
        
        #endregion

        #region Drag Handling
        
        /// <summary>
        /// Start dragging the card. Called by CardController.
        /// </summary>
        public virtual void StartDrag(Vector3 worldPointerPos, float screenZ)
        {
            _isDragging = true;
            _isFollowing = false;
            _isReturningToSlot = false;
            _dragScreenZ = screenZ;
            _dragOffset = transform.position - worldPointerPos;
            _preDragRotation = transform.rotation;
            
            StopTransitions();
            FaceCamera();
        }
        
        /// <summary>
        /// Update drag position. Called by CardController during drag.
        /// </summary>
        public virtual void UpdateDrag(Vector3 worldPointerPos)
        {
            if (!_isDragging) return;
            transform.position = worldPointerPos + _dragOffset;
            FaceCamera();
        }
        
        /// <summary>
        /// End drag and return to slot. Called by CardController.
        /// </summary>
        public virtual void EndDrag()
        {
            if (!_isDragging) return;
            
            _isDragging = false;
            StartReturnToSlot(transitionDuration);
        }
        
        /// <summary>
        /// Snap immediately to slot position (no animation)
        /// </summary>
        public virtual void SnapToSlot()
        {
            if (_targetSlot == null) return;
            
            StopTransitions();
            
            transform.position = GetTargetPosition();
            transform.rotation = GetTargetRotation();
            _isFollowing = true;
        }
        
        #endregion

        #region Visual Helpers
        
        protected virtual void FaceCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            
            Vector3 dirToCamera = cam.transform.position - transform.position;
            dirToCamera.y = 0;
            if (dirToCamera.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(-dirToCamera, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 12f * Time.deltaTime);
            }
        }
        
        /// <summary>
        /// Override in subclass to handle selection visual changes (highlight, etc.)
        /// </summary>
        protected virtual void OnSelectionVisualChanged(bool isSelected)
        {
            // Override in the game's card view to play feedback
        }
        
        /// <summary>
        /// Override in subclass to refresh visual components when data changes
        /// </summary>
        protected virtual void RefreshVisuals()
        {
            // Override in the game's card view to rebuild card visuals
        }
        
        #endregion

        #region Public Utilities
        
        /// <summary>
        /// Temporarily pause following (useful during special animations)
        /// </summary>
        public void PauseFollowing()
        {
            _isFollowing = false;
        }
        
        /// <summary>
        /// Resume following after pause
        /// </summary>
        public void ResumeFollowing()
        {
            _isFollowing = true;
            _isReturningToSlot = false;
        }
        
        /// <summary>
        /// Get current target position including selection offset
        /// </summary>
        public Vector3 GetTargetPosition()
        {
            if (_targetSlot == null) return transform.position;
            
            Vector3 targetPos = _targetSlot.transform.position;
            if (_currentSelectionOffset.sqrMagnitude > 0.0001f)
            {
                targetPos += _targetSlot.transform.TransformDirection(_currentSelectionOffset);
            }
            return targetPos;
        }
        
        /// <summary>
        /// Get current target rotation with axis orientation offset applied
        /// </summary>
        public Quaternion GetTargetRotation()
        {
            if (_targetSlot == null) return transform.rotation;
            
            Quaternion slotRotation = _targetSlot.transform.rotation;
            Quaternion offset = GetOrientationOffset();
            
            return slotRotation * offset;
        }
        
        /// <summary>
        /// Get the rotation offset based on cardFaceAxis setting
        /// </summary>
        protected virtual Quaternion GetOrientationOffset()
        {
            switch (cardFaceAxis)
            {
                case CardFaceAxis.Forward:
                    return Quaternion.identity;
                case CardFaceAxis.Right:
                    // Card faces X+, need to rotate -90° around Y to align with Z+
                    return Quaternion.Euler(0, -90, 0);
                case CardFaceAxis.Left:
                    // Card faces X-, need to rotate +90° around Y to align with Z+
                    return Quaternion.Euler(0, 90, 0);
                case CardFaceAxis.Up:
                    // Card faces Y+, need to rotate -90° around X to align with Z+
                    return Quaternion.Euler(-90, 0, 0);
                case CardFaceAxis.Down:
                    // Card faces Y-, need to rotate +90° around X to align with Z+
                    return Quaternion.Euler(90, 0, 0);
                case CardFaceAxis.Back:
                    // Card faces Z-, need to rotate 180° around Y to align with Z+
                    return Quaternion.Euler(0, 180, 0);
                case CardFaceAxis.Custom:
                    return Quaternion.Euler(customRotationOffset);
                default:
                    return Quaternion.identity;
            }
        }
        
        #endregion
    }
}
