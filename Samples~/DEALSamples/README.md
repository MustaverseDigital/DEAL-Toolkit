# DEAL samples

Import them from Package Manager → DEAL → Samples. Before opening a scene, run **Tools → DEAL → Project
Setup** once: it adds the text resources and the Input System package the scenes need.

| Sample | Folder | What it is |
|---|---|---|
| Crazy Eights | `CrazyEights/` | A whole four-seat game made of framework blocks. See its `README.md`. |
| Blackjack | `Blackjack/` | One player against the house, with bets. See its `README.md`. |
| Texas Hold'em | `TexasHoldem/` | Four seats, betting rounds and a showdown. See its `README.md`. |
| HighCard | `HighCard.unity` | Cards are dealt to a player side and a banker side; you pick which side wins and the flow tells you whether you were right. |
| CardChange | `CardChange.unity` | Deals a five-card board and shows a card changing its suit or number in place (`Scripts/CardSOChangeExample.cs` holds the buttons). |
| PatternEval | `PatternEval.unity` | Deals two cards and a five-card board and evaluates the pattern they make. |

The three small scenes are older than the default table and the block catalogue. Their flows are in
`DataSO/` (`*_FSM*.asset`, with the states, actions and conditions under `DataSO/FSM/`).

`Scripts/BaccaratRangeSumCounterSO.cs` is a score counter written for a sample: it sums a range of cards
modulo 10 (the baccarat hand value), to show that scoring can be replaced without changing the framework.

## LegacyCasino

`LegacyCasino/` holds what the samples share:

- `CommonSO/PokerCardSO/` — the 52 poker cards, and `CommonSO/BasicTileSO.asset`, a draw pile of all 52.
- `CommonSO/FSM_SO/` — flow actions, conditions and states from the framework's earlier casino games,
  used by the three small scenes.
- `Art/Poker/` — the 52 card faces.

Its name is historical: these used to live in the framework and moved to the samples in 2.0.0.
