# Card MVC Architecture Refactoring Design Document

## Overview

This document outlines the proposed MVC-oriented architecture for refactoring `GemCard` and `CardLayoutRoot` into a cleaner, more maintainable structure with clear separation of concerns.

## Dependency Philosophy

**The DEAL package has ZERO external dependencies.** All core components use pure Unity APIs.

For enhanced visual performance, the **game project** can extend base classes with additional libraries:
- `CardViewTween` - DOTween integration for smoother tweens
- `CardViewFeel` - Feel/MMFeedbacks integration for rich feedback

This keeps the DEAL package lightweight and portable while allowing game-specific polish.

## Core Concepts

### Current Pain Points
1. `GemCard` mixes data, view, and input handling
2. `CardLayoutRoot` manages both layout logic and animation tweening
3. Selection state, drag handling, and ownership are tightly coupled
4. Hard to maintain and extend

### Proposed Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                          CardController                              │
│  - Handles input (drag, click, hover)                                │
│  - Determines ownership transfer / reorder intent                    │
│  - Dispatches commands to Model                                      │
└─────────────────────────────────────────────────────────────────────┘
                                │
                                ▼
┌─────────────────────────────────────────────────────────────────────┐
│                           CardModel                                  │
│  - Card data (CardSO, Traits, Score)                                │
│  - Ownership state (Owner CardHolder)                               │
│  - Selection state (IsSelected, IsPicked)                           │
│  - Slot index within holder                                         │
│  - Events: OnOwnerChanged, OnSelectionChanged, OnSlotChanged        │
└─────────────────────────────────────────────────────────────────────┘
                                │
                                ▼
┌─────────────────────────────────────────────────────────────────────┐
│                     CardSlot (Root/Anchor)                          │
│  - Pure transform placeholder                                        │
│  - Position calculated by layout immediately                         │
│  - No animation - just the "target" position                        │
│  - Managed by CardLayoutManager                                      │
└─────────────────────────────────────────────────────────────────────┘
                                │
                                ▼
┌─────────────────────────────────────────────────────────────────────┐
│                           CardView                                   │
│  - Visual representation of the card                                │
│  - Follows CardSlot with optional tween/easing                      │
│  - Handles selection offset (raised position)                       │
│  - Manages all visual feedback (highlight, hover effects)           │
└─────────────────────────────────────────────────────────────────────┘
```

---

## Component Breakdown

### 1. CardModel (Data Layer)

**Responsibility:** Pure data and state management, no Unity MonoBehaviour dependencies for core logic.

```csharp
public class CardModel
{
    // Core Data
    public CardSO CardData { get; private set; }
    public BaseTile InitialOwner { get; private set; }
    public List<Trait> Traits { get; private set; }
    
    // State
    public CardHolder Owner { get; private set; }
    public int SlotIndex { get; private set; }
    public bool IsSelected { get; private set; }
    public bool IsPicked { get; private set; }
    
    // Events (for View/Controller to subscribe)
    public event Action<CardHolder, CardHolder> OnOwnerChanged;      // old, new
    public event Action<int, int> OnSlotIndexChanged;                // old, new
    public event Action<bool> OnSelectionChanged;
    public event Action OnDataChanged;
    
    // Methods
    public void SetOwner(CardHolder newOwner, int slotIndex);
    public void SetSlotIndex(int newIndex);
    public void SetSelected(bool selected);
    public void UpdateCardData(CardSO newData);
}
```

### 2. CardSlot (Anchor/Root)

**Responsibility:** A lightweight transform placeholder that represents the card's "home" position. Position is set immediately by layout - no animations.

```csharp
public class CardSlot : MonoBehaviour
{
    public int SlotIndex { get; set; }
    public CardModel BoundCard { get; private set; }
    
    // The slot's transform IS the target position
    // Layout manager sets this directly
    
    public void BindCard(CardModel card);
    public void UnbindCard();
    
    // Selection offset is NOT handled here - that's View's job
}
```

### 3. CardView (Visual Layer)

**Responsibility:** Visual representation that follows the slot with smooth transitions.

```csharp
public class CardView : MonoBehaviour
{
    [Header("References")]
    public CardSlot TargetSlot;
    public CardModel Model;
    
