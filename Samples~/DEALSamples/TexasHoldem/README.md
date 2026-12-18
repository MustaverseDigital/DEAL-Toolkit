# Texas Hold'em

Four seats: you and three computer players. Blinds, four betting rounds (check, bet, call, raise,
fold) and a showdown with the best five of seven cards. One pot, shared on equal hands. The game ends
when a player is out of chips or after eight hands.

**What it shows:** betting rounds that end when everyone has matched the highest bet
(`BettingRoundOverCondition`), poker hand evaluation of seven cards (`CombineEvalScoreAction` with
`PokerEvalCounterSO`), a moving dealer button, and one rule added by the sample itself.

**How to open it:** import the samples (Package Manager → DEAL → Samples), run **Tools → DEAL → Project
Setup** once, then open `TexasHoldem/TexasHoldem.unity` and press Play.

**Blocks it uses** (from the framework; see `Documentation/BLOCKS.md`): `PlaceBetAction`,
`PayOutPotAction`, `BettingRoundOverCondition`, `CombineEvalScoreAction`, `DealPreAction`,
`DealPostAction`, `RecycleToTileAction`, `ChangePlayerAction`, `ChangeValueAction`, `ShowDialogAction`,
`WaitSecondsAction`, `CompareValueCondition`, `EndOfSystemLockCondition`, `WaitEventCondition`, and the
score counter `PokerEvalCounterSO`.

**Its own scripts** (`Scripts/`):
- `TableStakesAction` — a flow block: every hand is played for the shortest stack, so one pot is always
  enough (the framework's pay-out handles one pot, not side pots).
- `ShowdownHand` — a hand pile that shows other players' cards face down until the showdown.
- `SeatStatusLabel` — two lines of text beside a seat: chips, and where the player stands in the hand.

**Data:** `DataSO/` holds the deck, the flow and the game definition; the scene is a default table made
with **Tools → DEAL → New Table Scene**.
