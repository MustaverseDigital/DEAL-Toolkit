# Pattern Evaluation System — Design

Replaces PHEval-based poker evaluation with a DEAL-native pattern evaluator.

**Wording rule:** DEAL framework code/APIs use **suit** and **number** (framework-neutral,
matches `GlobalEnum.PokerSuit` / `NumberTrait`). "Element" (= suit) and "Rune" (= number)
are pure the game layer design terms — they appear ONLY in the game layer (`Assets/AuraBattle/`):
display strings, localization keys, inspector labels of game-side SOs.

## Goals

1. No poker-rule limits: duplicate cards are first-class, hand size is unbounded (1–N), number range is data-driven (poker 1–13, a 3x3 table may use 1–9).
2. Three pattern axes, each producing a **stack count** so effects can scale per matching card:
   - **SuitMatch** — cards sharing one suit (former flush; e.g. "Element"). Stack = card count of that suit.
   - **NumberMatch** — cards sharing one number (former pair/trips/quads, unbounded; e.g. "Rune"). Stack = card count of that number.
   - **NumberChain** — longest consecutive number run (former straight, any length ≥ 2; e.g. "Rune Chain"). Stack = chain length in **distinct** numbers; `CardCount` additionally counts duplicates participating.
3. Deterministic, pure-function evaluation (anti-cheat replay via CommandLog requires it). No RNG, no engine-state reads inside the evaluator.
4. Transition safety: legacy `myRankCategory` / `myFlushSuit` keep being written (dual-write) so existing FSM assets, statuses, and UI survive until the balancing pass swaps them.

## DEAL Core (`Assets/DEAL/Core/Runtime/Utility/PatternUtility/`)

Namespace `DEAL.Pattern`.

```csharp
public enum PatternType
{
    SuitMatch   = 0,   // same suit (game display, e.g. Element)
    NumberMatch = 1,   // same number (game display, e.g. Rune)
    NumberChain = 2,   // consecutive numbers
}

[Serializable]
public struct PatternMatch
{
    public PatternType Type;
    public int Key;        // SuitMatch: (int)GlobalEnum.PokerSuit; NumberMatch: number; NumberChain: chain start number
    public int StackCount; // see goal 2
    public int CardCount;  // cards participating incl. duplicates (== StackCount except chains)
}

public class PatternResult
{
    public IReadOnlyList<PatternMatch> Matches;   // every match with StackCount >= 1 (chains: >= 2)
    public bool TryGetBest(PatternType type, out PatternMatch match); // highest StackCount of that type
    public bool TryGet(PatternType type, int key, out PatternMatch match);
    public string Serialize();                    // "S:1:4|N:7:3|C:3:5:6" — stable, ordered (see below)
    public static PatternResult Deserialize(string s);
}

public static class PatternEvaluator
{
    public static PatternResult Evaluate(IList<CardSO> cards);
    public static PatternResult Evaluate(IList<BaseCard> cards); // unwraps CardSO
}
```

### Semantics / determinism rules

- SuitMatch: one `PatternMatch` per suit present (Joker/None excluded). Duplicate cards count.
- NumberMatch: one `PatternMatch` per number present (number 0 = invalid, excluded).
- NumberChain: report the longest run of consecutive **distinct** numbers, length ≥ 2. `Key` = chain start (lowest number). `CardCount` = all cards whose number falls inside the chain. If several runs tie on length, report the one with the **lowest start number** (deterministic tiebreak). Only the longest chain is reported. No wrap-around (9→1 does not chain); a `wrap` option may come later as an evaluator flag, not a default.
- Match ordering inside `Matches` and `Serialize()`: by `Type` ascending, then `Key` ascending. Serialization format per entry: `S:{key}:{stack}` / `N:{key}:{stack}` / `C:{startKey}:{stack}:{cardCount}`, joined with `|`. Keys are ints (suit uses the `PokerSuit` int value) so renames never break saves/logs.
- Empty/null input → empty `Matches` (never null, never throws).

### CustomProperty contract

`CombineEvalScoreAction` (existing FSM action) gains a `PatternEvaluator` call and **dual-writes**:

| Property | Writer | Content |
|---|---|---|
| `myPatterns` | CombineEvalScoreAction | `PatternResult.Serialize()` string |
| `myRankCategory` | CombineEvalScoreAction (unchanged legacy) | poker category string via HandEvaluator |
| `myFlushSuit` | CombineEvalScoreAction (unchanged legacy) | suit name when whole hand is one suit |

Readers parse `myPatterns` with `PatternResult.Deserialize`. PHEval/HandEvaluator stays during transition; mark `HandEvaluator` with `[Obsolete("Pattern evaluation moving to DEAL.Pattern.PatternEvaluator — poker path kept for legacy FSM assets")]` is **not** done yet (too noisy while dual-writing); instead document deprecation here and in REFACTORING_ROADMAP.

