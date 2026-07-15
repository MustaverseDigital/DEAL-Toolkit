# DEAL Quickstart — Build a Card Game in a Day

Audience: a developer with zero DEAL knowledge and one day (game jam). This walks the shortest path from an empty scene to a playable turn loop, using only APIs that exist in `Assets/DEAL/`. Every menu path and signature below is taken from the actual source.

DEAL is a data-driven card-game engine: **ScriptableObjects describe content** (cards, decks, tiles, states, actions) and a small set of **runtime MonoBehaviours** (engine, table, decks, tiles) execute it. You build a game mostly by authoring assets, not by writing MonoBehaviours.

Namespaces: framework code is `DEAL.*`. Always log with `DealLogger`, never `Debug.Log` (see §10).

---

## 0. The 10,000-foot view

```
GlobalInfoSO  ──┐
                │  (bootstrap config)
DealEngine ─────┼──► builds Table, Decks, Tiles, Avatars
                │
ScriptableStateMachine ──► drives the turn loop
   ScriptableState (entry/exit/update ScriptableActions)
   StateTransition (ScriptableCondition[])
                │
Cards (CardSO + Traits) flow Tile → Deck/Hand → Play
                │
PatternEvaluator / HandEvaluator ──► evaluate played cards
ScorePipeline + GameCommand ──► mutate score (logged for replay)
StatusManager ──► buffs/debuffs across rounds
RNGProvider ──► seeded, deterministic randomness
```

---

## 1. Bootstrap: DealEngine + GlobalInfoSO

`DealEngine` is the singleton orchestrator. Access it with `DealEngine.Instance`.
File: `Assets/DEAL/Core/Runtime/Generic/DealEngine.cs`.

Create the bootstrap config asset:
**Create → DEAL/Data/Global Info** → `GlobalInfoSO`
(File: `Assets/DEAL/Core/Runtime/ScriptableObject/GlobalInfoSO.cs`)

Key fields to fill in:

```csharp
public string GameName;
public string AvatarPrefabPath;
public int MaxPlayerCount;
public int DeckPerPlayer;
public bool EnableLocalMultiplayer;
public TileSO[] Tiles;          // card pools (see §3)
public DeckSO[] SystemDecks;    // shared decks (board / discard)
public DeckSO[] PlayerDecks;    // per-player decks (hand)
public string cardPrefabPath;
public ScriptableStateMachine StateMachine; // the turn loop (see §5)
public bool NetworkMode;
```

Bootstrapping at runtime:

```csharp
DealEngine.Instance.InitTable();
DealEngine.Instance.StartGame();   // optional infoKey overload exists
```

Useful runtime accessors on `DealEngine.Instance`:

```csharp
GlobalInfoSO GlobalInfoSO { get; }
DealFSM StateMachineComponent { get; }
BaseTile[]  ActiveSystemTileArray { get; }
BaseDeck[]  ActiveSystemDeckArray { get; }
BaseDeck[][] PlayerDeckArray { get; }
BaseTable Table { get; }
Avatar LocalAvatar { get; }
void InitTable();
void StartGame(string infoKey = "");
void ClearGame();
// Multi-enemy registry:
IReadOnlyList<DEAL.Combatant.CombatantEntity> EnemyEntityArray { get; }
void RegisterEnemyEntity(DEAL.Combatant.CombatantEntity entity);
void ClearEnemyEntities();
```

`OnBeforeStartFSM()` is `protected virtual` — subclass `DealEngine` to wire up game-specific setup (the game layer does this in `AuraBattleDealEngine`: load level config, register enemies, init `CommandProcessor` / `StatusManager` / `RNGProvider`) before the FSM runs.

---

## 2. Define a card: CardSO + Traits

A card is a `CardSO` carrying a list of **Traits**.
**Create → DEAL/Data/Card** → `CardSO`
(File: `Assets/DEAL/Core/Runtime/ScriptableObject/CardSO.cs`)

```csharp
public int index;
public TraitInfoArray Traits;   // the card's traits
public Texture PortraitF;       // front art
public Texture PortraitB;       // back art
public bool IsSpecialCard;
// Convenience read-throughs computed from traits:
public GlobalEnum.PokerSuit Suit { get; }
public int Number { get; }
```

Traits live in `Assets/DEAL/Core/Runtime/CardTrait/`. The base is `Trait` (with a `TraitInfo` ScriptableObject wrapper). The built-in traits:

