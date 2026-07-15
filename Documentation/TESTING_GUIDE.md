# DEAL Roadmap Testing Guide

> **Last updated:** 2026-03-30
> Covers Phases 0–6. See `REFACTORING_ROADMAP.md` for the full plan.

## Automated Tests (EditMode)

Located at `Assets/DEAL/Tests/EditMode/`:

```
Assets/DEAL/Tests/EditMode/
├── Mustaverse.DEAL.Tests.EditMode.asmdef   ← Test assembly definition
├── SeededRNGTests.cs          ← Phase 2: 13 tests
├── CommandSystemTests.cs      ← Phase 1: 10 tests
├── StatusSystemTests.cs       ← Phase 6: 19 tests
├── ScorePipelineTests.cs      ← Phase 5: 7 tests
```

**Total: 49 automated tests** covering all testable pure-logic systems.

### How to Run

1. Open the Unity project
2. **Window → General → Test Runner**
3. Select the **EditMode** tab
4. You should see the `DEAL.Tests` namespace with all test classes
5. Click **Run All** (or right-click a specific class → Run)

### What Each Suite Verifies

| Suite | Phase | What it proves |
|-------|-------|----------------|
| `SeededRNGTests` | Phase 2 | Same seed → identical RNG sequence, shuffles are deterministic, bounds respected, `RNGProvider` init/reset |
| `CommandSystemTests` | Phase 1 | `GameCommand` factories produce correct fields, `WithSequenceNumber` preserves immutability, `CommandLog` behavior |
| `StatusSystemTests` | Phase 6 | `BattleCounter` increment/set/reset, `StatusInstance.Tick()` duration logic (decrement, permanent, instant), custom data, stacking, enum completeness, `ComparisonOp` enum, `StatusSO.ShouldTrigger()` no-conditions case |
| `ScorePipelineTests` | Phase 5 | `ScoreContext.FinalScore` = `BaseScore × Multiplier`, edge cases (zero, negative, large values) |

---

## Manual Testing

### Phase 0: Card Data Visibility
In a multiplayer session:
1. Player A draws cards
2. Verify on Player B's client: opponent cards show `HiddenCardSO` (card-back)
3. When a card is played face-up, verify it reveals properly

### Phase 3: WebGL Performance
1. Open Unity Profiler (**Window → Analysis → Profiler**)
2. Play a 5-round battle in WebGL build
3. Check the **GC Alloc** column — look for allocations in:
   - `HandEvaluator.Evaluate` (should use static `StringBuilder`)
   - `TriggerHandModifierAction.Execute` (should reuse buffers)
   - `BaseTable.Update` (raycast only on input, not every frame)

### Phase 4: Tile Recycling
1. Create a tile with `TileRefillSource = RecycleFromDeck`
2. Set its source deck to the discard pile
3. Play until tile runs out of cards
4. Verify it pulls `CardSO` references from the discard deck and reshuffles

### Phase 1 + 2 Combined: Replay Verification
1. Play a battle with a known seed (e.g. `RNGProvider.Initialize(42)`)
2. After the battle, dump `CommandProcessor.Instance.Log.Dump()`
3. Replay with the same seed — verify the command log is identical

### Phase 6: Full Status Integration
1. Apply a stackable status (e.g. `ModifyScoreStatus` with `scalingPerStack`)
2. Verify stacks increment each round
3. Verify duration counts down correctly via `TickStatusAction`
4. Verify expired statuses are removed automatically
5. Check `StatusManager.Instance.ActiveStatuses` in the debugger
6. Create a `HandRankCondition` (requiredRank=Flush) and assign it to a status's triggerConditions
7. Verify the status only triggers on Flush rounds and skips on non-Flush rounds

---

## Next Steps
- Add **PlayMode tests** for `CommandProcessor` and `StatusManager` integration (requires MonoBehaviour lifecycle)
- Phase 3 is best verified with Unity Profiler before/after comparisons
- Phase 7 (FSM Visual Editor) is future scope — scoped separately