    [Header("Follow Settings")]
    public float FollowSpeed = 15f;
    public float SnapThreshold = 0.01f;
    
    [Header("Selection Offset")]
    public Vector3 SelectedOffset = new Vector3(0, 0.5f, 0);
    public float SelectionTransitionSpeed = 10f;
    
    [Header("Drag State")]
    public bool IsDragging { get; private set; }
    private Vector3 _dragOffset;
    
    // Visual components
    private GemCardFeedback _feedback;
    
    private void Update()
    {
        if (IsDragging) return; // Don't follow slot while dragging
        
        Vector3 targetPos = TargetSlot.transform.position;
        
        // Add selection offset if selected
        if (Model.IsSelected)
        {
            targetPos += TargetSlot.transform.TransformDirection(SelectedOffset);
        }
        
        // Smooth follow (or snap if close enough)
        if (Vector3.Distance(transform.position, targetPos) < SnapThreshold)
        {
            transform.position = targetPos;
        }
        else
        {
            transform.position = Vector3.Lerp(transform.position, targetPos, FollowSpeed * Time.deltaTime);
        }
        
        // Rotation follow (similar logic)
        transform.rotation = Quaternion.Slerp(transform.rotation, TargetSlot.transform.rotation, FollowSpeed * Time.deltaTime);
    }
    
    // Called by Controller
    public void StartDrag(Vector3 worldPointerPos)
    {
        IsDragging = true;
        _dragOffset = transform.position - worldPointerPos;
        // Face camera, etc.
    }
    
    public void UpdateDrag(Vector3 worldPointerPos)
    {
        transform.position = worldPointerPos + _dragOffset;
    }
    
    public void EndDrag()
    {
        IsDragging = false;
        // View will naturally smooth-follow back to slot
    }
}
```

### 4. CardController (Input/Logic Layer)

**Responsibility:** Handle user input, determine intent, dispatch commands.

```csharp
public class CardController : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, ...
{
    public CardModel Model;
    public CardView View;
    
    [Header("Settings")]
    public float DragThreshold = 10f;
    public float LongPressDuration = 0.5f;
    
    private bool _isPointerDown;
    private Vector2 _pointerDownScreenPos;
    
    public void OnPointerDown(PointerEventData eventData)
    {
        _isPointerDown = true;
        _pointerDownScreenPos = eventData.position;
        StartCoroutine(CheckLongPress());
    }
    
    public void OnDrag(PointerEventData eventData)
    {
        if (!View.IsDragging)
        {
            float dist = Vector2.Distance(_pointerDownScreenPos, eventData.position);
            if (dist >= DragThreshold)
            {
                StartDrag(eventData);
            }
        }
        else
        {
            UpdateDrag(eventData);
            CheckReorderIntent();
        }
    }
    
    public void OnPointerUp(PointerEventData eventData)
    {
        if (View.IsDragging)
        {
            EndDrag(eventData);
        }
        _isPointerDown = false;
    }
    
    private void StartDrag(PointerEventData eventData)
    {
        Vector3 worldPos = ScreenToWorld(eventData.position);
        View.StartDrag(worldPos);
    }
    
    private void EndDrag(PointerEventData eventData)
    {
        View.EndDrag();
        
        // Determine intent: ownership transfer or just reorder?
        var targetHolder = DetectDropTarget(eventData);
        
        if (targetHolder != null && targetHolder != Model.Owner)
        {
            // Ownership transfer - Model updates immediately
            RequestOwnershipTransfer(targetHolder);
        }
        else
        {
            // Reorder within same holder - already handled during drag
            FinalizeReorder();
        }
        
        // View will smooth-follow back to (potentially new) slot
    }
    
    private void CheckReorderIntent()
    {
        // Compare card position to sibling slots
        // If order should change, update Model.SlotIndex immediately
        // CardLayoutManager will reposition slots immediately
        // View continues following its slot (which may have moved)
    }
    