| Trait | What it carries | Key member |
|---|---|---|
| `NumberTrait` | the card's number (game display, e.g. Rune) | `int Number` |
| `SuitTrait` | the card's suit (game display, e.g. Element) | `GlobalEnum.PokerSuit Suit` |
| `PrefabTrait` | a GameObject to spawn for the card | `GameObject Prefab` |
| `ModifierTrait` | a conditional effect (see below) | `Conditions[]`, `Effects[]` |

`Trait` base (`CardTrait/Trait.cs`):

```csharp
public abstract class Trait
{
    public string Description { get; }   // LocalizedString-backed
    public bool IsStatic { get; }
}
```

### ModifierTrait — conditional effects

`ModifierTrait` (`CardTrait/ModifierTrait.cs`) is how a card "does something". It pairs `ModifierCondition[]` gates with `ModifierEffect[]` actions, with a trigger `Type`:

```csharp
public enum ModifierType { ApplyOnEndOfTurn, ApplyOnClick, ApplyBeforeEndOfTurn }

public ModifierType Type { get; }
public ModifierCondition[] Conditions { get; }
public ModifierEffect[] Effects { get; }
public int SelectionCount { get; }       // 0 = no manual target selection
public void ApplyEffects(BaseCard source, IEnumerable<BaseCard> applyTargets);
```

Write a condition by subclassing `ModifierCondition` (`Core/Runtime/Modifier/ModifierCondition.cs`):

```csharp
public abstract class ModifierCondition : ScriptableObject
{
    public virtual bool Verify(ModifierTrait modifierTrait, ref List<BaseCard> checkCards) => true;
}
```

> Convention: a condition that passes **filters `checkCards` down to the matching cards**, so effects can count them. The new pattern conditions (`SuitMatchCondition`, `NumberMatchCondition`, `NumberChainCondition`) do exactly this.

Write an effect by subclassing `ModifierEffect` (`Core/Runtime/Modifier/ModifierEffect.cs`):

```csharp
public abstract class ModifierEffect : ScriptableObject
{
    public EffectApplyType ApplyType { get; }  // OnHolderOnce / OnHolderPerCard / OnCard
    protected virtual void ApplyOnHolder(BaseCard source, CardHolder target) { }
    protected virtual void ApplyOnCard(BaseCard source, BaseCard target) { }
}
```

---

## 3. Card pools: TileSO (flat + weighted)

A **Tile** is a refillable card pool. `BaseTile` draws cards from it; when empty it repopulates from its `TileSO`.
**Create → DEAL/Data/Tile** → `TileSO`
(File: `Assets/DEAL/Core/Runtime/ScriptableObject/TileSO.cs`)

```csharp
public string displayName;
public string Label { get; }           // displayName, or filename if blank
public int Index;
public List<CardSO> CardPool;          // FlatList source (equal probability)
public TilePoolMode Pool_Mode;         // FlatList = 0 (default) | Weighted = 1
public List<WeightedCardEntry> WeightedCardPool; // Weighted source
```

`TilePoolMode` (`TilePoolMode.cs`): `FlatList = 0`, `Weighted = 1`. A `WeightedCardEntry` is `{ CardSO card; int weight; }` — higher weight draws more often. Switch `Pool_Mode` to `Weighted` in the Inspector and the custom editor shows the weighted list plus a Total Weight readout.

Runtime (`Core/Runtime/Component/BaseTile.cs`):

```csharp
public virtual void InitCardData(TileSO data);
public override BaseCard[] PickCards(CardChoice choice);
protected virtual void RepopulateCardPool();   // FlatList → copy CardPool; Weighted → weighted sample
public CardSO FindCardSO(CardSOJsonData cardData);
```

Weighted sampling uses `RNGProvider` when initialized (deterministic — see §8), else falls back to `UnityEngine.Random`.

---

## 4. Decks and tables

`CardHolder` (`Core/Runtime/Component/CardHolder.cs`) is the abstract base for anything that holds cards — tiles, decks, hands. It also implements `ICombatant`.

```csharp
public abstract class CardHolder : MonoBehaviour, ICombatant
{
    public int Index;
    public ActionActor Actor;
    public List<BaseCard> CardPickBuffer { get; }
    public abstract int GetHolderId();
    public abstract int GetSize();
    public abstract BaseCard[] PickCards(CardChoice choice);
    public virtual void TransferCard(BaseCard c, CardHolder newOwner);
    public virtual void TransferCards(IEnumerable<BaseCard> cards, CardHolder newOwner);
    public virtual void ClaimOwnership(BaseCard c);
    public virtual void ClearOwnership(BaseCard c);
}
```

