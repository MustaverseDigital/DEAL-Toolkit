# Changelog

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[Semantic Versioning](https://semver.org/).

## [Unreleased]

## [3.0.0] — 2026-12-18

### Added
- Default table scene (`Tools/DEAL/New Table Scene`, `Core/Editor/DefaultTable`): pick a game's data, click
  Build, get a scene that can be played — camera, engine, table art, dialogs, a seat with its hands per
  player, the game's shared piles and draw pile, and computer players in the other seats. The table is
  plain data (`DealTableLayout`: seats, piles with their role and place, screen orientation, seed; written
  to and read from JSON); `DealTableBuilder.Build` turns it into the scene and returns what it made so a
  game can add its own things on top. Seats without given places are set around the table for 1 to 8
  players (`DealTableSeating`). The table parts every sample shared moved out of the samples: `TablePile`,
  `CardGlide`, `LocalSeats` (now in `Core/Runtime/Component/Table`, namespace `Mustaverse.DEAL`) and the
  `DEAL Engine`, `TableCanvas`, `PlayerCanvas` and `UI_Sample` prefabs (now in `Art/Prefab/Table`); their
  asset ids are unchanged, so scenes that use them keep working. Upright screens are a first draft: the
  background turns upright, but the seats are not yet fitted to it.
- Project setup check (`Tools/DEAL/Project Setup`, `DealProjectSetup`): a new project is told, once per
  editor session, when it lacks the text resources, the Input System package or an input setting that
  uses it — the three things the samples need — and the window imports or installs the first two with
  one click. `com.unity.inputsystem` is now a package dependency.
- Editor UI foundation (`Core/Editor/UI`): shared UI Toolkit components (`DealUi`: buttons, tags, cards,
  section labels, locked rows, value readouts, notices) styled only through theme variables; themes are
  style sheets named `DealTheme_<Name>.uss` found anywhere in the project, chosen per user in
  Preferences > DEAL (`DealThemes`, default `Site`); `Tools/DEAL/UI Gallery` shows every component in every
  state.
- Table window (`Tools/DEAL/Table`, `Core/Editor/Table`): what is on the table without any art — one block
  per group (the table's own piles, the card sources, each seat), cards as small chips in order (a card
  whose data this device may not see shows as "?"), stored values as "name number" chips, whose turn it
  is (that seat's block is marked), the flow state, statuses and units with health. Long piles show their
  first cards and "+N" until opened. It follows a running game and marks what just changed.
  `DealTableReader` reads a running game into the plain description `DealTable`; `DealTableChanges`
  tells what changed between two moments. `DealTableAddOn` is a slot for add-ons (several, in a fixed
  order: `Register` / `Unregister` / `All`): each can put a panel under the table and show a table of its
  own instead of the live one, can put a control in the window's top bar (`TopBar`), and one can draw the table its own way, which adds a Graphic / List switch
  to the window's top bar (the choice is kept in the user's editor settings). `DealTableReader.PileObjects`
  pairs each pile of the live table with the scene object that holds it. New shared components for it in
  `DealUi` (card and value chips, badge, filter chip, list row, `DealTrack`) and three theme variables
  (`--deal-suit-red`, `--deal-suit-black`, `--deal-border-strong`).
- Engine notices for tools that watch a game (`DealNotices`): a flow started / stopped, each entry or exit
  step a state runs (state, step, list, position), each transition actually taken (from, to, true or false
  side, and the first condition that was not met — read from the one check the flow already makes), and every
  event this device receives through `NetworkEventSystem` (type, payload and its text). They change nothing
  and cost one null check when nobody listens. `ScriptableStateMachine.CheckTransitions` has an overload that
  also returns the decision.
- Self-describing blocks: `[DealBlock]` on every creatable condition, effect, action and status, a
  plain-language `Describe()` sentence per block, and a generated catalogue
  (`Documentation/Catalog/blocks.json`, `Documentation/BLOCKS.md`). A ScriptableObject that carries
  `[DealBlock]` but plugs into no block socket is listed as data a block reads
  (`DealBlockKind.DataAsset`), next to the blocks that read it, and is not counted as a block.
- Five blocks the designer walkthroughs asked for:
  - `CompareCardWithPileTopCondition` (flow condition): can the player's cards go on a pile's top card —
    same suit, same number, higher or lower; wild numbers, a named suit, and "has any playable card".
  - `RaiseFlowSignalEffect` (card effect): a card sends a named flow signal with a number, so the flow
    can branch into extra steps ("the next player draws two").
  - `ReversePlayerOrderAction` (flow action): reverses the direction turns pass around the table.
  - `HolderPropertyCondition` (card condition): a whole-number value on a player or pile compared with a
    fixed number ("energy at least 2").
  - `NumberTableCounterSO` (score counter): a table from card number to points, with an optional second
    value used when the total would pass a limit (an ace as 11 or 1).
- Crazy Eights sample (`Samples~/DEALSamples/CrazyEights`): a four-seat game — one person, three computer
  players — assembled from framework blocks only.
- Texas Hold'em sample (`Samples~/DEALSamples/TexasHoldem`): four seats — one person, three computer
  players — with blinds, four betting rounds and a showdown with the best five of seven cards; one pot,
  shared on equal hands. The flow is framework blocks plus one sample-only block, `TableStakesAction`
  (every hand is played for the shortest stack, so one pot is enough). The game ends when a player is out
  of chips or after eight hands.
- Hands on one device (`GlobalInfoSO.LocalHands`): a game chooses whether a screen shows only the local
  player's hand, every hand, or the hand of the seat whose turn it is. A device now always keeps the
  card data of the seats it plays itself (computer players it hosts, people sharing the device); seats
  played on other devices are hidden as before. `BaseCard.IsFaceDown` / `RefreshFace` let a card view draw
  the back; `CardUGUI` does.
- An empty card source is the game's choice (`BaseTile` refill settings): start a fresh copy, take a pile
  back — optionally leaving its newest cards in play — or stay empty and let the flow decide.
  `RecycleToTileAction` got the same "keep newest" option.
- Design Board (`DealDesignBoardWindow`, opened from Tools ▸ DEAL ▸ Game Info): the flow as a chart with
  every state's steps in plain sentences; the block catalogue by intent with search; the table with live
  card counts while the game runs; and a check for mistakes such as a second transition that never
  happens or an empty step. Every step and block is tagged as shared (a framework block) or the game's
  own, and the block list can be filtered by it. Steps can be changed right on the board: add, reorder
  and remove a state's steps, create a block and plug it in, each undone with one Undo. Add-ons (`DealDesignBoardAddOn`, several at once,
  drawn in a fixed order) can draw their own controls beside a step, under a state's steps and on a block
  card; hand editing is one of them.
