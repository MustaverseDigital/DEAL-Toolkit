using System;
using System.Collections.Generic;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.Card
{
    /// <summary>
    /// Interface for card layout strategies
    /// </summary>
    public interface ICardLayout
    {
        void CalculateLayout(List<CardSlot> slots, Transform parent);
    }

    /// <summary>
    /// Manages CardSlot positions within a CardHolder.
    /// Positions slots IMMEDIATELY when cards change - no animations here.
    /// CardViews handle their own smooth following.
    /// </summary>
    public class CardLayoutManager : MonoBehaviour
    {
        #region Events
        
        /// <summary>
        /// Fired after layout is applied. Subscribe to handle post-layout operations like layer assignment.
        /// </summary>
        public event Action OnLayoutChanged;
        
        #endregion
        
        #region References
        
        [Header("References")]
        public CardHolder Owner;
        
        [Header("Slots")]
        [SerializeField] private List<CardSlot> _slots = new List<CardSlot>();
        public List<CardSlot> Slots => _slots;
        
        #endregion

        #region Layout Settings
        
        [Header("Layout Type")]
        public LayoutType CurrentLayoutType = LayoutType.Linear;
        
        [Header("Linear Layout Settings")]
        public float XInterval = 2.0f;
        public float YInterval = 0f;
        public float ZInterval = 0.1f;
        
        [Header("Fan Layout Settings")]
        public float FanRadius = 5f;
        public float FanAngle = 60f;
        public float FanCurveFactor = 0.2f;

        [Header("Grid Layout Settings")]
        [Tooltip("Number of columns in the grid. Default 3 (so a 3x3 table of 9 cards lays out as expected). " +
                 "Cards fill left-to-right, top-to-bottom; rows grow as needed beyond GridRows.")]
        public int GridColumns = 3;
        [Tooltip("Reference row count used for vertical centering. Default 3. The grid still grows past this " +
                 "if there are more cards than GridColumns * GridRows, it just centers around this many rows.")]
        public int GridRows = 3;
        [Tooltip("Horizontal spacing between grid columns. Falls back to XInterval when <= 0.")]
        public float GridXSpacing = 0f;
        [Tooltip("Vertical spacing between grid rows. Falls back to YInterval when <= 0.")]
        public float GridYSpacing = 0f;
        
        [Header("Slot Prefab")]
        public CardSlot SlotPrefab;
        
        #endregion

        #region Internal State
        
        private bool _layoutDirty;
        private bool _pendingUnlockEvent;
        
        #endregion

        public enum LayoutType
        {
            Linear,
            Fan,
            Grid,
            /// <summary>
            /// All slots share the same XY position. Z increments by <see cref="ZInterval"/>
            /// so the most recently added card sits on top in render order. Use for
            /// piles (discard, deck) where only the topmost card should be visible.
            /// </summary>
            Stacked
        }

        #region Unity Lifecycle
        
        private void Awake()
        {
            if (Owner == null)
            {
                Owner = GetComponent<CardHolder>();
            }
        }
        
        private void LateUpdate()
        {
            if (_layoutDirty)
            {
                ApplyLayout();
                _layoutDirty = false;
                
                // Send unlock event after layout is applied (immediate positioning complete)
                if (_pendingUnlockEvent)
                {
                    _pendingUnlockEvent = false;
                    SendUnlockSystemLockEvent();
                }
            }
        }
        
        #endregion

        #region System Lock
        
        /// <summary>
        /// Send the unlock system lock event
        /// </summary>
        private void SendUnlockSystemLockEvent()
        {
            NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, 
                new StateEventPayload()
                {
                    eventKey = "UnlockSystemLock",
                });
        }
        
        /// <summary>
        /// Mark that an unlock event should be sent after the next layout refresh.
        /// Call this after card transfers to release the system lock.
        /// </summary>
        public void RequestUnlockAfterLayout()
        {
            _pendingUnlockEvent = true;
            MarkLayoutDirty();
        }
        
        #endregion

        #region Public API
        
        /// <summary>
        /// Refresh layout immediately
        /// </summary>
        public void RefreshLayout()
        {
            ApplyLayout();
        }
        
        /// <summary>
        /// Mark layout as needing refresh (will apply in LateUpdate)
        /// </summary>
        public void MarkLayoutDirty()
        {
            _layoutDirty = true;
        }
        
        /// <summary>
        /// Add a slot for a new card
        /// </summary>
        /// <param name="card">The card model</param>
        /// <param name="view">The view component (MonoBehaviour)</param>
        /// <param name="snapToSlot">If true, snap card to slot immediately. If false, card lerps from current position.</param>
        public CardSlot AddSlot(CardModel card, MonoBehaviour view, bool snapToSlot = true)
        {
            CardSlot slot;
            
            if (SlotPrefab != null)
            {
                slot = Instantiate(SlotPrefab, transform);
            }
            else
            {
                var go = new GameObject($"Slot_{_slots.Count}");
                go.transform.SetParent(transform);
                slot = go.AddComponent<CardSlot>();
            }
            
            slot.SlotIndex = _slots.Count;
            slot.BindCard(card, view);
            _slots.Add(slot);
            
            // Initialize ICardView if the view implements it
            if (view is ICardView cardView)
            {
                cardView.Initialize(card, slot, snapToSlot);
            }
            
            RefreshLayout();
            return slot;
        }
        
        /// <summary>
        /// Remove a slot
        /// </summary>
        public void RemoveSlot(CardSlot slot)
        {
            if (!_slots.Contains(slot)) return;
            
            slot.UnbindCard();
            _slots.Remove(slot);
            
            // Update indices
            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].SlotIndex = i;
            }
            
            Destroy(slot.gameObject);
            RefreshLayout();
        }
        
        /// <summary>
        /// Reorder a slot to a new index
        /// </summary>
        public void ReorderSlot(CardSlot slot, int newIndex)
        {
            int oldIndex = _slots.IndexOf(slot);
            if (oldIndex < 0 || oldIndex == newIndex) return;
            
            newIndex = Mathf.Clamp(newIndex, 0, _slots.Count - 1);
            
            _slots.RemoveAt(oldIndex);
            _slots.Insert(newIndex, slot);
            
            // Update indices
            for (int i = 0; i < _slots.Count; i++)
            {
                _slots[i].SlotIndex = i;
            }
            
            RefreshLayout(); // Immediate reposition
        }
        
        /// <summary>
        /// Clear all slots
        /// </summary>
        public void ClearSlots()
        {
            foreach (var slot in _slots)
            {
                slot.UnbindCard();
                Destroy(slot.gameObject);
            }
            _slots.Clear();
        }
        
        /// <summary>
        /// Get slot at index
        /// </summary>
        public CardSlot GetSlot(int index)
        {
            if (index < 0 || index >= _slots.Count) return null;
            return _slots[index];
        }
        
        #endregion

        #region Layout Application
        
        private void ApplyLayout()
        {
            switch (CurrentLayoutType)
            {
                case LayoutType.Linear:
                    ApplyLinearLayout();
                    break;
                case LayoutType.Fan:
                    ApplyFanLayout();
                    break;
                case LayoutType.Grid:
                    ApplyGridLayout();
                    break;
                case LayoutType.Stacked:
                    ApplyStackedLayout();
                    break;
            }

            // Notify listeners that layout has changed (for layer assignments, etc.)
            OnLayoutChanged?.Invoke();
        }

        private void ApplyStackedLayout()
        {
            int count = _slots.Count;
            if (count == 0) return;
            for (int i = 0; i < count; i++)
            {
                _slots[i].SetLocalTransform(new Vector3(0f, 0f, i * ZInterval), Quaternion.identity);
            }
        }
        
        private void ApplyLinearLayout()
        {
            int count = _slots.Count;
            if (count == 0) return;
            
            float startX = -((count - 1) * XInterval) / 2f;
            
            for (int i = 0; i < count; i++)
            {
                var slot = _slots[i];
                Vector3 localPos = new Vector3(
                    startX + i * XInterval,
                    i * YInterval,
                    i * ZInterval
                );
                
                // Set IMMEDIATELY - no tweening
                slot.SetLocalTransform(localPos, Quaternion.identity);
            }
        }
        
        private void ApplyFanLayout()
        {
            int count = _slots.Count;
            if (count == 0) return;
            
            float angleStep = (count > 1) ? FanAngle / (count - 1) : 0f;
            float startAngle = -FanAngle / 2f;
            float mid = (count - 1) / 2f;
            
            for (int i = 0; i < count; i++)
            {
                var slot = _slots[i];
                float angle = startAngle + i * angleStep;
                
                // Calculate position with fan curve
                float x = -((count - 1) * XInterval) / 2f + i * XInterval;
                float z = -FanCurveFactor * Mathf.Pow(i - mid, 2) + FanRadius;
                
                Vector3 localPos = new Vector3(x, 0, z);
                Quaternion localRot = Quaternion.Euler(angle, 0, 0);
                
                // Set IMMEDIATELY - no tweening
                slot.SetLocalTransform(localPos, localRot);
            }
        }
        
        private void ApplyGridLayout()
        {
            int count = _slots.Count;
            if (count == 0) return;

            for (int i = 0; i < count; i++)
            {
                _slots[i].SetLocalTransform(GetGridPositionForIndex(i, count), Quaternion.identity);
            }
        }

        /// <summary>
        /// Row x column grid position. Columns are fixed at <see cref="GridColumns"/> (default 3) so a
        /// 3x3 table of 9 cards lays out as expected; rows grow as needed for higher counts. Vertical
        /// centering uses the larger of <see cref="GridRows"/> and the actual row count so the grid
        /// stays centered whether it is under- or over-filled. Cards fill left-to-right, top-to-bottom.
        /// </summary>
        private Vector3 GetGridPositionForIndex(int index, int count)
        {
            int columns = Mathf.Max(1, GridColumns);
            int actualRows = Mathf.CeilToInt(count / (float)columns);
            int rowsForCentering = Mathf.Max(actualRows, Mathf.Max(1, GridRows));

            float xSpacing = GridXSpacing > 0f ? GridXSpacing : XInterval;
            float ySpacing = GridYSpacing > 0f ? GridYSpacing : YInterval;

            int row = index / columns;
            int col = index % columns;

            float x = (col - (columns - 1) / 2f) * xSpacing;
            // Negative so row 0 sits at the top and rows descend downward.
            float y = -(row - (rowsForCentering - 1) / 2f) * ySpacing;

            return new Vector3(x, y, row * ZInterval);
        }
        
        #endregion

        #region Utility
        
        /// <summary>
        /// Get the local position for a specific slot index (without applying)
        /// </summary>
        public Vector3 GetSlotPositionForIndex(int index)
        {
            int count = _slots.Count;
            if (count == 0) return Vector3.zero;

            switch (CurrentLayoutType)
            {
                case LayoutType.Linear:
                    float startX = -((count - 1) * XInterval) / 2f;
                    return new Vector3(startX + index * XInterval, index * YInterval, index * ZInterval);

                case LayoutType.Fan:
                    float angleStep = (count > 1) ? FanAngle / (count - 1) : 0f;
                    float mid = (count - 1) / 2f;
                    float x = -((count - 1) * XInterval) / 2f + index * XInterval;
                    float z = -FanCurveFactor * Mathf.Pow(index - mid, 2) + FanRadius;
                    return new Vector3(x, 0, z);

                case LayoutType.Grid:
                    return GetGridPositionForIndex(index, count);

                case LayoutType.Stacked:
                    return new Vector3(0f, 0f, index * ZInterval);

                default:
                    return Vector3.zero;
            }
        }
        
        /// <summary>
        /// Find which slot index a world position would correspond to
        /// </summary>
        public int GetIndexForPosition(Vector3 worldPos)
        {
            Vector3 localPos = transform.InverseTransformPoint(worldPos);
            
            int bestIndex = 0;
            float bestDistance = float.MaxValue;
            
            for (int i = 0; i < _slots.Count; i++)
            {
                Vector3 slotPos = GetSlotPositionForIndex(i);
                float dist = Vector3.Distance(localPos, slotPos);
                if (dist < bestDistance)
                {
                    bestDistance = dist;
                    bestIndex = i;
                }
            }
            
            return bestIndex;
        }
        
        #endregion

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            // Visualize layout in editor
            Gizmos.color = Color.yellow;
            Gizmos.matrix = transform.localToWorldMatrix;
            
            int previewCount = Mathf.Max(_slots.Count, 5);
            for (int i = 0; i < previewCount; i++)
            {
                Vector3 pos = GetSlotPositionForIndex(i);
                Gizmos.DrawWireCube(pos, Vector3.one * 0.3f);
            }
        }
#endif
    }
}