`BaseDeck` (`Component/BaseDeck.cs`) is the runtime deck/hand:

```csharp
public virtual void InitDeck(DeckSO data);
public override BaseCard[] PickCards(CardChoice choice);
public virtual void TransferCard(BaseCard c, CardHolder newOwner);
public virtual void TransferCards(IEnumerable<BaseCard> cards, CardHolder newOwner);
```

Define decks as data:
**Create → DEAL/Data/Deck** → `DeckSO` (`displayName`, `index`, `List<CardSO> CardPool`).

`BaseTable` (`Component/BaseTable.cs`) owns table layout, player seats, and drives modifier-trait target selection. `DealEngine.Instance.Table` gives you the live table; `InitTable()` builds it from `GlobalInfoSO`.

> Card movement always goes through `TransferCard` / `ClaimOwnership` / `ClearOwnership` — these handle ownership, network sync, and hidden-card rules. Don't move cards by editing lists directly.

---

## 5. The turn loop: FSM

The turn loop is a ScriptableObject state machine. Three asset types compose it:

- **State machine** — **Create → DEAL/FSM/State Machine** → `ScriptableStateMachine` (`InitialState`, transitions).
- **States** — **Create → DEAL/FSM/State** → `ScriptableState` (each has entry / exit / update action lists).
- **Actions** — concrete `ScriptableAction` subclasses (one per asset).
- **Conditions** — concrete `ScriptableCondition` subclasses, used by transitions.

Bases (`Core/Runtime/ScriptableObject/FSM/`):

```csharp
public abstract class ScriptableAction : ScriptableObject {
    public abstract void Execute(DealFSM smc);
}
public abstract class ScriptableCondition : ScriptableObject {
    public abstract bool Verify(DealFSM smc);
}
public class ScriptableState : ScriptableObject {
    public void OnEnterState(DealFSM smc);
    public void OnUpdateState(DealFSM smc);
    public void OnExitState(DealFSM smc);
}
[Serializable] public struct StateTransition {
    public ScriptableState OriginState;
    public ScriptableCondition[] Conditions;
    public ScriptableState TrueState;   // taken when all conditions pass
    public ScriptableState FalseState;
}
public class ScriptableStateMachine : ScriptableObject {
    public ScriptableState InitialState { get; }
    public ScriptableState CheckTransitions(DealFSM smc, ScriptableState currentState);
}
```

There is a large library of ready-made actions under `Core/Runtime/ScriptableObject/FSM/Action/`, menued under `DEAL/FSM/Action/...` (subcategorized Deck / Player / Scoring / Status / Event / UI). Examples that exist:

- **DEAL/FSM/Action/Deck/Draw Post** (`DrawPostAction.cs`)
- **DEAL/FSM/Action/Player/Update Property Int** (`UpdatePlayerPropertyIntAction.cs`)

### Minimal turn loop

```
[Deal] ──► [PlayerInput] ──► [Evaluate] ──► [Score] ──► [EnemyTurn] ──► (loop to Deal)
                                                              │
                                                       [Win] / [Lose]
```

Author it as: one `ScriptableState` per node; populate each state's action list with the framework actions (draw cards, evaluate hand, run scoring, tick statuses); wire `StateTransition`s with conditions (e.g. a "player HP <= 0" `ScriptableCondition`) to branch into Win/Lose. The FSM runs via the `DealFSM` component (`DealEngine.Instance.StateMachineComponent`).

---

## 6. Evaluate played cards

Two evaluators live in `Core/Runtime/Utility/PatternUtility/`:

### PatternEvaluator (new — DEAL.Pattern)

The native evaluator analyses cards along three axes, each producing a **stack count** (see `Documentation/PATTERN_SYSTEM_DESIGN.md` and the `.kiro/specs/pattern-evaluation-rework/` spec). Framework APIs use suit/number wording; a game's layer maps suit → Element, number → Rune for display:

