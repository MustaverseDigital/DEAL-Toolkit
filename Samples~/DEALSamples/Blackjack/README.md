# Blackjack

One player against the house. Bet, then hit, stand or double; the dealer draws to 17. Closest to 21
without going over takes the pot, and equal totals share it. The game ends when the player is out of
chips, reaches the goal, or the last hand has been played.

**What it shows:** chips as stored values moved by the betting blocks, a score counter that is a table
from card number to points with an ace counted as 11 or 1 (`NumberTableCounterSO`), and dialogs that
ask for a bet and a move.

**How to open it:** import the samples (Package Manager → DEAL → Samples), run **Tools → DEAL → Project
Setup** once, then open `Blackjack/Blackjack.unity` and press Play.

**Blocks it uses** (all from the framework; see `Documentation/BLOCKS.md`): `PlaceBetAction`,
`PayOutPotAction`, `DealPreAction`, `DealPostAction`, `RecycleToTileAction`, `ChangeValueAction`,
`ShowDialogAction`, `WaitSecondsAction`, `CompareScoreCondition`, `CompareValueCondition`,
`ScoreMatchesNumberCondition`, `CheckDeckCountCondition`, `EndOfSystemLockCondition`,
`WaitEventCondition`, and the score counter `NumberTableCounterSO`.

**Its own scripts:** none. Chips and the pot are shown with the framework's `ValueLabel`.

**Data:** `DataSO/` holds the shoe, the flow and the game definition; the scene is a default table made
with **Tools → DEAL → New Table Scene**.
