using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Mustaverse.DEAL.Card
{
    /// <summary>
    /// Handles all user input for a card and translates it to model/view commands.
    /// Determines intent (select, drag, reorder, ownership transfer) and dispatches accordingly.
    /// </summary>
    public class CardController : MonoBehaviour, 
        IPointerEnterHandler, IPointerExitHandler, 
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        #region References
        
        [Header("References")]
        public CardModel Model;
        public CardView View;
        
        #endregion

        #region Settings
        
        [Header("Drag Settings")]
        [Tooltip("Pixel distance before drag starts")]
        public float dragThreshold = 10f;
        
        [Tooltip("Whether dragging is enabled")]
        public bool draggingEnabled = true;
        
        [Header("Long Press Settings")]
        [Tooltip("Duration in seconds to trigger long press")]
        public float longPressDuration = 0.5f;
        
        [Tooltip("Whether long press is enabled")]
        public bool longPressEnabled = true;
        
        [Header("Selection Settings")]
        [Tooltip("Whether selection is enabled")]
        public bool selectionEnabled = true;
        
        #endregion

        #region Internal State
        
        private bool _isPointerDown;
        private Vector2 _pointerDownScreenPos;
        private float _pointerDownTime;
        private bool _isDragging;
        private bool _longPressTriggered;
        private bool _suppressNextClick;
        private Coroutine _longPressCoroutine;
        private float _dragScreenZ;
        private Transform _originalParent;
        
        #endregion

        #region Events
        
        public event System.Action OnHoverEnter;
        public event System.Action OnHoverExit;
        public event System.Action OnClick;
        public event System.Action OnLongPress;
        public event System.Action OnDragStart;
        public event System.Action OnDragEnd;
        
        #endregion

        #region Pointer Handlers
        
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_isDragging) return;
            OnHoverEnter?.Invoke();
        }
        
        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isPointerDown && !_isDragging && !_longPressTriggered)
            {
                // Pointer left card before long press completed - try to start drag
                TryStartDrag(eventData);
            }
            
            OnHoverExit?.Invoke();
        }
        
        public void OnPointerDown(PointerEventData eventData)
        {
            _isPointerDown = true;
            _pointerDownScreenPos = eventData.position;
            _pointerDownTime = Time.time;
            _longPressTriggered = false;
            _suppressNextClick = false;
            
            if (longPressEnabled)
            {
                _longPressCoroutine = StartCoroutine(CheckLongPress());
            }
        }
        
        public void OnPointerUp(PointerEventData eventData)
        {
            _isPointerDown = false;
            
            if (_longPressCoroutine != null)
            {
                StopCoroutine(_longPressCoroutine);
                _longPressCoroutine = null;
            }
            
            if (_isDragging)
            {
                EndDrag(eventData);
            }
        }
        
        public void OnPointerClick(PointerEventData eventData)
        {
            if (_suppressNextClick)
            {
                _suppressNextClick = false;
                return;
            }
            
            if (!selectionEnabled) return;
            
            HandleClick();
        }
        
        #endregion

        #region Drag Handlers
        
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!_isDragging && _isPointerDown)
            {
                TryStartDrag(eventData);
            }
        }
        
        public void OnDrag(PointerEventData eventData)
        {
            if (!draggingEnabled)
            {
                if (_isDragging) EndDrag(eventData);
                return;
            }
            
            if (!_isPointerDown || _longPressTriggered) return;
            
            // Check if we should start dragging
            if (!_isDragging)
            {
                float distance = Vector2.Distance(_pointerDownScreenPos, eventData.position);
                if (distance >= dragThreshold)
                {
                    TryStartDrag(eventData);
                }
                return;
            }
            
            // Update drag
            UpdateDrag(eventData);
            CheckReorderIntent();
        }
        
        public void OnEndDrag(PointerEventData eventData)
        {
            // Actual end happens in OnPointerUp for consistency
        }
        
        #endregion

        #region Drag Logic
        
        private void TryStartDrag(PointerEventData eventData)
        {
            if (!draggingEnabled) return;
            if (_longPressTriggered) return;
            if (!CanDrag()) return;
            
            _suppressNextClick = true;
            
            // Cancel long press
            if (_longPressCoroutine != null)
            {
                StopCoroutine(_longPressCoroutine);
                _longPressCoroutine = null;
            }
            
            var cam = Camera.main;
            if (cam == null) return;
            
            _dragScreenZ = cam.WorldToScreenPoint(transform.position).z;
            Vector3 worldPointerPos = ScreenToWorld(eventData.position);
            
            _originalParent = transform.parent;
            _isDragging = true;
            
            View?.StartDrag(worldPointerPos, _dragScreenZ);
            OnDragStart?.Invoke();
        }
        
        private void UpdateDrag(PointerEventData eventData)
        {
            Vector3 worldPointerPos = ScreenToWorld(eventData.position);
            View?.UpdateDrag(worldPointerPos);
        }
        
        private void EndDrag(PointerEventData eventData)
        {
            if (!_isDragging) return;
            
            _isDragging = false;
            
            // Check for ownership transfer
            var targetHolder = DetectDropTarget(eventData);
            
            if (targetHolder != null && targetHolder != Model?.Owner)
            {
                // Ownership transfer requested
                RequestOwnershipTransfer(targetHolder);
            }
            else
            {
                // Stay in current holder, finalize reorder
                FinalizeReorder();
            }
            
            View?.EndDrag();
            OnDragEnd?.Invoke();
            
            StartCoroutine(ResetClickSuppressionNextFrame());
        }
        
        private void CheckReorderIntent()
        {
            if (_originalParent == null || Model?.Owner == null) return;
            
            // Calculate desired index based on current position
            Vector3 localPos = _originalParent.InverseTransformPoint(transform.position);
            int desiredIndex = CalculateDesiredIndex(localPos);
            
            if (desiredIndex != Model.SlotIndex)
            {
                // Request reorder - this will trigger immediate slot repositioning
                RequestReorder(desiredIndex);
            }
        }
        
        private int CalculateDesiredIndex(Vector3 localPos)
        {
            if (_originalParent == null) return 0;
            
            int index = 0;
            for (int i = 0; i < _originalParent.childCount; i++)
            {
                var child = _originalParent.GetChild(i);
                if (child == transform) continue;
                
                var childLocal = _originalParent.InverseTransformPoint(child.position);
                if (childLocal.x < localPos.x) index++;
            }
            
            return Mathf.Clamp(index, 0, _originalParent.childCount - 1);
        }
        
        #endregion

        #region Long Press
        
        private IEnumerator CheckLongPress()
        {
            while (longPressEnabled && _isPointerDown && !_isDragging)
            {
                if (Time.time - _pointerDownTime >= longPressDuration)
                {
                    HandleLongPress();
                    _longPressTriggered = true;
                    _isPointerDown = false;
                    yield break;
                }
                yield return null;
            }
        }
        
        private void HandleLongPress()
        {
            _suppressNextClick = true;
            OnLongPress?.Invoke();
        }
        
        #endregion

        #region Click/Selection Logic
        
        private void HandleClick()
        {
            if (Model == null) return;
            
            // Toggle selection
            Model.SetSelected(!Model.IsSelected);
            OnClick?.Invoke();
        }
        
        #endregion

        #region Ownership & Reorder
        
        private CardHolder DetectDropTarget(PointerEventData eventData)
        {
            // Raycast or overlap check to find valid drop targets
            var cam = Camera.main;
            if (cam == null) return null;
            
            Ray ray = cam.ScreenPointToRay(eventData.position);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f))
            {
                var holder = hit.collider.GetComponentInParent<CardHolder>();
                if (holder != null && holder != Model?.Owner)
                {
                    return holder;
                }
            }
            
            return null;
        }
        
        private void RequestOwnershipTransfer(CardHolder newHolder)
        {
            if (Model?.Owner == null || newHolder == null) return;
            
            // Use existing CardHolder transfer mechanism
            var baseCard = GetComponent<BaseCard>();
            if (baseCard != null)
            {
                Model.Owner.TransferCard(baseCard, newHolder);
            }
        }
        
        private void RequestReorder(int newIndex)
        {
            if (Model == null) return;
            
            // Update model - this triggers immediate layout refresh
            Model.SetSlotIndex(newIndex);
            
            // Also update sibling index for Unity hierarchy
            transform.SetSiblingIndex(newIndex);
        }
        
        private void FinalizeReorder()
        {
            // Any cleanup after drag reorder completes
        }
        
        #endregion

        #region Utilities
        
        private bool CanDrag()
        {
            return true;
        }
        
        private Vector3 ScreenToWorld(Vector2 screenPos)
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.zero;
            
            return cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, _dragScreenZ));
        }
        
        private IEnumerator ResetClickSuppressionNextFrame()
        {
            yield return null;
            _suppressNextClick = false;
        }
        
        #endregion

        #region Public API
        
        /// <summary>
        /// Enable or disable all interaction
        /// </summary>
        public void SetInteractable(bool interactable)
        {
            draggingEnabled = interactable;
            selectionEnabled = interactable;
            longPressEnabled = interactable;
        }
        
        /// <summary>
        /// Force cancel any ongoing drag
        /// </summary>
        public void CancelDrag()
        {
            if (_isDragging)
            {
                _isDragging = false;
                View?.EndDrag();
            }
        }
        
        #endregion
    }
}