```csharp
namespace DEAL.Pattern;
public enum PatternType { SuitMatch = 0, NumberMatch = 1, NumberChain = 2 }

public static class PatternEvaluator {
    public static PatternResult Evaluate(IList<CardSO> cards);
    public static PatternResult Evaluate(IList<BaseCard> cards);
}

public class PatternResult {
    public IReadOnlyList<PatternMatch> Matches { get; }
    public bool TryGetBest(PatternType type, out PatternMatch match);
    public string Serialize();                     // stable, ordered string
    public static PatternResult Deserialize(string s);
}
```

It's a **pure function** (no RNG, no engine state) — supports duplicate cards, any hand size, any number range, and is safe to call from EditMode tests.

### HandEvaluator (legacy — poker, PHEval-backed)

Still present and callable during the transition (`HandEvaluator.cs`):

```csharp
public static int Eval(IList<CardSO> cardDatas);
public static int Eval(IList<BaseCard> cards);
public static string DescribeRankCategory(int rank);
public static int GetCategoryScore(int rank);
```

For a fresh jam game, prefer `PatternEvaluator`. `HandEvaluator` is legacy and slated for removal.

---

## 7. Scoring: ScorePipeline + Commands

All score mutations should be expressed as **commands** so they can be logged and replayed (anti-cheat / networking).

### ScorePipeline (`Core/Runtime/Scoring/`)

**Create → DEAL/Scoring/Score Pipeline** → `ScorePipeline` (an ordered list of `ScoreStage`s).

```csharp
public class ScorePipeline : ScriptableObject {
    public void Execute(ScoreContext context);
}
public abstract class ScoreStage : ScriptableObject {
    public abstract void Execute(ScoreContext context, List<GameCommand> commands);
}
public class ScoreContext {
    public CardHolder Owner; public DealFSM FSM;
    public IList<BaseCard> HandCards;
    public string RankCategory;
    public int BaseScore; public int Multiplier;
    public int RoundNumber;
    public int FinalScore => BaseScore * Multiplier;
}
```

Each stage reads the context and appends `GameCommand`s instead of mutating directly.

### Commands (`Core/Runtime/Command/`)

```csharp
public enum CommandType { ModifyProperty, TransferCard, DrawCard, DiscardCard,
                          RevealCard, ApplyStatus, RemoveStatus, IncrementCounter }

public readonly struct GameCommand {
    public static GameCommand ModifyProperty(int targetId, string key,
        NumberModifyType operation, int value, int sourceId);
    public static GameCommand IncrementCounter(string counterKey, int amount, int sourceId);
}

public class CommandProcessor : MonoBehaviour {
    public static CommandProcessor Instance { get; }
    public CommandLog Log { get; }
    public event Action<GameCommand> OnCommandExecuted;
    public GameCommand Execute(GameCommand command);
    public void ExecuteAll(IEnumerable<GameCommand> commands);
    public void Reset();
}

public class CommandLog {           // append-only, for replay/verification
    public int Count { get; }
    public IReadOnlyList<GameCommand> Entries { get; }
    public string Dump();
}
```

Final damage in a combat game is `BaseScore × Multiplier`; the pipeline produces the commands that set those properties.

---

## 8. Status effects (buffs/debuffs)

Statuses persist across rounds, stack, and fire at lifecycle phases. (`Core/Runtime/Status/`)

```csharp
public enum StatusTriggerPhase {
    OnRoundStart, OnRoundEnd, OnBeforeScore, OnAfterScore, OnCardPlayed,
    OnHandEvaluated, OnDiscard, Passive, OnPlayerTurnEnd, OnEnemyTurnEnd
}

public abstract class StatusSO : ScriptableObject {
    public int Duration { get; } public bool Stackable { get; }
    public StatusTriggerPhase TriggerPhase { get; }
    public bool ShouldTrigger(StatusContext ctx);
    public virtual void OnApply(StatusContext ctx, List<GameCommand> commands) { }
    public virtual void OnTrigger(StatusContext ctx, List<GameCommand> commands) { }
    public virtual void OnTick(StatusContext ctx) { }
    public virtual void OnExpire(StatusContext ctx, List<GameCommand> commands) { }
}

public class StatusManager : MonoBehaviour {
    public static StatusManager Instance { get; }
    public IReadOnlyList<StatusInstance> ActiveStatuses { get; }
    public StatusInstance AddStatus(StatusSO effect, CardSO sourceCardSO,
        BaseCard sourceCard, ICombatant target, int stacks = 1);
    public void RemoveStatus(StatusInstance instance);
    public void TriggerStatuses(StatusTriggerPhase phase);
    // UI events: OnStatusApplied / OnStatusRemoved / OnStatusStacked
    //            OnStatusRefreshed / OnStatusTicked
}
```

