# Pattern Evaluation System — Design

A DEAL-native pattern evaluator beside the PHEval-based poker evaluation.

**Wording rule:** DEAL code and APIs say **suit** and **number** (matching `GlobalEnum.PokerSuit` /
`NumberTrait`). A game that calls them something else (elements, runes) does so in its own display
strings and inspector labels only.

## Goals

1. No poker-rule limits: duplicate cards are first-class, hand size is unbounded (1–N), number range is data-driven (poker 1–13, a 3x3 table may use 1–9).
2. Three pattern axes, each producing a **stack count** so effects can scale per matching card:
   - **SuitMatch** — cards sharing one suit (former flush). Stack = card count of that suit.
   - **NumberMatch** — cards sharing one number (former pair/trips/quads, unbounded). Stack = card count of that number.
   - **NumberChain** — longest consecutive number run (former straight, any length ≥ 2). Stack = chain length in **distinct** numbers; `CardCount` additionally counts duplicates participating.
3. Deterministic, pure-function evaluation (anti-cheat replay via CommandLog requires it). No RNG, no engine-state reads inside the evaluator.
4. Transition safety: legacy `myRankCategory` / `myFlushSuit` keep being written (dual-write) so existing FSM assets, statuses, and UI survive until the balancing pass swaps them.

## DEAL Core (`Core/Runtime/Utility/PatternUtility/`)

Namespace `Mustaverse.DEAL.Pattern`.

```csharp
public enum PatternType
{
    SuitMatch   = 0,   // same suit (a game may display it as something else)
    NumberMatch = 1,   // same number (a game may display it as something else)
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

Readers parse `myPatterns` with `PatternResult.Deserialize`. The poker path (`HandEvaluator`, in the `Mustaverse.DEAL.Poker` assembly) stays alongside it for flows that read the poker category.

### Modifier conditions (`Core/Runtime/Modifier/`)

Follow `ModifierCondition` conventions (`Verify(ModifierTrait, ref List<BaseCard>)`). Each condition **filters `checkCards` down to the matching cards** on success, so downstream effects can count stacks from the card list (existing architecture — see how conditions mutate the buffer today).

- `SuitMatchCondition` — fields: `requiredSuit` (`GlobalEnum.PokerSuit`, `None` = any suit, pick the most-stacked), `minStack` (int, default 1). Verify: count cards per suit among `checkCards`; pass if best/required suit count ≥ minStack; filter buffer to those cards.
- `NumberMatchCondition` — fields: `requiredNumber` (int, 0 = any number, pick the most frequent; ties → lowest number), `minStack` (default 2). Same filter behavior.
- `NumberChainCondition` — fields: `minLength` (default 3). Uses `PatternEvaluator` on `checkCards`; pass if longest chain ≥ minLength; filter buffer to participating cards.

These evaluate the **card list they're handed** (selected/played cards), not engine state — keeps them usable in editor tests.

### Status trigger conditions (`Core/Runtime/Status/Conditions/`)

Follow `StatusTriggerCondition` conventions (read holder CustomProperties). All read `myPatterns`:

- `SuitMatchStatusCondition` — `requiredSuit`, `minStack`, `ComparisonOp`
- `NumberMatchStatusCondition` — `requiredNumber` (0 = best), `minStack`, `ComparisonOp`
- `NumberChainStatusCondition` — `minLength`, `ComparisonOp`

### Tests (`Tests/EditMode/PatternEvaluatorTests.cs`)

Cover at minimum: per-axis counting with duplicates, chain tiebreak (lowest start), chain with duplicate numbers (`CardCount` > `StackCount`), no-chain hands, 1-card and 9+-card hands, number range 1–9 and 1–13, serialize→deserialize round-trip, ordering stability, empty input.

## Not in scope yet

- A chain wrap-around option (9 → 1), and grid or position-based patterns.
