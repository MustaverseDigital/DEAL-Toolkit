# Status (Buff/Debuff) System — Design Document

## Problem Statement

The current `ModifierTrait` → `ModifierEffect` system is **immediate and stateless**: effects fire once during a single FSM action and have no memory across rounds. This limits card design to simple, one-shot bonuses like "ATK +50 if Flush".

To create compelling card effects (similar to Balatro's Joker system), we need **persistent, stateful effects** that can:

1. **Span multiple rounds** — "Set ATK to 0, but next round ATK +1000"
2. **Scale with usage** — "MULT +5, each play increases this by +5"
3. **Track battle-wide statistics** — "ATK +X (X = 10 × flush count this battle)"
4. **Combine costs with delayed rewards** — "Randomly discard a card, next round MULT +30"
5. **Have durations and expiration** — "For 3 rounds, MULT ×2"

---

## Design Goals

| Goal | Description |
|------|-------------|
| **Persistent** | Survives across rounds within a battle |
| **Stateful** | Tracks counters, stacks, remaining duration, custom data |
| **Hookable** | Triggers at well-defined lifecycle points |
| **Composable** | Multiple statuses coexist and resolve in order |
| **Data-Driven** | New statuses created as ScriptableObjects without code changes |
| **Framework-Level** | Core types live in DEAL; game extensions in AuraBattle |
| **Visible** | Players see active statuses with clear UI indicators |

---

## Architecture Overview

```
┌─────────────────────────────────────────────────────────────────┐
│                        DEAL Framework                           │
│                                                                 │
│  StatusSO                StatusInstance          StatusManager   │
│  (ScriptableObject)      (Runtime Data)          (MonoBehaviour) │
│  ┌──────────────┐        ┌──────────────┐        ┌────────────┐ │
│  │ duration      │───────▶│ effect (ref) │        │ statuses[] │ │
│  │ stackable     │        │ source card  │        │ counters{} │ │
│  │ maxStacks     │        │ owner holder │        │            │ │
│  │ triggerPhase  │        │ remaining    │        │ AddStatus()│ │
│  │ priority      │        │ stacks       │        │ TickAll()  │ │
│  │ conditions[]  │        │ customData{} │        │ Trigger()  │ │
│  │               │        └──────────────┘        │ Remove()   │ │
│  │ ShouldTrig()  │                                └────────────┘ │
│  │ OnApply()     │                                               │
│  │ OnTick()      │        StatusTriggerCondition (abstract SO)   │
│  │ OnExpire()    │        ┌──────────────┐                       │
│  │ OnStack()     │◀───────│ Evaluate(ctx)│                       │
│  └──────────────┘        └──────┬───────┘                       │
│                                 ├─ CounterCondition              │
│                                 ├─ HandRankCondition             │
│                                 └─ SuitFlushCondition            │
│                                                                 │
│                          BattleCounter                          │
│                          ┌──────────────┐                       │
│                          │ counters{}   │                       │
│  StatusTriggerPhase      │ Increment()  │                       │
│  (enum)                  │ Get()        │                       │
│  ┌──────────────┐        │ Reset()      │                       │
│  │ OnRoundStart │        └──────────────┘                       │
│  │ OnRoundEnd   │                                               │
│  │ OnBeforeScore│        ProcessStatusAction (FSM Action)       │
│  │ OnAfterScore │        ┌──────────────┐                       │
│  │ OnCardPlayed │        │ triggerPhase  │                       │
│  │ OnHandEval   │        │ Execute(fsm) │                       │
│  │ OnDiscard    │        └──────────────┘                       │
│  │ Passive      │                                               │
│  └──────────────┘        IncrementCounterAction (FSM Action)    │
│                          ┌──────────────┐                       │
│                          │ counterKey   │                       │
│                          │ Execute(fsm) │                       │
│                          └──────────────┘                       │
└─────────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────────┐
│                     AuraBattle Game Layer                        │
│                                                                 │
│  Concrete StatusSO subclasses:                            │
│  ┌────────────────────────────────────────────┐                 │
│  │ ModifyScoreStatus                    │                 │
│  │   - scoreKey, operation, baseValue         │                 │
│  │   - scalingPerStack, scalingSource         │                 │
│  │                                            │                 │
│  │ ForceDiscardStatus                   │                 │
│  │   - discardCount, random/choice            │                 │
│  │                                            │                 │
│  │ DelayedBonusStatus                   │                 │
│  │   - delayRounds, bonusScoreKey, bonusValue │                 │
│  │                                            │                 │
│  │ CounterScaledScoreStatus             │                 │
│  │   - counterKey, multiplierPerCount         │                 │
│  │   - targetScoreKey                         │                 │
│  └────────────────────────────────────────────┘                 │
│                                                                 │
│  StatusSO assets in Resources/DataSO/StatusSO/            │
└─────────────────────────────────────────────────────────────────┘
```

---

## Core Types (DEAL Framework)

### `StatusTriggerPhase` (Enum)

```csharp
public enum StatusTriggerPhase
{
    OnRoundStart,      // Beginning of a new round
    OnRoundEnd,        // End of current round
    OnBeforeScore,     // Before ATK × MULT calculation
    OnAfterScore,      // After scoring (post-damage)
    OnCardPlayed,      // When a card is played/submitted
    OnHandEvaluated,   // After poker hand pattern is determined
    OnDiscard,         // When card(s) are discarded
    Passive,           // Always active, checked during scoring
}
```

### `StatusSO` (Abstract ScriptableObject)

The **definition** of a persistent, lifecycle-driven status — immutable data. Distinct from `ModifierEffect` which is instant and fire-and-forget.

```csharp
public abstract class StatusSO : ScriptableObject
{
    [Header("Duration")]
    int duration;            // Rounds the status is alive. -1 = permanent.

    [Header("Stacking")]
    bool stackable;
    int maxStacks;           // 0 = unlimited

    [Header("Trigger")]
    StatusTriggerPhase triggerPhase;
    int priority;            // Lower = earlier execution (for ordering)

    [Header("Conditions")]
    StatusTriggerCondition[] triggerConditions;  // All must pass for OnTrigger to fire
    int initialDelayRounds;  // Skip the first N rounds before firing (for "next round" effects)

    [Header("Display")]
    string displayName;      // Localized name
    Sprite icon;
    Color tintColor;
    bool showOnUI;           // Whether to display in status bar

    // --- Condition Check ---
    bool ShouldTrigger(StatusContext ctx);  // Returns true if all conditions pass

    // --- Lifecycle Methods (override in subclasses) ---

    virtual void OnApply(StatusContext ctx, List<GameCommand> commands) { }
    virtual void OnTrigger(StatusContext ctx, List<GameCommand> commands) { }  // Only called if ShouldTrigger passes
    virtual void OnTick(StatusContext ctx) { }
    virtual void OnExpire(StatusContext ctx, List<GameCommand> commands) { }
    virtual void OnStack(StatusContext ctx, int addedStacks) { }
}
```

### `StatusContext` (Struct/Class)

Runtime context passed to every lifecycle method.

```csharp
public class StatusContext
{
    StatusInstance instance;        // The runtime instance
    StatusManager manager;         // Access to add/remove other statuses
    BattleCounter battleCounter;   // Battle-wide counters
    CardHolder owner;              // Who has this status
    BaseCard sourceCard;           // Card that created this status
    DealFSM fsm;                  // Access to FSM for properties

    // Convenience accessors
    int Stacks => instance.CurrentStacks;
    int RemainingDuration => instance.RemainingDuration;
    Dictionary<string, object> Data => instance.CustomData;
}
```

### `StatusInstance` (Runtime Class)

A **live instance** of a status on a specific target. Created when a StatusSO is applied.

```csharp
public class StatusInstance
{
    StatusSO Effect;
    BaseCard SourceCard;
    CardHolder Owner;
    int RemainingDuration;     // Decremented each round
    int CurrentStacks;
    Dictionary<string, object> CustomData;  // For scaling values, accumulated data, etc.

    // Called by StatusManager at round boundaries
    bool Tick();              // Returns true if expired (remaining == 0)
}
```

### `StatusManager` (MonoBehaviour)

Central manager for all active statuses in a battle. One per battle instance.

```csharp
public class StatusManager : MonoBehaviour
{
    List<StatusInstance> activeStatuses;
    BattleCounter battleCounter;

    // Core API
    StatusInstance AddStatus(StatusSO effect, BaseCard source, CardHolder target, int stacks = 1);
    void RemoveStatus(StatusInstance instance);
    void RemoveAllStatuses(CardHolder owner);
    void RemoveStatusesByEffect(StatusSO effect, CardHolder owner);

    // Lifecycle
    void TriggerStatuses(StatusTriggerPhase phase);  // Called by FSM actions
    void TickAll();                                    // Called at round boundaries

    // Queries
    List<StatusInstance> GetStatuses(CardHolder owner);
    List<StatusInstance> GetStatuses(StatusTriggerPhase phase);
    bool HasStatus(CardHolder owner, StatusSO effect);
    int GetStacks(CardHolder owner, StatusSO effect);
}
```

### `BattleCounter` (Plain Class)

Tracks battle-wide statistics that status effects can read.

```csharp
public class BattleCounter
{
    Dictionary<string, int> counters;

    void Increment(string key, int amount = 1);
    int Get(string key);
    void Set(string key, int value);
    void Reset(string key);
    void ResetAll();
}
```

### `StatusTriggerCondition` (Abstract ScriptableObject)

Conditions that gate when a status's `OnTrigger` fires. Assigned to `StatusSO.triggerConditions` — all must pass. Empty array = always triggers.

```csharp
public abstract class StatusTriggerCondition : ScriptableObject
{
    public abstract bool Evaluate(StatusContext ctx);
}
```

#### Built-in Conditions

| Condition | Fields | Example |
|-----------|--------|---------|
| `CounterCondition` | `counterKey`, `comparison` (enum), `threshold` | "Only trigger if `flush_count >= 1`" |
| `HandRankCondition` | `requiredRank`, `invert` | "Only trigger on Flush rounds" |

**`ComparisonOp` enum:** `Equal`, `NotEqual`, `GreaterThan`, `GreaterThanOrEqual`, `LessThan`, `LessThanOrEqual`

#### Designer Workflow

1. Create a condition asset: **Create → DealToolkit → Status → Condition → Hand Rank**
2. Set `requiredRank = Flush`
3. Drag it into a `StatusSO`'s **Trigger Conditions** array in the Inspector
4. That status now only fires on rounds where a Flush was played

### FSM Integration Actions

#### `ProcessStatusAction` (ScriptableAction)
Placed in FSM states to trigger statuses at the right lifecycle point.

```csharp
[CreateAssetMenu(menuName = "DealToolkit/FSM/Action/ProcessStatus")]
public class ProcessStatusAction : ScriptableAction
{
    StatusTriggerPhase triggerPhase;

    void Execute(DealFSM smc) {
        StatusManager.Instance.TriggerStatuses(triggerPhase);
    }
}
```

#### `IncrementCounterAction` (ScriptableAction)
Increments a battle counter (e.g., placed after hand evaluation to count flush occurrences).

```csharp
[CreateAssetMenu(menuName = "DealToolkit/FSM/Action/IncrementCounter")]
public class IncrementCounterAction : ScriptableAction
{
    string counterKey;           // e.g., "flush_count"
    string conditionProperty;    // e.g., "myRankCategory"
    string conditionValue;       // e.g., "Flush"

    void Execute(DealFSM smc) {
        // Only increment if condition matches
        if (conditionProperty matches conditionValue)
            StatusManager.Instance.BattleCounter.Increment(counterKey);
    }
}
```

#### `ApplyStatusFromCardAction` (ScriptableAction)
New ModifierEffect subclass that applies a StatusSO instead of an immediate score change.

---

## New ModifierEffect: `ApplyStatusEffect`

Bridges the existing `ModifierTrait` system with the new Status system. A card's ModifierTrait can now apply a persistent status instead of (or in addition to) an immediate effect.

```csharp
[CreateAssetMenu(menuName = "DealToolkit/Modifier/Effect/Apply Status")]
public class ApplyStatusEffect : ModifierEffect
{
    StatusSO statusEffect;
    int initialStacks = 1;

    protected override void ApplyOnHolder(BaseCard source, CardHolder holder) {
        StatusManager.Instance.AddStatus(statusEffect, source, holder, initialStacks);
    }
}
```

---

## Example Card Implementations

### 1. "Set ATK to 0, but next round ATK +1000"

**Card ModifierTrait**: ApplyOnEndOfTurn, effect = `ApplyStatusEffect`

**StatusSO**: `ZeroATKDelayedBonus`
- triggerPhase: `OnBeforeScore`
- duration: 2 (this round + next round)
- OnApply: Set ATK to 0 (immediate), store "pendingBonus = 1000" in CustomData
- OnTrigger (round 2): Add 1000 to ATK, or handled via duration tracking
- Implementation detail: OnTick checks `if (RemainingDuration == 1) apply +1000 to ATK`

### 2. "MULT +5, every time this card is played the effect increases by 5"

**Card ModifierTrait**: ApplyOnEndOfTurn, effect = `ApplyStatusEffect`

**StatusSO**: `ScalingMultBonus`
- triggerPhase: `OnBeforeScore`
- duration: -1 (permanent for the battle)
- stackable: true, maxStacks: 0 (unlimited)
- OnApply: Set CustomData["baseValue"] = 5
- OnTrigger: MULT += 5 × CurrentStacks
- OnStack: (auto-handled — stacks increment each time card is played)

### 3. "ATK +X (X = 10 × flush count this battle)"

**Card ModifierTrait**: ApplyOnEndOfTurn, effect = `ApplyStatusEffect` (or direct ModifierEffect)

**StatusSO**: `CounterScaledATK`
- triggerPhase: `OnBeforeScore`
- duration: 0 (instant — apply and remove each time card is in hand)
- OnTrigger: ATK += 10 × BattleCounter.Get("flush_count")
- Requires: `IncrementCounterAction` in FSM after hand evaluation when pattern is Flush

### 4. "Randomly discard a card, next round MULT +30"

**Card ModifierTrait**: ApplyOnEndOfTurn, effects = [`ForceDiscardEffect`, `ApplyStatusEffect`]

**ForceDiscardEffect** (new ModifierEffect):
- Picks random card from hand, transfers to discard pile

**StatusSO**: `DelayedMultBonus`
- triggerPhase: `OnBeforeScore`
- duration: 1 (fires next round only)
- OnTrigger: MULT += 30

---

## Integration with Existing Systems

### Where Status Hooks Fire (FSM State Flow)

```
Round Start
  ├─ ProcessStatusAction(OnRoundStart)     ← NEW
  ├─ DrawPreAction / DrawPostAction
  ├─ [Player selects cards]
  ├─ EvalCurrentDeck_Action (hand evaluation)
  ├─ IncrementCounterAction (conditional)  ← NEW
  ├─ SetBaseHandValueAction
  ├─ ProcessStatusAction(OnBeforeScore)    ← NEW
  ├─ TriggerHandModifierAction (existing modifiers)
  ├─ ProcessStatusAction(OnAfterScore)     ← NEW
  ├─ [Damage calculation & display]
  ├─ ProcessStatusAction(OnRoundEnd)       ← NEW
  └─ TickStatusAction                      ← NEW (decrements durations, removes expired)
```

### Relationship to Existing `ModifierTrait`

The Status system **does not replace** `ModifierTrait` — it **extends** it:

| Feature | ModifierTrait (Existing) | Status System (New) |
|---------|--------------------------|---------------------|
| Persistence | None (instant) | Across rounds |
| State | Stateless | Counters, stacks, custom data |
| Trigger | ApplyOnClick / EndOfTurn / BeforeEndOfTurn | 8+ lifecycle phases |
| Scaling | Fixed values | Dynamic (counter-based, stack-based) |
| Entry Point | `ModifierEffect.Apply()` | New `ApplyStatusEffect` bridges them |

### Trait System Tidy-Up (Prerequisite)

Before implementing statuses, consider:
1. **Rename `ModifierType` values** to be more descriptive (e.g., `ApplyOnEndOfTurn` → `OnScoring`)
2. **Add a `StatusTrait`** as a new Trait subclass (parallel to ModifierTrait) for cards that inherently carry statuses
3. **Ensure ModifierTrait can compose** with the new `ApplyStatusEffect` seamlessly

---

## File Structure

```
Assets/DEAL/Core/Runtime/
├── Status/
│   ├── StatusSO.cs                       (abstract base — persistent, lifecycle-driven)
│   ├── StatusInstance.cs                  (runtime instance)
│   ├── StatusManager.cs                   (central manager)
│   ├── StatusContext.cs                   (context passed to lifecycle methods)
│   ├── StatusTriggerPhase.cs              (enums: StatusTriggerPhase, StatusPersistenceMode)
│   ├── BattleCounter.cs                   (battle-wide counters)
│   ├── Conditions/                        (trigger conditions — gate when OnTrigger fires)
│   │   ├── StatusTriggerCondition.cs      (abstract base)
│   │   ├── ComparisonOp.cs                (enum: Equal, >, >=, <, <=, !=)
│   │   ├── CounterCondition.cs            (check BattleCounter value)
│   │   └── HandRankCondition.cs           (check poker hand rank)
│   └── Effects/                           (ModifierEffect bridges)
│       └── ApplyStatusEffect.cs           (ModifierEffect → StatusSO bridge)
├── ScriptableObject/FSM/Action/
│   ├── ProcessStatusAction.cs
│   ├── TickStatusAction.cs
│   └── IncrementCounterAction.cs

Assets/AuraBattle/Scripts/
├── Status/
│   ├── ModifyScoreStatus.cs               (ATK/MULT modification with scaling)
│   ├── ForceDiscardStatus.cs              (random/targeted discard)
│   ├── DelayedBonusStatus.cs              (delayed score bonus)
│   └── CounterScaledScoreStatus.cs        (counter-based scaling)
├── Resources/DataSO/
│   └── StatusSO/                          (ScriptableObject assets)
```

### Naming Convention

| System | Base Class | Semantics |
|--------|-----------|-----------|
| **Status** | `StatusSO` | Persistent, lifecycle-driven (OnApply/OnTrigger/OnTick/OnExpire) |
| **Modifier** | `ModifierEffect` | Instant, fire-and-forget |
| **Bridge** | `ApplyStatusEffect` (a `ModifierEffect`) | Instant effect that applies a persistent `StatusSO` |

---

## UI Considerations

- **Status Bar**: Display active statuses as icons near the player's hand area
- **Tooltip**: Long-press/hover on status icon shows description, remaining duration, stacks
- **Visual Feedback**: Flash/pulse status icon when it triggers; fade out on expiry
- **Stack Counter**: Badge number on status icon showing current stacks
- Integration with existing `the game-layer ViewManager` event system

---

## Open Questions

1. **Should statuses live on CardHolder or on individual cards?** → Proposed: on CardHolder (player-level), but some effects could target specific cards
2. **Network sync**: StatusManager state needs to sync for multiplayer — use `NetworkEventSystem` broadcast pattern?
3. **Serialization**: Should active statuses be saved/restored if game is interrupted?
4. **Ordering**: When multiple statuses have the same triggerPhase, use priority field — but should there be dependency relationships?
5. **StatusTrait vs ApplyStatusEffect**: Should cards define statuses as a new Trait type, or always go through the existing ModifierTrait → ApplyStatusEffect bridge?

---

## Duration & Delay Semantics (Updated 2026-04-13)

After the first wave of testing, the duration system was unified to a consistent two-field pattern. Use both `duration` and `initialDelayRounds` together.

### Rules

| Field | Meaning |
|---|---|
| `duration` | Number of rounds the status is alive. `-1` = permanent. |
| `initialDelayRounds` | Number of rounds to skip before the first trigger fires. `0` = fires on the apply round. |

### Common patterns

| Effect type | `duration` | `initialDelayRounds` | Notes |
|---|---|---|---|
| Instant same-round | `1` | `0` | Apply → fire at `OnBeforeScore` → removed |
| Delayed next-round only | `2` | `1` | Apply → skip → fire next round → removed |
| Multi-round DoT/buff | `N` | `0` | Fires every round for N rounds |
| Delayed multi-round | `N+M` | `M` | Skips M rounds, then fires for N rounds |
| Permanent passive | `-1` | `0` | Always alive, never removed |

### Removal timing

`StatusManager.TriggerStatuses` removes a status **immediately** after a successful trigger when `0 <= RemainingDuration <= 1`. This prevents the "lingering at duration 0 for an extra round" bug. Permanent statuses (`-1`) are exempt.

`StatusManager.TickAll` (run at Clean state exit) still handles statuses that didn't trigger this round (e.g., `ShouldTrigger` returned false because conditions failed) — their duration decrements, and they're removed when it hits 0.

### `DelayedBonusStatus`

Fires in `OnTrigger` (not `OnExpire`) so the bonus applies during the next round's `OnBeforeScore`, after `SetHandBaseScoreAction` has reset score properties. Pair with `duration=2` + `initialDelayRounds=1`.

---

## UI integration

### `StatusSO` display fields

- `displayName` — short label shown on the buff icon and tooltip header.
- `icon` — sprite rendered in the buff bar.
- `tintColor` — modulates the icon image.
- `showOnUI` — filter; the buff bar skips statuses with `showOnUI=false`.
- `description` — `LocalizedString` body shown in the tooltip when the icon is hovered (desktop) or tapped (mobile). Keys live in `Assets/Resources/Localization/client_strings.csv`.

### `StatusManager` events

`StatusManager` exposes C# events so UI can react without polling:

| Event | Fires when |
|-------|-----------|
| `OnStatusApplied(StatusInstance)` | A new instance is added. |
| `OnStatusRemoved(StatusInstance)` | An instance is removed (expired or manual). |
| `OnStatusStacked(StatusInstance, int)` | Stacks added to an existing instance. |
| `OnStatusRefreshed(StatusInstance)` | Non-stackable re-apply — duration refreshed. |
| `OnStatusTicked(StatusInstance)` | Fired once per status per `TickAll` pass, after the duration decrement. |

`BuffBarView` (game layer) subscribes to these and drives a pool of `BuffIconView` instances.

---

## Per-tick gating pattern

Every `StatusSO` automatically supports per-tick gating through `triggerConditions[]` — `StatusManager.TriggerStatuses` runs `ShouldTrigger(ctx)` before dispatching `OnTrigger`. Prefer this over conditional mutations inside `OnApply` / `OnStack` / `OnExpire` — those hooks don't see tick-level context.

Canonical example is `DamageReductionStatus` (AuraBattle): the status exposes a `GetReductionContribution(ctx)` method that internally calls `ShouldTrigger` and returns `reductionPerStack × stacks` only when the gate passes. The damage-application FSM action iterates `StatusManager.ActiveStatuses`, sums gated contributions from all active `DamageReductionStatus` instances on the target, and clamps to a cap — no CustomProperty mirroring required.

**Trigger-phase gotcha for passive-read statuses.** `StatusManager.TriggerStatuses` eagerly removes a status when `ShouldTrigger` returns true and `RemainingDuration ≤ 1`. If your status is read *outside* the `OnTrigger` pipeline (like `DamageReductionStatus` queried at damage time) you must NOT set `triggerPhase` to one that fires during the same round — it will self-destruct before the consumer reads it. Use `triggerPhase=Passive` (never dispatched by `ProcessStatusAction`) so `TickAll` alone handles expiry at round end.

Use the same pattern when a status effect needs to be "conditionally on" each round: expose a query method, keep `triggerConditions` authoritative, and let the consumer iterate.

### Example: suit-specific flush gate

`CombineEvalScoreAction` writes `myFlushSuit` (a string like `"Spade"` / `"Heart"` / `""`) every scoring round. `SuitFlushCondition` reads it and matches against a configured suit. Attach it to `triggerConditions` on any StatusSO to scope the effect to rounds where a specific suit-flush was scored.
