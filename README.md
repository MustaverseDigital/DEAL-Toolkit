# DEAL

**A data-driven Unity framework for stacking-score card games.**

DEAL is the engine under [Aurayale](https://mustaverse.com), a Balatro-inspired collectible card
game. It exists because we wanted the core of that genre — *play a hand, watch bonuses trigger one
by one, see `Base × Multiplier` explode* — to be something designers assemble from data, not
something engineers re-code for every card.

- **Game flow is a state machine you can see.** Draw, select, score, resolve — each step is a
  ScriptableObject state with data-defined transitions. Changing "3 discards per round" to 2 is a
  field edit, not a code change.
- **A card is a data asset.** Effects are composed from `Condition[] + Effect[]` traits pointing at
  status objects. Adding a card means creating a `.asset` — zero code, no recompile.
- **Scoring is one pipeline: `Base × Multiplier`.** Every bonus — card traits, statuses, "joker"-style
  persistent modifiers — is a step on that pipeline, and each step can drive UI feedback in sequence.
- **The core is deterministic and headless-testable.** Seeded RNG, an immutable command log, and an
  EditMode test suite that runs without a scene — same seed, same result, CI-friendly.
- **Every building block says what it does.** Each condition, effect, flow step and score rule carries
  a one-sentence description (English and Traditional Chinese), and a configured card reads as a
  sentence: *"When scored, if at least 3 cards of the same suit: BaseScore +40"*. The catalogue of every
  framework block is generated from the code, so it cannot fall behind it — see
  [`Documentation/BLOCKS.md`](Documentation/BLOCKS.md) ([繁體中文](Documentation/BLOCKS.zh-TW.md)).

## Build the Balatro loop in five steps

The shortest path to "numbers go up":

1. **Define cards.** Create card assets (`CardSO` subclasses) and give them suit/number traits —
   or your own trait types; the base card has no built-in poker vocabulary.
2. **Lay out the flow.** Create a `ScriptableStateMachine` with states for *deal → select →
   play-or-discard → score*. Budget mechanics (hands/discards remaining) are integer player
   properties checked by transition conditions.
3. **Score the hand.** Wire a `ScoreCounterSO` (the poker evaluator ships as one strategy; write
   your own by subclassing) and map results to base score and multiplier.
4. **Add modifiers.** Build "joker"-style effects as `ModifierTrait`s (condition + effect data) on
   cards, or as persistent `StatusSO`s that trigger at scoring phases.
5. **Watch it stack.** Score mutations flow through the command processor; hook the events to
   animate your `A × B` display per trigger.

The **samples** (Package Manager → DEAL → Samples) are whole games and small scenes, each with a
`README.md` in its folder:

- **Crazy Eights** — four seats (one person, three computer players), matching a pile's top card,
  wild eights, draw-two and reverse cards.
- **Blackjack** — one player against the house, with bets, a double and a shared pot on a push.
- **Texas Hold'em** — four seats, blinds, four betting rounds and a showdown, one pot.
- **HighCard, CardChange, PatternEval** — small scenes for dealing, changing a card's suit or number,
  and evaluating patterns, on the shared poker deck and flow pieces in **LegacyCasino**.

There are also in-code samples (`Tests/EditMode/Samples/`)
demonstrating every extension seam: a custom command verb, a custom scoring strategy with no poker,
a custom property provider and status phase, and a two-client lockstep match over the in-process
loopback transport.

### Before you open a sample

A new Unity project lacks three things the sample scenes need. **Tools → DEAL → Project Setup**
shows which are missing (the Console also warns once per editor session) and fixes the first two
with one click:

1. **Text resources** — without them every label shows as a magenta block. Import them from the
   Project Setup window, or **Window → TextMeshPro → Import TMP Essential Resources**.
2. **Input System package** (`com.unity.inputsystem`) — the scenes' event system uses it; without
   it each scene reports a missing script and its buttons cannot be clicked. DEAL lists it as a
   dependency, so the Package Manager normally adds it with DEAL.
3. **Active Input Handling** set to **Both** (or Input System) — **Edit → Project Settings → Player
   → Other Settings → Active Input Handling**. Unity restarts the editor after this change.

## Extending without forking

Every place a game needs its own rules is an open seam:

| You want to… | Use |
|---|---|
| Add a game-specific command verb | `CommandHandlerRegistry.RegisterHandler(string, handler)` |
| Score by your own rules (non-poker included) | subclass `ScoreCounterSO` |
| Add a status trigger phase beyond the built-ins | any string key; `StatusPhases` is just a preset |
| Feed FSM actions a custom system value | subclass `SystemPropertyProviderSO` |
| Add card mechanics | `ModifierCondition` / `ModifierEffect` / `StatusSO` subclasses |
| Describe a new block for designers and tools | `[DealBlock]` on the class (one sentence, two languages) and, to read as a sentence, override `Describe()` |
| List your game's own blocks | `DealBlockCatalog.Build(yourAssemblies)` → JSON / Markdown |
| Load heavy card visuals your own way (Addressables…) | `ITraitInfoLoader` → `TraitInfoLoader.Current` |
| Let an effect grant extra target picks | override `ModifierEffect.BonusSelectionCount` |
| React when a card's click ability is spent | override `BaseCard.MarkAsUsed` |
| Swap how player input arrives (human, bot, remote) | `IPlayerInput` behind `SeatRegistry` |
| Run deterministic multiplayer logic in-process | `INetTransport` + `LoopbackTransport` |
| Give a result screen its full reading time before the next state | `DealFSM.HoldTransitions(seconds, clock)` |
| Replay a round after a disconnect without reloading the scene | `DealFSM.RestartFSMAt(state)` |

## Module maturity

Be aware of what's battle-tested and what's newer:

| Module | Status |
|---|---|
| FSM engine, card/trait system, status system, scoring pipeline, command system | **Stable** — shipping in Aurayale |
| Poker evaluation (`Mustaverse.DEAL.Poker`) | **Stable** — its own assembly; non-poker games never reference it (or the PHEval dependency) |
| Damage pipeline (`IDamageModifier`) | **Stable** — Aurayale's damage-mitigation flow resolves through it |
| Seats/input seam, determinism seam (`IRng`, `BattleBarrier`) | **Validated** — adopted by a second internal title |
| Net transport (loopback) | **Preview** — proven by tests and samples; not yet exercised by a shipping game. APIs may still move. |
| Card affixes (rollable extra traits, per-card progression) and the exact score preview of a play | **Paid edition** — used by Aurayale; not part of the open edition. |
| Block catalogue and self-description | **New** — covers every framework block; a test fails when a block is added without a description. |

## What DEAL is (and isn't) good at today

DEAL targets **turn-based card games with data-driven effects**: score-stacking roguelikes
(Balatro-likes), turn-loop battlers, and classic flow games. The engine-free core assembly
(`Mustaverse.DEAL.Core` — no UnityEngine reference) holds the deterministic seams, so game logic is
testable headless.

It does **not** yet provide a priority/reaction-stack primitive (the Yu-Gi-Oh/MTG family of
interaction), a remote network driver, or server-side score verification. The command log and
seeded RNG are *designed* so a verifier could replay a match — building that verifier is on the
roadmap, not in the box.

## Tests

EditMode suite (`Mustaverse.DEAL.Tests.EditMode`), across RNG reproducibility, command-log
integrity, scoring/damage math, status behavior, pattern evaluation, and the extension-seam samples.
Window → General → Test Runner → EditMode → Run All. No scene required.

When DEAL is installed as a package, Unity only lists a package's tests if the project asks for them:
add `"testables": ["mustaverse.studio.deal"]` to your project's `Packages/manifest.json`.

## Roadmap

- Score-verification service (replay a match from seed + command log) — planned for the paid edition
- Remote transport driver + matchmaking companions for the net seam — planned for the paid edition
- N-card pattern scoring promoted to the default path (3-card flush/straight-style play)

## License

Apache-2.0 — free for commercial use, patent grant included. See [LICENSE.md](LICENSE.md).
Issues and PRs welcome.