- Betting (a new catalogue category, "Bets and chips"). Chips are a whole-number value on a player's
  pile, the pot a whole-number value on a table pile; three blocks move them so that no chip is made
  or lost:
  - `PlaceBetAction` (flow action): chips go from the bettor to the pot — a fixed amount, a stored
    amount such as a dialog answer, enough to match the highest bet (a call), or everything (all in).
    A bettor never pays more than they hold, and what each has put in this round is kept.
  - `PayOutPotAction` (flow action): the whole pot goes to the winners — everyone listed, or those
    among them with the best stored value. Several winners share it equally; chips that do not divide
    go one each to the first winners. One pot only: side pots are not covered.
  - `BettingRoundOverCondition` (flow condition): true when every player still in the hand has matched
    the highest bet, is all in, or has folded.
  - `BettingRules`: the same arithmetic for code that is not a flow block.
- `StatusManager.Require(who)`: the scene's status manager, or a warning (once per caller) that says what
  does nothing without one. The status flow actions and `ApplyStatusEffect` use it, and the default table
  scene now contains a `StatusManager`.
- `Tools/DEAL/Blocks/Upgrade Block Assets`: the menu entry for `DealBlockUpgrade` (looks first, rewrites
  only after you agree).
- Several modifier and status types are now `partial` (`ModifierEffect`, `ModifierCondition`, `StatusSO`,
  `ModifierTrait`, `CardModel`, `ModifierTraitWalker`, `ModifierEvaluationScope`, `TriggerHandModifierAction`,
  `ApplyStatusEffect`, `ModifyScoreOnHolderEffect`, `CardModificationEffect`, `CompositePatternCondition`,
  `SuitMatchCondition`, `NumberMatchCondition`, `NumberChainCondition`, `RaiseFlowSignalEffect`,
  `BaseTable`, `StatusManager`, `CommandProcessor`), so an edition can add members in files of its own. Nothing about how traits, conditions,
  effects and statuses resolve changed.