    private CardHolder DetectDropTarget(PointerEventData eventData)
    {
        // Raycast or overlap check to find valid drop targets
        // Return null if should stay in current holder
    }
}
```

### 5. CardLayoutManager (replaces CardLayoutRoot)

**Responsibility:** Manage slot positions within a CardHolder. Positions slots immediately when cards change.

```csharp
public class CardLayoutManager : MonoBehaviour
{
    public CardHolder Owner;
    public List<CardSlot> Slots = new List<CardSlot>();
    
    [Header("Layout Settings")]
    public float XInterval = 2.0f;
    public bool UseFanLayout = false;
    public float FanRadius = 5f;
    public float FanAngle = 60f;
    
    // Called when cards are added/removed/reordered
    public void RefreshLayout()
    {
        // Immediately reposition all slots - NO TWEENING
        if (UseFanLayout)
        {
            ApplyFanLayout();
        }
        else
        {
            ApplyLinearLayout();
        }
    }
    
    private void ApplyLinearLayout()
    {
        int count = Slots.Count;
        float startX = -((count - 1) * XInterval) / 2f;
        
        for (int i = 0; i < count; i++)
        {
            var slot = Slots[i];
            Vector3 localPos = new Vector3(startX + i * XInterval, 0, i * 0.1f);
            slot.transform.localPosition = localPos; // IMMEDIATE
            slot.SlotIndex = i;
        }
    }
    
    private void ApplyFanLayout()
    {
        // Similar fan calculation, but applied immediately to slots
    }
    
    // Called during drag to reorder
    public void ReorderSlot(CardSlot slot, int newIndex)
    {
        int oldIndex = Slots.IndexOf(slot);
        if (oldIndex == newIndex) return;
        
        Slots.RemoveAt(oldIndex);
        Slots.Insert(newIndex, slot);
        
        RefreshLayout(); // Immediately reposition all slots
    }
}
```

---

## Key Design Principles

### 1. Immediate Slot Updates, Smooth View Following
- **Slots** (roots) update their positions **immediately** when:
  - Cards are added/removed
  - Cards are reordered
  - Ownership changes
- **Views** smoothly follow their slot positions with configurable easing
- This creates responsive feedback while maintaining visual polish

### 2. Separation of Concerns
- **Model**: Pure data and state, can be unit tested
- **Slot**: Pure position placeholder, no logic
- **View**: Visual representation and following behavior
- **Controller**: Input handling and intent detection
- **LayoutManager**: Layout calculations only

### 3. Event-Driven Updates
```csharp
// When ownership changes:
Model.OnOwnerChanged += (oldOwner, newOwner) => {
    // 1. Old holder's LayoutManager removes slot (immediate)
    // 2. New holder's LayoutManager adds slot (immediate)
    // 3. View smoothly follows to new slot position
};

// When selection changes:
Model.OnSelectionChanged += (isSelected) => {
    // View applies selection offset smoothly
    // Slot position doesn't change
};
```

### 4. Drag Flow
```
User starts drag
    ↓
Controller detects drag threshold exceeded
    ↓
View.StartDrag() - View stops following slot, follows pointer
    ↓
During drag: Controller.CheckReorderIntent()
    ↓
If reorder needed: Model.SetSlotIndex(newIndex) - IMMEDIATE
    ↓
LayoutManager.RefreshLayout() - Slots reposition IMMEDIATELY
    ↓
Other Views follow their (moved) slots smoothly
    ↓
User releases
    ↓
Controller.EndDrag() - Check for ownership transfer
    ↓
If transfer: Model.SetOwner(newHolder) - IMMEDIATE slot change
    ↓
