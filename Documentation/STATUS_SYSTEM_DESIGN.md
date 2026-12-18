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
| **Framework-Level** | Core types live in DEAL; each game writes its own concrete statuses |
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
│                                 ├─ BattleCounterStatusCondition              │
│                                 ├─ SuitMatchStatusCondition      │
│                                 └─ NumberMatchStatusCondition    │
│                                                                 │
│                          BattleCounter                          │
│                          ┌──────────────┐                       │
│                          │ counters{}   │                       │
│  StatusPhases (strings)  │ Increment()  │                       │
│  (open preset)           │ Get()        │                       │
│  ┌──────────────┐        │ Reset()      │                       │
│  │ OnRoundStart │        └──────────────┘                       │
│  │ OnRoundEnd   │                                               │
│  │ OnBeforeScore│        TriggerStatusesAction (FSM Action)       │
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
│        A game's own layer (examples, not part of DEAL)           │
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
│  StatusSO assets in the game's own folders                 │
└─────────────────────────────────────────────────────────────────┘
```

---

## Core Types (DEAL Framework)

### `StatusPhases` (string keys)

A phase is a string, so a game can fire and listen to phases of its own. `StatusPhases` holds the
built-in ones:

```csharp
public static class StatusPhases
{
    public const string OnRoundStart = "OnRoundStart";       // beginning of a round
    public const string OnCardPlayed = "OnCardPlayed";       // a card moved to the play area
    public const string OnHandEvaluated = "OnHandEvaluated"; // the hand pattern is known
    public const string OnBeforeScore = "OnBeforeScore";     // before the score is worked out
    public const string OnAfterScore = "OnAfterScore";       // after the score is dealt
    public const string OnPlayerTurnEnd = "OnPlayerTurnEnd"; // the player's turn is over
    public const string OnEnemyTurnEnd = "OnEnemyTurnEnd";   // the other side's turn is over
    public const string OnDiscard = "OnDiscard";             // cards were discarded
    public const string OnRoundEnd = "OnRoundEnd";           // end of the round
    public const string Passive = "Passive";                 // read during scoring, never fired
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
    string triggerPhase;   // a StatusPhases key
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
    void TriggerStatuses(string phase);  // Called by FSM actions
    void TickAll();                                    // Called at round boundaries

