# DEAL Testing Guide

## Automated tests (EditMode)

The framework's tests are in `Tests/EditMode/` (assembly `Mustaverse.DEAL.Tests.EditMode`). They need no
scene and no Play Mode, and they are deterministic: the same seed gives the same result.

### How to run

1. **Window → General → Test Runner**, **EditMode** tab.
2. **Run All**, or right-click one test class → **Run**.

In a project that installs DEAL as a package, Unity only lists the package's tests after you add
`"testables": ["mustaverse.studio.deal"]` to the project's `Packages/manifest.json`.

The four `DefaultTableTests` that build a table scene are skipped (marked Ignored, with the reason) until the
TextMesh Pro Essential Resources are imported (**Tools → DEAL → Project Setup**): the table art has text, and
without those resources (or with only the older settings copy under the framework's `Art/TextMesh Pro`) TextMesh
Pro opens its import prompt while the scene is built.

Batch mode (for a build server):

```
Unity -batchmode -nographics -projectPath <project> -runTests -testPlatform EditMode \
      -assemblyNames Mustaverse.DEAL.Tests.EditMode -testResults results.xml
```

### What is covered

One file per area: seeded randomness (`SeededRNGTests`, `DeterminismTests`), the command log
(`CommandSystemTests`), scoring (`ScorePipelineTests`), statuses (`StatusSystemTests`),
patterns (`PatternEvaluatorTests`, `PatternEvaluatorV2Tests`, `CompositePatternConditionTests`), the flow
blocks (`FsmBlockBehaviourTests`, `BettingBlockTests`, `FsmRecoveryTests`), the block catalogue and its
upgrade tool (`BlockCatalogTests`, `BlockUpgradeTests`), the editor tools (`DefaultTableTests`,
`TableWindowTests`, `DesignBoardEditingTests`, `PlanCardDisplayTests`, `ProjectSetupTests`,
`EditorUiThemeTests`), and the extension seams (`InputSeamTests`, `NetTransportTests`,
`DamagePipelineTests`).

`Tests/EditMode/Samples/` holds tests written as examples: each shows one extension seam end to end
(energy and custom status phases, a custom command verb, scoring without poker, a two-client match over
the in-process transport). Copy one to start your own.

### Writing your own

- Put game tests in your own assembly that references `Mustaverse.DEAL.Runtime` (and
  `Mustaverse.DEAL.Poker` if you evaluate poker hands).
- Seed the randomness in `[SetUp]` (`RNGProvider.Initialize(seed)`) so a failing test fails the same way
  every time.
- Create blocks with `ScriptableObject.CreateInstance<T>()` and destroy them in `[TearDown]`.
- Prefer checking what a player would see (a pile's cards, a stored value, the next state) over private
  fields.

## Manual checks

These need a running scene.

- **Hidden cards.** In a game where seats are played on other devices, a card another seat holds shows
  its back (`HiddenCardSO`) and reveals its face when it is played face up.
- **Running out of cards.** Give a card source `TileRefillSource.RecycleFromDeck` with the discard pile
  as its source and play until it runs out. Drawing more cards than it still holds deals the held cards
  first and the rest from the recycled pile; the table keeps every card.
- **Replay.** Play with a known seed (the scene's **Local Seats** seed, or
  `RNGProvider.Initialize(42)`), save `CommandProcessor.Instance.Log.Dump()`, play again with the same
  seed and the same choices: the command log is identical.
- **Statuses.** Apply a stackable status of your own, then check in the **Tools → DEAL → Table** window
  (or `StatusManager.Instance.ActiveStatuses`) that stacks add up, that `TickStatusAction` counts the
  duration down, and that expired statuses are removed. A status with a `SuitMatchStatusCondition`
  (at least 5 of one suit) only triggers on flush rounds.
- **Allocation.** With the Profiler open, play a few rounds and look at **GC Alloc** in
  `HandEvaluator.Evaluate`, `TriggerHandModifierAction.Execute` and `BaseTable.Update`.
