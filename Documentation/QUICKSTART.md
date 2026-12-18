# DEAL Quickstart

For a developer who has never used DEAL. You will install it, play a finished game, read how that game
is made, change one of its rules, and then make a small game of your own. Everything here is in the
framework and its samples; every menu path and type name below exists in this package.

DEAL builds a card game out of **assets**: cards, card sources, piles, and a flow of states whose steps
are ready-made **blocks** (actions and conditions). A few runtime components (`DealEngine`, `BaseTable`,
`BaseDeck`, `BaseTile`) run those assets. Most of a game is authored, not coded.

Code is in the `Mustaverse.DEAL` namespaces (`Mustaverse.DEAL`, `Mustaverse.DEAL.FSM`,
`Mustaverse.DEAL.FSM.Action`, `Mustaverse.DEAL.Status`, `Mustaverse.DEAL.Poker`, …).

---

## 1. Install

- **Package Manager → + → Add package from git URL…** and enter
  `https://github.com/MustaverseDigital/DEAL-Toolkit.git`, or copy the package folder into your project's
  `Packages/` folder. The package name is `mustaverse.studio.deal`; it lives under
  `Packages/mustaverse.studio.deal/`.
- Open **Tools → DEAL → Project Setup**. It shows what a new project still lacks (text resources, the
  Input System package, the input setting) and fixes the first two with one click. If it asks, set
  **Edit → Project Settings → Player → Other Settings → Active Input Handling** to **Both**.

## 2. Play a finished game

1. **Package Manager → DEAL → Samples → Import.** The samples land in
   `Assets/Samples/DEAL/<version>/DEAL Samples/`.
2. Open `Blackjack/Blackjack.unity` and press **Play**. Bet, then hit, stand or double against the house.
3. While it runs, open **Tools → DEAL → Table**: every pile, card, stored value and the current flow
   state, without any art. It follows the game and marks what just changed.

Each sample folder has a `README.md` that says what it shows and which blocks it uses.

## 3. Read how the game is made

Everything about Blackjack is in `Blackjack/DataSO/`:

| Asset | Type | What it is |
|---|---|---|
| `Blackjack_GlobalInfo` | `GlobalInfoSO` | The game: number of players, piles per player, the shared piles, the card source and the flow. |
| `Blackjack_Shoe` | `TileSO` | The card source: which cards it holds, and how it shuffles and refills. |
| `Blackjack_Flow` | `ScriptableStateMachine` | The flow: a list of transitions, each from a state to a "true" or a "false" next state depending on its conditions. The first transition's state is where the game starts. |
| `State/` | `ScriptableState` | Each state runs its **entry**, **update** and **exit** actions. |
| `Action/`, `Condition/` | blocks | Configured blocks: "deal two cards to the player", "the dealer has 17 or more"… |
| `Blackjack_HandValue` | `NumberTableCounterSO` | How a hand is counted: card number → points, an ace as 11 or 1. |

The easiest way to read the flow is the **Design Board**: open **Tools → DEAL → Game Info**, pick
`Blackjack_GlobalInfo`, and press **Open the Design Board**. It draws the flow as a chart, writes every
step as a plain sentence, lists the block catalogue by what you want to do, and checks the flow for
mistakes (a transition that can never happen, an empty step).

Every block, what it does and its fields are listed in `Documentation/BLOCKS.md`
([繁體中文](BLOCKS.zh-TW.md)), generated from the code.

## 4. Change a rule

Rules are fields on assets. Two to try:

- Start with more chips: select `Action/Player_StartsWith100` (a `ChangeValueAction`) and set
  **Property Value** to 500.
- Make the dealer stand earlier: select `Condition/DealerHas17OrMore` (a `ScoreMatchesNumberCondition`)
  and, in its rule, change **Match Score** to 16.

Press Play again. No code changed and nothing needed to compile.

## 5. Make a small game of your own

Every DEAL game has the same shape as Blackjack. Create the assets from the Project window
(right-click → **Create → DEAL → …**):

1. **Cards** — `Create → DEAL → Data → Card` (`CardSO`). A card is a list of traits. The shared poker
   cards in the samples (`LegacyCasino/CommonSO/PokerCardSO/`) are ready to use.
2. **A card source** — `Create → DEAL → Data → Tile` (`TileSO`): the cards it holds, shuffled or not,
   and what happens when it runs out. `LegacyCasino/CommonSO/BasicTileSO` holds all 52 poker cards.
3. **Piles** — `Create → DEAL → Data → Deck` (`DeckSO`) for each kind of pile: a player's hand, a
   discard pile, a board.
4. **States** — `Create → DEAL → FSM → State` (`ScriptableState`) for each step of a round, for example
   *Deal*, *Choose*, *Score*, *End*. Fill each state's actions with blocks from
   `Create → DEAL → FSM → Action → …`. Dealing is a `DealPreAction` that picks the cards followed by a
   `DealPostAction` that moves them; a question to the player is a `ShowDialogAction`; a stored value
   changes with `ChangeValueAction`.