### Modifier conditions (`Assets/DEAL/Core/Runtime/Modifier/`)

Follow `ModifierCondition` conventions (`Verify(ModifierTrait, ref List<BaseCard>)`). Each condition **filters `checkCards` down to the matching cards** on success, so downstream effects can count stacks from the card list (existing architecture — see how conditions mutate the buffer today).

- `SuitMatchCondition` — fields: `requiredSuit` (`GlobalEnum.PokerSuit`, `None` = any suit, pick the most-stacked), `minStack` (int, default 1). Verify: count cards per suit among `checkCards`; pass if best/required suit count ≥ minStack; filter buffer to those cards.
- `NumberMatchCondition` — fields: `requiredNumber` (int, 0 = any number, pick the most frequent; ties → lowest number), `minStack` (default 2). Same filter behavior.
- `NumberChainCondition` — fields: `minLength` (default 3). Uses `PatternEvaluator` on `checkCards`; pass if longest chain ≥ minLength; filter buffer to participating cards.

These evaluate the **card list they're handed** (selected/played cards), not engine state — keeps them usable in editor tests.

### Status trigger conditions (`Assets/DEAL/Core/Runtime/Status/Conditions/`)

Follow `StatusTriggerCondition` conventions (read holder CustomProperties like `HandRankCondition` does). All read `myPatterns`:

- `SuitStackCondition` — `requiredSuit`, `minStack`, `ComparisonOp`
- `NumberStackCondition` — `requiredNumber` (0 = best), `minStack`, `ComparisonOp`
- `ChainLengthCondition` — `minLength`, `ComparisonOp`

### Tests (`Assets/DEAL/Tests/EditMode/PatternEvaluatorTests.cs`)

Cover at minimum: per-axis counting with duplicates, chain tiebreak (lowest start), chain with duplicate numbers (`CardCount` > `StackCount`), no-chain hands, 1-card and 9+-card hands, number range 1–9 and 1–13, serialize→deserialize round-trip, ordering stability, empty input.

## Game layer (`Assets/AuraBattle/`)

### `PatternValueConfig` (SO, `the game layer's Pattern Value Config`)

Replaces `HandValueConfig` lookup for pattern-based scoring.

```csharp
public enum StackGrowth { Linear = 0, Exponential = 1 }

[Serializable] public class PatternValueEntry
{
    public PatternType patternType;
    public int minStack;            // entry applies from this stack count
    public int baseValue;           // ATK at minStack
    public int baseMultiplier;      // MULT at minStack
    public int valuePerStack;       // linear: +N per stack above min
    public float growthFactor;      // exponential: value *= factor per stack above min
    public StackGrowth growth;
}
```

`TryGetValues(PatternMatch match, out int baseValue, out int multiplier)` picks the highest-`minStack` entry of the matching type that the stack satisfies, then applies growth for stacks above `minStack`. Multiplier grows with the same curve, rounded down, min 1.

### `SetBasePatternValueAction` (FSM action, `the game layer's FSM/Action/Scoring`)

Mirror of `SetBaseHandValueAction`: reads `myPatterns` from the actor deck, asks `PatternValueConfig` for the best (baseValue, multiplier) across all matches, writes `BaseScore` / `Multiplier` CustomProperties, and writes a display string property `myPatternDisplay` (e.g. localization key + args `PATTERN_ELEMENT_STACK` `{ELEMENT}`, `{STACK}`). Old `SetBaseHandValueAction` untouched; FSM assets choose which action runs.

### Wording (Element / Rune — game layer ONLY)

- Enums stay (`GlobalEnum.PokerSuit`, `NumberTrait.number`) — serialized assets must not break. Element display names come from localization keys `ELEMENT_SPADE` etc.; rune display via `RUNE_{n}`.
- Game-layer (`Assets/AuraBattle/`) code and inspector labels may say Element/Rune. DEAL framework code never does — suit/number only.
- Localization keys appended to `Assets/Resources/Localization/client_strings.csv` (en + zh-TW columns, follow existing rows).

## Visual layering (hand > 5 cards, 3x3 table)

Current cap: Unity layers `view_01`–`view_09` + stencil materials, assigned in `GemCardDeck.SetupGemCards`. Requirement: player hand may exceed 5 (target 12) while the 3x3 table shows 9 — concurrent stencil views can exceed 9.

Approach (investigated, see GemCardDeck.cs): extend layer set `view_10`–`view_16` if TagManager has free slots; otherwise reuse stencil IDs across non-overlapping screen regions (hand vs table) since stencil ref supports 1–255 and the Unity layer is only needed for the per-card mask camera culling. Implementation must keep `onlyShowTopCard` pile behavior intact.

## Deferred (explicitly out of scope now)

- Balancing pass + FSM asset swap to `SetBasePatternValueAction`
- Tutorial rework
- PHEval removal
- Chain wrap-around option, grid/positional patterns (see roadmap notes)