View.EndDrag() - View starts following (new) slot smoothly
```

---

## Migration Strategy

### Phase 1: ✅ COMPLETED - Core Components Created
1. ✅ `CardModel` class - Pure data container with events
2. ✅ `CardSlot` MonoBehaviour - Lightweight position anchor
3. ✅ `CardView` base class - Pure Unity implementation
4. ✅ `CardController` - Input handling
5. ✅ `CardLayoutManager` - Immediate slot positioning

### Phase 2: ✅ COMPLETED - BaseCard Integration
`BaseCard` now internally uses `CardModel`:
- All existing properties (`CardSO`, `Owner`, `IsPicked`, `Traits`) backed by `CardModel`
- New model event hooks: `OnModelSelectionChanged`, `OnModelOwnerChanged`, `OnModelDataChanged`
- `GemCard` continues to inherit `BaseCard` without breaking changes
- Optional `Slot` property for MVC layout systems

### Phase 3: GemCard Enhancement (Optional)
To use the new MVC architecture in `GemCard`:
1. Override model event methods to sync visual state
2. Optionally add `CardView` component for smooth following
3. Connect to `CardLayoutManager` instead of `CardLayoutRoot`

### Phase 4: CardLayoutRoot Migration (Optional)
If you want to migrate `CardLayoutRoot` to the new system:
1. Replace with `CardLayoutManager` for slot management
2. Have `GemCard` use `CardView` for smooth following
3. Remove tweening from layout code (let `CardView` handle it)

---

## File Structure Proposal

```
# DEAL Package (no external dependencies)
Assets/DEAL/Core/Runtime/Component/Card/
├── Model/
│   └── CardModel.cs
├── View/
│   ├── CardView.cs          # Pure Unity implementation
│   └── CardSlot.cs
├── Controller/
│   └── CardController.cs
├── Layout/
│   ├── CardLayoutManager.cs
│   ├── ICardLayout.cs
│   ├── LinearCardLayout.cs
│   └── FanCardLayout.cs
└── Legacy/
    ├── BaseCard.cs (keep for compatibility during migration)
    └── ...

# Game Project (optional enhanced implementations)
Assets/AuraBattle/Scripts/Ingame/
├── CardViewTween.cs         # DOTween-enhanced CardView
├── CardViewFeel.cs          # Feel/MMFeedbacks-enhanced CardView
└── GemCardView.cs           # Game-specific visuals (extends CardViewTween or CardViewFeel)
```

---

## Benefits

1. **Clear Separation**: Each component has a single responsibility
2. **Testability**: Model can be unit tested without Unity
3. **Flexibility**: Easy to swap layouts, add new input methods
4. **Performance**: Immediate slot updates prevent animation conflicts
5. **Maintainability**: Smaller, focused classes are easier to modify
6. **Visual Polish**: Views provide smooth following without blocking logic
7. **Zero Dependencies**: DEAL package uses only Unity APIs
8. **Extensible**: Game projects can add DOTween/Feel/etc. via subclasses

---

## Extension Pattern for Enhanced Visuals

The base `CardView` uses pure Unity (Lerp/Slerp). For enhanced animations, extend it in your game project:

### DOTween Extension (CardViewTween.cs)
```csharp
public class CardViewTween : CardView
{
    public Ease positionEase = Ease.OutQuad;
    private Tweener _positionTweener;
    
    public override void EndDrag()
    {
        _isDragging = false;
        _positionTweener = transform.DOMove(GetTargetPosition(), transitionDuration)
            .SetEase(positionEase);
    }
}
```

### Feel Extension (CardViewFeel.cs)
```csharp
public class CardViewFeel : CardView
{
    public MMF_Player selectFeedback;
    public MMF_Player dragEndFeedback;
    
    protected override void OnSelectionVisualChanged(bool isSelected)
    {
        base.OnSelectionVisualChanged(isSelected);
        if (isSelected) selectFeedback?.PlayFeedbacks();
    }
}
```

### Combining Both (GemCardView.cs)
```csharp
// For maximum polish, combine DOTween + Feel in your game-specific view
public class GemCardView : CardViewTween  // or CardViewFeel
{
    public MMF_Player highlightFeedback;
    // ... game-specific visual logic
}
```

---

## Implementation Notes

### Selection Offset Handling
- Selection offset is purely visual (View responsibility)
- Slot position never includes selection offset
- When Model.IsSelected changes, View smoothly adjusts its offset
- This prevents layout recalculation when selecting/deselecting

### Network Synchronization
- Only Model state needs to sync (Owner, SlotIndex, IsSelected)
- View states (current position during animation) don't sync
- Each client's View follows their local slot independently

### Performance Considerations
- Pool CardSlots instead of creating/destroying
- Use DOTween for smooth following in View (optional)
- Layout calculations are simple math - no need for coroutines