- Dialog pacing (`DialogPacing`, optional, beside a `DialogManager`): a dialog waits until the cards have
  stopped gliding (`CardGlide.AnyMoving`) and then a short pause (0.8 s), and opens smaller (half size) in a
  corner of the screen (bottom right) over a light dim, so the table stays readable while the player decides.
  Without the component dialogs open at once, centred, as before. The default table scene and the Crazy Eights,
  Blackjack and Texas Hold'em samples have it.
- `ValueLabel` (UI component): shows one stored value of a pile as text — chips, a pot, a score — and
  rewrites it when the value is set. `CardHolder.CustomPropertyChanged` is the event it listens to.
- Blackjack sample (`Samples~/DEALSamples/Blackjack`): one player against the house, with bets, a
  double and a shared pot on a push, assembled from framework blocks only.

- Build plans (`Core/Editor/BuildPlan`): a game's rules written as one JSON document — card sources,
  every block with every field, states, the flow, the game definition — and an executor that turns it
  into assets. `Check` builds the plan in memory and reports every mistake (unknown block, missing
  field, value of the wrong kind, dangling or mistyped reference, a state with two ways out) with one
  plain-language sentence per block; `Apply` writes only a plan without problems, updates existing
  files in place so they keep their identity, and takes a restore point first. `Tools/DEAL/Build Plan`
  opens a plan card: what a plan will make, in plain sentences, before it is applied.

### Changed
- Blocks that did the same job were merged, and blocks whose name said something else were renamed. A
  project's existing assets of merged-away blocks are converted by **Tools ▸ DEAL ▸ Blocks ▸ Upgrade
  Block Assets** (`DealBlockUpgrade.UpgradeProject`; batch: `-executeMethod
  Mustaverse.DEAL.EditorTools.DealBlockUpgrade.UpgradeBatch`). Assets of renamed blocks need nothing:
  the script identity is unchanged. Code that names a class has to use the new name.
  - Merged (the block on the right now has an option for it):
    | Before | Now |
    |---|---|
    | `UpdatePlayerPropertyIntAction`, `UpdatePlayerPropertyFloatAction`, `ModifyPlayerPropertyIntAction`, `SharePropertyAction` | `ChangeValueAction` (amount: a typed number or another stored value; whole or decimal; Set from another value copies any type) |
    | `CheckPlayerPropertyIntCondition`, `CheckPlayerPropertyFloatCondition`, `ComparePlayerPropertyCondition` | `CompareValueCondition` (compare with: a typed number or another stored value) |
    | `ComparePropertyAction`, `CompareCardValueAction` | `AwardPointToWinnerAction` (compare: stored value or card score) |
    | `DrawPreAction` | `DealPreAction` with Pick From Another Pile |
    | `DrawPostAction`, `DealToDestPostAction` | `DealPostAction` with mode Take From Target / Split Among Targets |
    | `UpdateStateEventAction`, `RequestServerAction` | `SendFlowSignalAction` (optional text) |
    | `CompareScoreAgainstMultipleCondition` | `CompareScoreCondition` with Every Chosen Pile |
    | `WaitForGroupEventCondition` | `WaitEventCondition` with Every Chosen Player |
    | `AllSameSuitCondition` | `SuitMatchCondition` with Every Card Must Match |
  - Renamed: `UpdateBlackBoardAction` → `SetSystemLockAction` (its list of switches is now one switch),
    `EndOfTurnCondition` → `PlayerInputDoneCondition`, `CheckGameOverCondition` →
    `EliminatedCountCondition`, `CheckDefeatedCondition` → `PlayerEliminatedCondition`,
    `StartCountDownAction` → `WaitSecondsAction`, `MatchScoreMultipleCondition` →
    `ScoreMatchesNumberCondition`, `ProcessStatusAction` → `TriggerStatusesAction`, `ResetTileAction` →
    `ReshuffleSourceAction`, `RefreshDeckAction` → `RelayoutPileAction`,
    `UpdatePlayerPropertyFetchSystemAction` → `SetValueFromGameAction`, and the status conditions
    `SuitStackCondition` → `SuitMatchStatusCondition`, `NumberStackCondition` →
    `NumberMatchStatusCondition`, `ChainLengthCondition` → `NumberChainStatusCondition`,
    `CounterCondition` → `BattleCounterStatusCondition`.
  - Behaviour that changed with the merges: changing a value by another value no longer fails when the
    value does not exist yet (it starts at 0, as with a typed number) or when the other value is missing
    (the value is left alone); a typed whole-number change now really scales by per-mille (it used to
    Set) and leaves the value alone when dividing by 0 (it used to throw); comparing a score against
    every chosen pile skips the first side's own pile, so "greater than every player" can pass; a tally
    that `AwardPointToWinnerAction` writes starts at 0 without an error.
  - The abstract bases `UpdatePlayerPropertyAction`, `ModifyPlayerPropertyAction` and
    `CheckPlayerPropertyCondition` are gone with the blocks that used them.