To use: subclass `StatusSO`, override `OnTrigger` (emit `GameCommand`s), add it via `StatusManager.Instance.AddStatus(...)`, and have an FSM `ProcessStatusAction` call `TriggerStatuses(phase)` at the right lifecycle point. Statuses are keyed by `(CardSO, owner)`.

---

## 9. Seeded RNG

All randomness must go through the seeded provider so replays and networked sessions match. (`Core/Runtime/Utility/`)

```csharp
public static class RNGProvider {
    public static SeededRNG Instance { get; }
    public static bool IsInitialized { get; }
    public static void Initialize(int seed);
    public static void InitializeWithTimeSeed();
    public static void Reset();
}

public class SeededRNG {
    public int Seed { get; }
    public int   Range(int min, int max);
    public float Range(float min, float max);
    public float Value();
    public void  Shuffle<T>(IList<T> list);
    public T     Pick<T>(IList<T> list);
    public List<T> PickMultiple<T>(IList<T> list, int count);
}
```

Initialize once at battle start: `RNGProvider.Initialize(serverSeed)`. Then use `RNGProvider.Instance.Range / Shuffle / Pick`. Guard with `RNGProvider.IsInitialized` and fall back to `UnityEngine.Random` only when uninitialized (the framework's tile sampling already does this).

---

## 10. Logging rules

Never call `Debug.Log`. Use `DealLogger` (`Core/Runtime/Utility/DealLogger.cs`):

```csharp
DealLogger.Log(LogCategory.Card, "Drew 3 cards");
DealLogger.LogWarning(LogCategory.FSM, "No transition matched");
DealLogger.LogError(LogCategory.Serialization, "Bad token");

if (DealLogger.IsEnabled(LogCategory.Performance)) {
    DealLogger.Log(LogCategory.Performance, ExpensiveToBuildString());
}
```

`Log` / `LogWarning` are stripped outside `UNITY_EDITOR` / `DEVELOPMENT_BUILD` / `DEAL_LOGGING` (cheap in release); `LogError` always runs. Guard expensive message construction with `IsEnabled` to avoid allocating filtered-out strings.

`LogCategory` is a `[Flags]` enum: `UI, FSM, Card, Deck, Avatar, Event, Animation, Network, Serialization, GameLogic, Input, Audio, Localization, Tutorial, Performance, All`. Enable categories via `DealLogger.Config`.

---

## 11. Tests

EditMode tests live in `Assets/DEAL/Tests/EditMode/` (assembly `Mustaverse.DEAL.Tests.EditMode`). Existing suites:

- `SeededRNGTests.cs` — determinism of the RNG
- `CommandSystemTests.cs` — command execution + log
- `ScorePipelineTests.cs` — pipeline staging
- `StatusSystemTests.cs` — status lifecycle / stacking
- `WeightedTilePoolTests.cs` — weighted sampling
- `PatternEvaluatorTests.cs` — pattern evaluation correctness (per-axis counting, chain tiebreak, round-trip serialization)

Run them: **Window → General → Test Runner → EditMode → Run All**.

Pure-function systems (`PatternEvaluator`, `SeededRNG`, command/score logic) are directly unit-testable without a scene — keep your own game logic equally pure where you can.

---

## One-day checklist

1. Create a `GlobalInfoSO`, point `DealEngine` at it.
2. Author a handful of `CardSO`s with `NumberTrait` + `SuitTrait`.
3. Put them in a `TileSO` pool (flat to start) and a `DeckSO`.
4. Build a `ScriptableStateMachine`: Deal → Input → Evaluate → Score → EnemyTurn → loop, plus Win/Lose.
5. Use existing `DEAL/FSM/Action/...` assets for draw / evaluate / score / tick-status steps.
6. Evaluate with `PatternEvaluator`; score through a `ScorePipeline` emitting `GameCommand`s.
7. `RNGProvider.Initialize(seed)` at start; everything random goes through it.
8. Log with `DealLogger`; run the EditMode tests.

For deeper design, read `Documentation/PATTERN_SYSTEM_DESIGN.md`, `Documentation/STATUS_SYSTEM_DESIGN.md`, and `Documentation/REFACTORING_ROADMAP.md`.
