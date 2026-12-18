# Build plan — format 1

A build plan is one JSON document that says everything a game's rules are made of: every card
source, every block with every field, every state, and how they connect. The plan executor
(`Core/Editor/BuildPlan/DealBuildPlanExecutor.cs`) turns it into assets, so nobody has to click
through inspectors to set a game up, and the same plan can be applied again after the design
changes.

`Documentation/BuildPlanExample/Blackjack.plan.json` is a complete plan to read: the Blackjack
sample's rules (betting, a score table, dialogs with options; 33 states and 33 transitions).

To open it and build the game from it:

1. Import the samples (**Package Manager → DEAL → Samples → Import**). The plan takes its 52 cards
   from the samples' `LegacyCasino/CommonSO/BasicTileSO`, named by its asset id (`"guid:…"`), so it
   finds them wherever the samples were imported.
2. **Tools ▸ DEAL ▸ Build Plan**, then open the plan file, or drag it in from the Project window.
   In an installed package it is at `Packages/mustaverse.studio.deal/Documentation/BuildPlanExample/`.
   The card shows no problems, and "Paid blocks: 0": the plan uses open blocks only.
3. **Apply**. The assets go to the output folder the card shows (`Assets/Blackjack/DataSO` unless you
   change it): the same shoe, flow, states, blocks and game definition as the Blackjack sample.
4. **Tools ▸ DEAL ▸ New Table Scene**: pick `Blackjack_GlobalInfo` from that folder, press **Build**,
   then press Play.

## What the executor does

| Call | Effect |
|---|---|
| `Check(json, options)` | Builds the whole plan in memory and reports every mistake. Nothing in the project changes. |
| `Apply(json, options)` | Runs the same check, then writes. A plan with any problem writes nothing. |
| `Restore(restorePoint)` | Puts the output folder back as it was before an apply. |

- **A file that already exists with the same type is updated in place.** It keeps its identity
  (GUID), so a scene or another asset that points at it still does. Re-applying a plan after the
  design changed does not break the table scene. The same goes for the parts inside a file.
- **The plan owns the files it writes, not the folder.** A file in the output folder that the plan
  does not mention is left alone and listed as a warning.
- **Restore point.** Before writing, the output folder is copied to
  `Library/DealBuildPlan/RestorePoints/<time>/`. The last ten are kept.
- **Every block gets its sentence.** The report has one step per asset with the block's own
  plain-language description as configured, so a person can read what the plan will make.

Batch mode: `-executeMethod Mustaverse.DEAL.EditorTools.BuildPlan.DealBuildPlanExecutor.ApplyBatch
-dealPlan <file> -dealPlanOut <folder>` (add `-dealPlanCheckOnly` to write nothing).

Three optional callbacks on `DealBuildPlanOptions` let a tool watch a run without changing it:
`Inspect(step, object)` once per asset when the check or the apply has built it (in a check the
object is a temporary copy, destroyed right after), `Written(step)` each time an apply has created
or updated a file or a part, and `Stage(name)` as an apply starts filling in values (`fields`),
checking the flow (`flow`) and saving (`save`).

## The plan card

**Tools ▸ DEAL ▸ Build Plan** opens a plan file, or takes one dragged in from the Project window, and
shows it as a card before anything is written:

- four numbers: new assets by kind, scenes (a plan makes none, and the card says so), existing files
  the apply would change, and paid-edition blocks used (told from the block catalogue,
  `Documentation/Catalog/blocks.json`);
- named values: the card takes the values a plan expects from outside from a named values file (one
  JSON object, name to value; `<name>.values.json` beside `<name>.plan.json` is picked up by
  itself). Names the plan uses and nobody gives are listed apart from the problems, and Apply stays
  off until they are given;
- the check's problems, one per line; Apply stays off while there is any;
- **Review items**: every asset, files that change first and marked, each with its values; for a
  changed file, each value from what it is on disk to what the plan makes;
- **Apply**: a restore point first, then one line per file as it is written (a line shows its asset in
  the Project window); an apply that stops half way lists what it already did and offers Restore,
  and is never tried again by itself;
- **Restore**: the restore point's time, and the executor's restore. Files in the output folder that
  changed after the apply are named first and the card waits for "Restore anyway".

`DealPlanCard` is a plain `VisualElement`, so another window can hold the same card.

## Sections

```jsonc
{
  "format": 1,
  "game": "CrazyEights",          // used for default names
  "summary": "…",                 // free text, not used by the executor
  "values": { … },                // named values, see below
  "assets": [ … ],                // blocks and any other data asset
  "decks": [ … ],                 // card sources
  "states": { … },                // state name → steps
  "flow": { … },                  // transitions
  "definition": { … }             // the game definition (seats, piles, card prefab, flow)
}
```

Line comments (`// …`) are allowed. An unknown section or key is a problem, not something silently
skipped: a typo must not turn into a missing rule.