5. **The flow** — `Create → DEAL → FSM → State Machine` (`ScriptableStateMachine`). Add a transition per
   state: its origin state, its conditions (`Create → DEAL → FSM → Condition → …`), and where to go when
   they are true or false. `EndOfSystemLockCondition` waits for cards to finish moving;
   `WaitEventCondition` waits for a dialog answer; `CompareValueCondition` compares stored values.
6. **The game** — `Create → DEAL → Data → Global Info` (`GlobalInfoSO`): the number of players, the
   piles per player (`PlayerDecks`), the shared piles (`SystemDecks`), the card sources (`Tiles`) and the
   flow.
7. **The scene** — **Tools → DEAL → New Table Scene**: pick your Global Info, choose the seats and the
   screen orientation, press **Build**. You get a playable scene with the engine, the table, dialogs, a
   hand per seat, the shared piles, the draw pile and computer players in the other seats.

Press Play. Open the Design Board on your game to check the flow, and the Table window to watch it.

When a block you need does not exist, write one (section 7). A long flow can also be written as one
JSON document, a **build plan**: **Tools → DEAL → Build Plan** opens a plan file and shows what it will
make before you apply it.

## 6. Scoring, values and randomness

- **Counting cards**: a score counter turns a set of cards into one number. The framework ships
  `SumNumberCounterSO`, `NumberTableCounterSO` and, in the poker assembly, `PokerEvalCounterSO`.
  Conditions such as `CompareScoreCondition` and `ScoreMatchesNumberCondition` use one.
- **Poker hands**: `CombineEvalScoreAction` (in `Mustaverse.DEAL.Poker`, its own assembly) evaluates a
  player's cards and stores the hand type.
- **Stored values** (chips, health, a counter) live on a pile: `CardHolder.SetLocalCustomProperty` /
  `GetCustomProperty` in code, `ChangeValueAction` / `CompareValueCondition` in the flow. `ValueLabel`
  shows one on screen.
- **Randomness** is seeded: set the seed on the scene's **Local Seats** object (0 = a different game
  every time). Code uses `RNGProvider.Range` / `RNGProvider.Shuffle`, never `UnityEngine.Random`.

## 7. Writing your own blocks

```csharp
using Mustaverse.DEAL;
using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.FSM;
using UnityEngine;

[CreateAssetMenu(menuName = "MyGame/Action/Say Hello")]
[DealBlock(DealBlockIntent.Presentation, "Writes a line to the log.", "在記錄裡寫一行。")]
public class SayHelloAction : ScriptableAction
{
    [SerializeField] private string text = "hello";

    public override void Execute(DealFSM smc) => DealLogger.Log(LogCategory.FSM, text);
}
```

- A flow step subclasses `ScriptableAction` (`Execute(DealFSM)`); a flow condition subclasses
  `ScriptableCondition` (`Verify(DealFSM)`); a card's condition and effect subclass `ModifierCondition`
  and `ModifierEffect`; a score rule subclasses `ScoreCounterSO` (`Count(BaseCard[], int[])`).
- `[DealBlock]` gives the block its sentence in both languages; the catalogue and the Design Board show
  it. `DealBlockCatalog.Build(yourAssemblies)` lists your game's own blocks the same way.
- Lasting effects (buffs, debuffs) are `StatusSO` subclasses with `OnApply` / `OnTrigger` / `OnTick` /
  `OnExpire`. A `StatusManager` in the scene keeps them (the default table scene has one) and fires
  them at the phases named in `StatusPhases` (any string works). The framework ships this machinery and
  its flow blocks (`TriggerStatusesAction`, `TickStatusAction`, `ResetStatusAction`), not ready-made
  statuses.
- Score changes go through `GameCommand`s and the `CommandProcessor` (verbs in `CommandTypes`), so they
  are logged and can be replayed.
- Log with `DealLogger.Log(LogCategory.…, message)`, not `Debug.Log` (see `LOGGING_STANDARDS.md`).

## 8. Tests

**Window → General → Test Runner → EditMode → Run All** runs the framework's tests
(`Mustaverse.DEAL.Tests.EditMode`) without a scene. In a project that installs DEAL as a package, first
add `"testables": ["mustaverse.studio.deal"]` to `Packages/manifest.json`. `TESTING_GUIDE.md` says how
to write your own.

## Where to read next

- `BLOCKS.md` — every block, what it does, its fields.
- `PATTERN_SYSTEM_DESIGN.md` — patterns (same suit, same number, runs) and how cards are evaluated.
- `STATUS_SYSTEM_DESIGN.md` — lasting effects in detail.
- The samples' `README.md` files, and `Tests/EditMode/Samples/` (in-code examples of every extension seam).
