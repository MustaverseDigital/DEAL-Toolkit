# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/).

## [2.0.0] — 2026-10-27

### Breaking
- Poker evaluation (`HandEvaluator`, poker conditions, `PokerEvalCounterSO`) moved into its own
  `Mustaverse.DEAL.Poker` assembly. Projects without assembly definitions are unaffected; asmdef-based
  projects that use poker evaluation must add a reference to `Mustaverse.DEAL.Poker`.
- Chip components (`Chip`, `ChipHolder`, `PlayerChipHolder`, `CommunityChipHolder`), the casino FSM
  actions/states and the poker deck assets moved out of the runtime into the **DEAL Samples**
  (`Samples~/DEALSamples/LegacyCasino`). Import the sample to keep using them.
- `STATE_EVENT` handling is an open registry (`DealFSM.RegisterStateEventHandler` /
  `UnregisterStateEventHandler`) instead of a hardcoded switch. Built-in verbs keep their behavior.

### Added
- `DealFSM.HoldTransitions(seconds, deltaTime)` / `IsHoldingTransitions` — block state transitions for
  a time-boxed window on an injectable clock (defaults to unscaled time), without coroutines that can
  leave the machine stuck.
- `DealFSM.RestartFSMAt(state)` — re-enter any state with the FSM's own runtime state reset (events,
  locks, turn order, pending card choice, holds, timed locks), keeping game-owned data intact.
- `CompositePatternCondition` — multi-axis pattern gate (Two Pair, Full House, straight flushes…)
  without per-hand code.
- DEAL Samples are now included in the package (`Samples~/DEALSamples`).

### Fixed
- A pending `RequestTimedLock` no longer unlocks a state entered through `RestartFSMAt`.
- `RequestTimedLock` logs through `DealLogger` instead of `print`.
- Missing `.meta` files for the `Core/Poker` folder and its assembly definition, which made Unity skip
  the Poker assembly when the package was installed read-only (Git URL).

## [1.0.0] — 2026-07-15

- Initial public release.