    // Queries
    List<StatusInstance> GetStatuses(CardHolder owner);
    List<StatusInstance> GetStatuses(ICombatant owner);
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
| `BattleCounterStatusCondition` | `counterKey`, `comparison` (enum), `threshold` | "Only trigger if `flush_count >= 1`" |
| `SuitMatchStatusCondition` | `requiredSuit`, `minStack`, `comparison` | "Only trigger when five cards share a suit" |

**`ComparisonOp` enum:** `Equal`, `NotEqual`, `GreaterThan`, `GreaterThanOrEqual`, `LessThan`, `LessThanOrEqual`

#### Designer Workflow

1. Create a condition asset: **Create → DEAL → Status → Condition → Suit Match**
2. Set `minStack = 5` (leave `requiredSuit` at None for any suit)
3. Drag it into a `StatusSO`'s **Trigger Conditions** array in the Inspector
4. That status now only fires on rounds where five cards of one suit were played

### FSM Integration Actions

#### `TriggerStatusesAction` (ScriptableAction)
Placed in FSM states to trigger statuses at the right lifecycle point.

```csharp
[CreateAssetMenu(menuName = "DEAL/FSM/Action/Status/Trigger Statuses")]
public class TriggerStatusesAction : ScriptableAction
{
    string triggerPhase = StatusPhases.OnBeforeScore;

    void Execute(DealFSM smc) {
        StatusManager.Instance.TriggerStatuses(triggerPhase);
    }
}
```

#### `IncrementCounterAction` (ScriptableAction)
Increments a battle counter (e.g., placed after hand evaluation to count flush occurrences).

```csharp
[CreateAssetMenu(menuName = "DEAL/FSM/Action/Status/Increment Counter")]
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

---

## New ModifierEffect: `ApplyStatusEffect`

Bridges the existing `ModifierTrait` system with the new Status system. A card's ModifierTrait can now apply a persistent status instead of (or in addition to) an immediate effect.

```csharp
[CreateAssetMenu(menuName = "DEAL/Modifier/Effect/Apply Status")]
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

The statuses in these examples are subclasses of `StatusSO` a game writes itself; DEAL ships the base
class, the manager and the flow blocks, not these.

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

**ForceDiscardEffect** (the game's own ModifierEffect):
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
  ├─ TriggerStatusesAction(OnRoundStart)     ← NEW
  ├─ DealPreAction / DealPostAction
  ├─ [Player selects cards]
  ├─ CombineEvalScoreAction (hand evaluation)
  ├─ IncrementCounterAction (conditional)  ← NEW
  ├─ (the game's own step that sets the base score)
  ├─ TriggerStatusesAction(OnBeforeScore)    ← NEW
  ├─ TriggerHandModifierAction (existing modifiers)
  ├─ TriggerStatusesAction(OnAfterScore)     ← NEW
  ├─ [Damage calculation & display]
  ├─ TriggerStatusesAction(OnRoundEnd)       ← NEW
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

---

## File Structure

```
Core/Runtime/
├── Status/
│   ├── StatusSO.cs                       (abstract base — persistent, lifecycle-driven)
│   ├── StatusInstance.cs                  (runtime instance)
│   ├── StatusManager.cs                   (central manager)
│   ├── StatusContext.cs                   (context passed to lifecycle methods)
│   ├── StatusTriggerPhase.cs              (StatusPhases string keys, StatusPersistenceMode)
│   ├── BattleCounter.cs                   (battle-wide counters)
│   ├── Conditions/                        (trigger conditions — gate when OnTrigger fires)
│   │   ├── StatusTriggerCondition.cs      (abstract base)
│   │   ├── ComparisonOp.cs                (enum: Equal, >, >=, <, <=, !=)
│   │   ├── BattleCounterStatusCondition.cs            (check BattleCounter value)
│   │   └── SuitMatchStatusCondition.cs    (cards sharing a suit)
│   └── Effects/                           (ModifierEffect bridges)
│       └── ApplyStatusEffect.cs           (ModifierEffect → StatusSO bridge)
├── ScriptableObject/FSM/Action/
│   ├── TriggerStatusesAction.cs
│   ├── TickStatusAction.cs
│   └── IncrementCounterAction.cs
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
- Integration with the game's own view events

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

Durations are counted in **round-end ticks** (`TickStatusAction` on the Clean state's exit, after the enemy has acted). A status is removed when its `RemainingDuration` reaches 0 there — never mid-round. So a timed status that fires for the last time still shows `1` on its icon for the rest of that round, and what the player sees and what is still in effect never disagree. The only exception is the instant form (`duration = 0`), which leaves right after it fires.

**Statuses applied during the enemy's turn** (anything added after the `OnPlayerTurnEnd` trigger has run — enemy intents, in practice) get `StatusInstance.SkipNextTick`: the round-end tick a moment later is consumed without decrementing. Otherwise an enemy's "1 round" debuff would never act and a "2 round" one would act once.

The resulting rules, as the design team states them:

| | Player-applied (during scoring) | Enemy-applied (during the enemy's action) |
|---|---|---|
| Round it appears | Acts this round; icon shows X | No effect this round (the enemy already acted); icon shows X |
| End of that round | Icon → X−1 | Icon stays X (tick skipped) |
| Next round | Acts; icon X−1 → X−2 at round end | Acts; icon X → X−1 at round end |
| Icon disappears | When it reaches 0 at a round end | Same |

**Stacks can follow the hand.** `ApplyStatusEffect.ResolveStacks(source, holder)` is a virtual hook (base: the fixed `initialStacks`); a game layer can override it to apply one stack per scored pattern group so buff cards scale like direct bonus cards. `MaxStacks` still caps the result.

**Replaying the card restarts the clock.** Re-applying an existing instance resets `RemainingDuration` to the SO's `duration` whether it stacked or was already at `maxStacks` (a capped replay fires `OnStatusRefreshed` so the icon updates). Note that instances are keyed by `(effect, source CardSO, owner)`: two *different* card assets applying the same status keep separate instances and clocks by design.

**Card-applied statuses act in the round the card is played.** `ApplyStatusEffect` runs inside the scoring state, before the `OnBeforeScore` / `OnAfterScore` triggers, and applies the status immediately. When `deferToViewQueue` is on, only the *icon* is deferred: the instance is added with `deferUiEvent: true` (`StatusInstance.UiPending`), and the queued `ApplyStatus` view item calls `StatusManager.RevealStatus` to fire `OnStatusApplied` in step with the card's feedback. Deferring the apply itself (the old behaviour) landed after scoring, so the status never acted in its first round.

`StatusManager.ResetAll` (via `ResetStatusAction` on the battle's start state) removes every status through the normal path, so a Win/Lose → RestartGame → Start loop begins clean and buff bars / self-reversing effects follow.

### A delayed bonus (example)

A status that gives a bonus next round should fire in `OnTrigger` (not `OnExpire`), so the bonus applies during the next round's `OnBeforeScore`, after the flow has reset the score values. Pair with `duration=2` + `initialDelayRounds=1`.

---

## UI integration

### `StatusSO` display fields

- `displayName` — short label shown on the buff icon and tooltip header.
- `icon` — sprite rendered in the buff bar.
- `tintColor` — modulates the icon image.
- `showOnUI` — filter; the buff bar skips statuses with `showOnUI=false`.
- `description` — `LocalizedString` body shown in the tooltip when the icon is hovered (desktop) or tapped (mobile). Keys live in the game's own localization table.

### `StatusManager` events

`StatusManager` exposes C# events so UI can react without polling:

| Event | Fires when |
|-------|-----------|
| `OnStatusApplied(StatusInstance)` | A new instance is added. |
| `OnStatusRemoved(StatusInstance)` | An instance is removed (expired or manual). |
| `OnStatusStacked(StatusInstance, int)` | Stacks added to an existing instance. |
| `OnStatusRefreshed(StatusInstance)` | Non-stackable re-apply — duration refreshed. |
| `OnStatusTicked(StatusInstance)` | Fired once per status per `TickAll` pass, after the duration decrement. |

A game's status bar subscribes to these and keeps one icon per instance.

---

## Per-tick gating pattern

Every `StatusSO` automatically supports per-tick gating through `triggerConditions[]` — `StatusManager.TriggerStatuses` runs `ShouldTrigger(ctx)` before dispatching `OnTrigger`. Prefer this over conditional mutations inside `OnApply` / `OnStack` / `OnExpire` — those hooks don't see tick-level context.

For example, a damage-reduction status a game writes can expose a `GetReductionContribution(ctx)` method that internally calls `ShouldTrigger` and returns `reductionPerStack × stacks` only when the gate passes. The damage-application FSM action iterates `StatusManager.ActiveStatuses`, sums gated contributions from all such statuses on the target, and clamps to a cap — no CustomProperty mirroring required.

**Trigger-phase gotcha for passive-read statuses.** `StatusManager.TriggerStatuses` eagerly removes a status when `ShouldTrigger` returns true and `RemainingDuration ≤ 1`. If your status is read *outside* the `OnTrigger` pipeline (like a damage-reduction status queried at damage time) you must NOT set `triggerPhase` to one that fires during the same round — it will self-destruct before the consumer reads it. Use `triggerPhase=Passive` (never dispatched by `TriggerStatusesAction`) so `TickAll` alone handles expiry at round end.

Use the same pattern when a status effect needs to be "conditionally on" each round: expose a query method, keep `triggerConditions` authoritative, and let the consumer iterate.

### Example: suit-specific flush gate

`CombineEvalScoreAction` writes the hand's patterns (`myPatterns`) every scoring round. `SuitMatchStatusCondition` reads them: set `requiredSuit` to the suit and `minStack` to the number of cards a flush needs. Attach it to `triggerConditions` on any StatusSO to scope the effect to rounds where a specific suit-flush was scored.