### values

```json
"values": {
  "Current": { "type": "CurrentPlayer" },
  "DrawPile": { "type": "SystemTile", "specificIndex": [0] },
  "Top5": { "count": 5, "rule": "FromTop" },
  "GoalChips": 300
}
```

Anywhere else in the plan, the string `"$Current"` is replaced by a copy of that value. A value may
use other values. `"$$text"` is the literal text `$text`. The caller of the executor can hand in
values of its own; they replace the plan's (for example, constants a test reads).

### assets

```json
{ "id": "DrawPile_PickFive", "type": "DealPreAction",
  "fields": { "subjectActorParams": "$DrawPile", "cardChoice": "$Top5" } }
```

| Key | Meaning |
|---|---|
| `id` | How the rest of the plan refers to it. Unique in the plan. Also the file name unless `name` is given. |
| `type` | A block from the catalogue, or any other data type, by class name. The full name is only needed when two types share a name. |
| `name` | File name, when it has to differ from the id (two assets with one name in different folders). |
| `folder` | Sub-folder of the output folder. Default by kind: actions `Action`, conditions `Condition`, states `State`, card effects `Effect`, card traits `Trait`, cards `Cards`, anything else the root. `""` is the root. |
| `fields` | Field name → value. Fields left out keep the block's defaults. |
| `parts` | Objects stored inside this asset's file (a dialog's options). Each has `id`, `type`, `fields`; refer to one as `"ParentId/PartId"`. |

Field values:

| The field is | Write |
|---|---|
| a number, text, true/false | the JSON value |
| a choice (enum) | its name: `"FromTop"`. Several at once: `"SameSuit\|SameNumber"` |
| another asset | the id of something in this plan, or an existing asset: `"deal:Core/CommonSO/BasicDeckSO.asset"` (from the framework's folder), `"plan:../Shared/Deck.asset"` (from the plan's folder), `"asset:Assets/…"`, `"guid:…"`. `null` for none |
| a group of fields (who, which cards, a trait) | an object with those fields |
| a list | a JSON list |
| a position or colour | a list of 2, 3 or 4 numbers |

Only fields that are stored with the asset can be set. A field that does not exist, a value of the
wrong kind, a reference to the wrong kind of asset, or an id nothing defines is reported with the
asset's id, the field, and what would have been accepted.

### decks

```json
{ "id": "CrazyEights_DrawPile", "displayName": "Draw pile", "index": 0,
  "cardsFrom": "plan:../../LegacyCasino/CommonSO/BasicTileSO.asset",
  "copyCards": true, "cardFolder": "Cards", "cardName": "{suit}_{number:00}",
  "addTraits": [ { "numbers": [8], "name": "OnPlay", "trait": "OnPlay_NameSuit" } ] }
```

A deck is a card source filled from a template's cards. Without `copyCards` it uses the template's
own card assets as they are. With `copyCards` each card is copied into the output folder and can
be given extra traits, chosen by `numbers` and/or `suits`; the template is never changed.

### states

```json
"states": {
  "Setup": ["DrawPile_PickFive", "DrawPile_GiveToSeat0", "SetupPause"],
  "TurnStart": [],
  "Fight": { "entry": ["Spawn"], "exit": ["Cleanup"], "update": [] }
}
```

A list is the steps run on entering the state, in order. The same step may appear several times.

### flow

```json
"flow": { "id": "CrazyEights_Flow", "transitions": [
  { "from": "Setup", "if": ["PauseIsOver"], "then": "TurnStart" },
  { "from": "TurnStart", "if": ["HasPlayableCard"], "then": "Pick", "else": "Draw" },
  { "from": "Win" }
] }
```

The first transition's `from` is where the game starts. A state has one way out: a second
transition from the same state is a problem, because the flow only ever uses the first one it
finds. A state nothing leads to is a warning.

### definition

```json
"definition": { "id": "CrazyEights_GlobalInfo", "fields": {
  "GameName": "CrazyEights", "MaxPlayerCount": 4, "DeckPerPlayer": 1,
  "Tiles": ["CrazyEights_DrawPile"],
  "SystemDecks": ["deal:Core/CommonSO/BasicDeckSO.asset", "deal:Core/CommonSO/BasicDeckSO.asset"],
  "cardPrefabPath": "item_Card", "stateMachine": "CrazyEights_Flow" } }
```

## What format 1 does not cover

- **The table scene.** A plan makes the rules, not the screen. Build the scene with
  **Tools ▸ DEAL ▸ New Table Scene** (or `DealTableBuilder.Build` in code) on top of what the plan made.
- **Custom cards from nothing.** A deck starts from a template's cards; a plan cannot yet describe
  a card's suit, number and face from scratch.
- **Deleting.** An asset removed from a plan stays on disk and is reported, not deleted.
- **Game-specific code.** A plan can use any block that exists, including a game's own, but it
  cannot write a new one.
