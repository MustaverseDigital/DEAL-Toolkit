# Crazy Eights

Four seats: you and three computer players, 52 cards. Play a card that matches the top of the discard
pile by suit or number, or draw one. Eights are wild and let the player name a suit; special numbers
make the next player draw two, skip a seat or reverse the direction of play. The first player with an
empty hand wins.

**What it shows:** a whole turn-based card game made of framework blocks only — matching a pile's top
card, wild cards, a card that sends a flow signal (`RaiseFlowSignalEffect`) and a flow that branches on
it, reversing the turn order, computer players.

**How to open it:** import the samples (Package Manager → DEAL → Samples), run **Tools → DEAL → Project
Setup** once, then open `CrazyEights/CrazyEights.unity` and press Play.

**Blocks it uses** (all from the framework; see `Documentation/BLOCKS.md`): `DealPreAction`,
`DealPostAction`, `ChangePlayerAction`, `ReversePlayerOrderAction`, `ChangeValueAction`,
`ShowDialogAction`, `TriggerHandModifierAction`, `WaitSecondsAction`, `CompareCardWithPileTopCondition`,
`CheckDeckCountCondition`, `PlayerInputDoneCondition`, `EndOfSystemLockCondition`, `WaitEventCondition`,
and the card effect `RaiseFlowSignalEffect`.

**Its own scripts:** `Scripts/SuitToFollowLabel.cs` — a screen label that shows the suit named with an
eight. It changes no rule.

**Data:** `DataSO/` holds the cards, the flow (`States`, `Actions`, `Conditions`) and the game
definition; the scene is a default table made with **Tools → DEAL → New Table Scene**.