- A card source's first fill always comes from its template; the refill setting only applies once it
  has run out. Before, a source set to recycle tried to recycle on the very first draw.
- The last two poker cards left in the framework, `Spade 3` and `Spade 9`, moved to the samples with the
  other 50 (`Samples~/DEALSamples/LegacyCasino/CommonSO/PokerCardSO`); the framework no longer has a
  `Core/CommonSO/PokerCardSO` folder. Their asset ids are unchanged, so a deck that lists them keeps
  working once the samples are imported.

### Removed
- Five blocks nothing used: the classic-poker-only conditions `CheckHandPatternCondition`,
  `HandRankCondition` and `SuitFlushCondition` (use the pattern conditions: `CompositePatternCondition`
  on cards, `SuitMatchStatusCondition` / `NumberMatchStatusCondition` / `NumberChainStatusCondition` on
  statuses), and the countdown display cues `StartCountDownPlayerPropertyAction` and
  `StopCountDownAction` (no view listened to them). The upgrade tool lists any asset that still uses one.
- The legacy chip scripts in the samples (`Chip`, `ChipHolder`, `PlayerChipHolder`,
  `CommunityChipHolder` under `Samples~/DEALSamples/LegacyCasino/Scripts`). No flow, scene or prefab
  used them, and they called an animation helper the core no longer has. Chips are now a stored value
  moved by the betting blocks and shown by `ValueLabel`.

### Fixed
- A card source that takes a pile back when it runs out (`TileRefillSource.RecycleFromDeck`) no longer
  loses the cards it still holds. Drawing more cards than are left used to clear the source first and then
  take the pile back, so the leftover cards disappeared from the game. Now the leftover cards are dealt
  first and the recycled pile supplies only the rest. Starting over from the template
  (`RegenerateFromTemplate`) still replaces the whole pool, as before.
- A transition whose condition slot is empty, or points at a condition asset that was deleted, is now
  reported: one error per transition (not every frame) naming the flow, the state it leaves and the slot.
  The transition still skips the missing condition and moves on, as before, so no existing flow changes
  what it does. A transition with an empty condition list is not a mistake and is not reported.
- Computer players decide by the game's seeded random numbers (`RNGProvider`) when the game has a seed:
  the answer to a choice dialog (`Avatar.OnNpcProcessDialog`), the seat picked by an "Order: Specific"
  card, and the order of the cards a computer player picks. They used Unity's random numbers, so two games
  with the same seed parted ways at the first such choice. Without a seed nothing changes.
  `RNGProvider.Range` / `RNGProvider.Shuffle` make this "seeded if there is a seed" choice in one call.
- `DrawPreAction` / `DrawPostAction` now draw: the picked cards move from the pile they were picked from
  into the drawing player's pile, with the same per-card view event as `DealPostAction`. Before, the
  second half moved cards from the player's own pile to itself.
- `ComparePropertyAction` and `ComparePlayerPropertyCondition` check both sides' value types. A
  non-integer value on the block's own side used to throw instead of being reported.
- `ModifyPlayerPropertyIntAction` uses `NumberModifyMath`, so `ScalePermille` scales instead of acting
  as Set, and dividing by zero leaves the value unchanged instead of throwing.
- `EliminatePlayerAction` immediately marks the player its actor field selects, not whoever is taking
  the turn.
- Next / previous player with an offset larger than one seat lands on the right seat when the step
  passes the end of the table (`DealFSM.WrapSeat`). Before, any step past the last seat went to seat 0.
- After the turn direction is reversed, "next player" and "previous player" name the same seat whether a
  block asks for the seat, the player or the player's pile. Before, only the seat followed the direction.
- The first state of a flow may move cards: the list of last moved cards exists before that state is
  entered. Before, an initial state that dealt cards threw.
- A computer player only takes over a pick a person would make by hand. Asked to take every card of a
  pile, or cards from the top, it used to run its card-choosing logic and divide by zero.
- `CardUGUI` shows the card back for a card whose data is hidden from this player, instead of throwing.
- The editor tools are compiled when the framework is installed as a package: `Core/Editor` has its own
  assembly definition (`Mustaverse.DEAL.Editor`). Before, a package install had none of them, the
  Game Info window included.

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
