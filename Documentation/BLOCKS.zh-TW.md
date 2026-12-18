# DEAL 積木目錄

> 這份文件是從程式碼自動產生的，請不要手動修改。要改說明，就改該積木類別上的 `[DealBlock]`，再重新匯出。

共 74 種可以建立的積木，依「想做什麼」分組。每一種積木都是一個資產：在 Project 視窗按右鍵 ▸ Create，照「建立選單」的路徑建立，再填欄位。

## 準備牌局

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `ReshuffleSourceAction` | 流程動作 | 重整一個牌源（例如抽牌堆）：清除目前的選取，牌源設成重整時洗牌就重新洗牌；不會移動任何牌。 | DEAL ▸ FSM ▸ Action ▸ Deck ▸ Reshuffle Source | `actorIndex` |

## 發牌與抽牌

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `DealPostAction` | 流程動作 | 把 DealPreAction 選好的牌移走：從給牌方移到一個接收牌堆（手牌、桌面、棄牌堆），抽牌時方向相反，也可以一次分給多個牌堆。<br>注意：成對使用的後半：DealPreAction 負責挑牌，這個負責移牌。「給出去」和「拿過來」會通知畫面播放每張牌的動畫；「分給多個」不會逐張通知。 | DEAL ▸ FSM ▸ Action ▸ Deck ▸ Deal Post | `mode`: Give To Target: subject's pile → target pile. Take From Target: target pile → subject's pile (a draw). Split Among Targets: subject's pile → the piles in Targets.<br>`subjectActorParams`<br>`targetActorParams`: Give / Take only: the other pile.<br>`ActionType`: Give / Take only: name of the cue the screen gets for each card.<br>`targets`: Split Among Targets only: each receiving pile and how many cards it gets. |
| `DealPreAction` | 流程動作 | 決定哪些牌要離開牌堆：最上面 N 張、隨機、全部或親手挑，挑自己的牌堆或別的牌堆皆可；之後由 DealPostAction 移牌。<br>注意：成對使用的前半：後面接 DealPostAction 來移牌。從別的牌堆挑牌時，DealPostAction 要設成「從目標拿過來」，兩邊的對象填一樣。 | DEAL ▸ FSM ▸ Action ▸ Deck ▸ Deal Pre | `subjectActorParams`: Who chooses. Without Pick From Another Pile, the cards also come from this side's pile.<br>`cardChoice`<br>`pickFromAnotherPile`: On: the chooser picks out of the pile below instead of their own, e.g. the draw pile or an opponent's hand.<br>`targetActorParams`: Pick From Another Pile only: the pile the cards are picked out of. |

## 移牌、棄牌、回收

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `ClearDeckAction` | 流程動作 | 移除指定牌堆裡的所有牌，由 actor 欄位選擇清空誰的牌堆或哪個系統牌區。<br>注意：牌會被刪除，不是移到棄牌堆。 | DEAL ▸ FSM ▸ Action ▸ Deck ▸ Clear Deck | `actorParams` |
| `RecycleToTileAction` | 流程動作 | 把指定牌堆的牌收回牌源，之後可以再抽到；可選擇收回後重新洗牌，也可以把最新的幾張留在原地。 | DEAL ▸ FSM ▸ Action ▸ Deck ▸ Recycle To Tile | `sourceDeckParams`<br>`targetTileIndex`<br>`shuffleAfterRecycle`<br>`keepNewest`: How many of the newest cards stay on each pile. 1 keeps the top card of a discard pile in play. |

## 回合與流程

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `RaiseFlowSignalEffect` | 卡片效果 | 卡片效果發動時送出一個指定名稱的流程訊號（可帶一個數字），讓流程分岔去做額外的步驟，例如讓下一位玩家抽牌。<br>注意：搭配同名的 WaitEventCondition，放在結算這張牌的狀態離開時的轉換上：成立的那一邊去做額外的步驟。數字會以訊號名稱存在送出訊號的玩家牌堆上。 | DEAL ▸ Modifier ▸ Effect ▸ Raise Flow Signal | `applyType`<br>`signalName`: Name of the signal. A WaitEventCondition with the same name reacts to it.<br>`value`: A number that travels with the signal, e.g. how many cards the next player draws. |
| `ChangePlayerAction` | 流程動作 | 把回合交給另一位玩家，由 actor 欄位指定誰成為當前玩家（下一位、上一位、指定座位等）。 | DEAL ▸ FSM ▸ Action ▸ Player ▸ Change Player | `actor` |
| `ReversePlayerOrderAction` | 流程動作 | 反轉出牌方向：「下一位」與「上一位」互換，直到再次反轉為止。<br>注意：只有兩位玩家時，回合仍然交給另一位。用重新開始啟動的新一局會回到原本的方向。 | DEAL ▸ FSM ▸ Action ▸ Player ▸ Reverse Player Order | — |
| `SendFlowSignalAction` | 流程動作 | 送出一個指定名稱的流程訊號（可附一段文字），由同名的 WaitEventCondition 或內建處理接收。<br>注意：搭配同名的 WaitEventCondition 使用。要從卡片送出同樣的訊號請用 RaiseFlowSignalEffect。 | DEAL ▸ FSM ▸ Action ▸ Event ▸ Send Flow Signal | `eventName`<br>`text`: Optional text sent along with the signal. |
| `SetSystemLockAction` | 流程動作 | 手動開啟或關閉系統等待鎖；鎖開著時 EndOfSystemLockCondition 不會成立。<br>注意：鎖關閉後 EndOfSystemLockCondition 才會成立。 | DEAL ▸ FSM ▸ Action ▸ Event ▸ Set System Lock | `locked`: On: the flow waits at transitions that check EndOfSystemLockCondition. Off: it may go on. |
| `WaitSecondsAction` | 流程動作 | 讓遊戲流程暫停指定秒數，前提是下一個轉換有檢查 EndOfSystemLockCondition；畫面上不會顯示倒數。<br>注意：在離開這個狀態的轉換上搭配 EndOfSystemLockCondition。 | DEAL ▸ FSM ▸ Action ▸ Event ▸ Wait Seconds | `countDown` |
| `EndOfSystemLockCondition` | 流程條件 | 系統等待鎖（一開始是鎖上的）已解除時成立：計時結束、移動的牌排好了，或有動作、訊號把它解開。 | DEAL ▸ FSM ▸ Condition ▸ End Of System Lock | — |
| `PlayerInputDoneCondition` | 流程條件 | 沒有人還在選牌、也沒有對話框在等回答時成立；不代表回合已經換到下一位玩家。 | DEAL ▸ FSM ▸ Condition ▸ Player Input Done | — |
| `WaitEventCondition` | 流程條件 | 指定名稱的訊號（例如對話框的回答或流程訊號）送到後成立，可設成任何人送來即可，或每位指定玩家都要送；訊號隨即被用掉。 | DEAL ▸ FSM ▸ Condition ▸ Wait Event | `eventName`<br>`from`: Anyone: one signal is enough. Every Chosen Player: each of the players below has to send it, e.g. all of them answering a dialog.<br>`targetActorParams`: Every Chosen Player only: the players who all have to send the signal. |

## 讓玩家做決定

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `ShowDialogAction` | 流程動作 | 對指定玩家開啟對話框（確認、單選、滑桿、下拉或限時），並把回答存在玩家身上。<br>注意：搭配 WaitEventCondition 使用，名稱填回呼名稱；要等多位玩家都回答時，把它設成「每位指定玩家」。 | DEAL ▸ FSM ▸ Action ▸ UI ▸ Show Dialog | `targetActorParams`<br>`dialogType`<br>`dialogKey`<br>`callbackActionName`<br>`displayText`<br>`dialogPropertiesArray` |

## 判定與比較

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `ChanceCondition` | 卡片條件 | 以指定的百分比機率成立；用遊戲的種子亂數擲骰，重播時結果相同。<br>注意：預覽時不會擲骰，預覽會把這個效果標成事先無法得知。 | DEAL ▸ Modifier ▸ Condition ▸ Chance | `percent` |
| `CheckCardCountCondition` | 卡片條件 | 檢查的牌張數與門檻的比較成立時成立，例如出牌不超過 3 張。 | DEAL ▸ Modifier ▸ Condition ▸ Card Count | `comparison`<br>`count` |
| `CompositePatternCondition` | 卡片條件 | 讀玩家最近一次評估的整手牌型，不是這個特性自己檢查的牌：同花色、同點數、連號的需求符合時成立，可設全部或任一，也可反向。 | DEAL ▸ Modifier ▸ Condition ▸ Composite Pattern | `combine`: All = every requirement must hold (AND). Any = at least one holds (OR).<br>`invert`: Invert the final result. Combine=Any + Invert = "none of these patterns" (the High Card gate).<br>`requirements` |
| `NumberChainCondition` | 卡片條件 | 只看交給這個特性的牌：裡面有達到指定長度的連號時成立，並把效果的目標縮小成連號裡的牌。 | DEAL ▸ Modifier ▸ Condition ▸ Number Chain | `minLength`: Minimum chain length (distinct consecutive numbers) for the condition to pass. |
| `NumberMatchCondition` | 卡片條件 | 只看交給這個特性的牌：同一點數（指定的，或張數最多的）達到所需張數時成立，並把效果的目標縮小成這些牌。 | DEAL ▸ Modifier ▸ Condition ▸ Number Match | `requiredNumber`: Required number. 0 = any number — picks the most frequent (ties → lowest number).<br>`minStack`: Minimum number of cards sharing the number for the condition to pass. |
| `SiblingTraitFiredCondition` | 卡片條件 | 看同一張卡上排在前面的特性這次有沒有觸發：主特性有觸發、沒觸發，或任一其他特性有觸發。 | DEAL ▸ Modifier ▸ Condition ▸ Sibling Trait Fired | `mode`<br>`minCount`: AnyOtherFired:至少要有幾個其他特性觸發。 |
| `SuitMatchCondition` | 卡片條件 | 只看交給這個特性的牌：同一花色（指定的，或張數最多的）達到所需張數時成立，也可要求每一張都同花色；並把效果的目標縮小成這些牌。 | DEAL ▸ Modifier ▸ Condition ▸ Suit Match | `requiredSuit`: Required suit. None = any suit — picks the most-stacked.<br>`minStack`: Minimum number of cards sharing the suit for the condition to pass.<br>`everyCardMustMatch`: On: every card handed in has to be of that suit (a card with no suit, such as a joker, fails). Replaces the former All Same Suit condition. |
| `NumberChainStatusCondition` | 狀態觸發條件 | 狀態用：擁有者評估的那手牌裡最長的連號長度與門檻比較成立時成立。 | DEAL ▸ Status ▸ Condition ▸ Number Chain | `minLength`: Chain-length threshold compared against the longest number chain.<br>`comparison` |
| `NumberMatchStatusCondition` | 狀態觸發條件 | 狀態用：擁有者評估的那手牌裡，同一點數（指定的，或張數最多的）的張數與門檻比較成立時成立。 | DEAL ▸ Status ▸ Condition ▸ Number Match | `requiredNumber`: Number to inspect. 0 = use the best (most-stacked) number.<br>`minStack`: Stack threshold compared against the number's card count.<br>`comparison` |
| `SuitMatchStatusCondition` | 狀態觸發條件 | 狀態用：擁有者評估的那手牌裡，同一花色（指定的，或張數最多的）的張數與門檻比較成立時成立。 | DEAL ▸ Status ▸ Condition ▸ Suit Match | `requiredSuit`: Suit to inspect. None = use the best (most-stacked) suit.<br>`minStack`: Stack threshold compared against the suit's card count.<br>`comparison` |
| `CombineEvalScoreAction` | 流程動作 | 合併主牌區與其他牌區的牌，以指定的計分方式評估這一手，存下分數與圖案；計分方式是撲克牌型時，名次與牌型才有意義。 | DEAL ▸ FSM ▸ Action ▸ Scoring ▸ Combine Eval Score | `main`<br>`candidates`<br>`subjectCounter`<br>`subjectCounterParams`<br>`propertyName`<br>`useSeparatePropertyOwner`: When true, write CombinedScore / myRank / myRankCategory / myFlushSuit to the holder resolved from propertyOwnerActor instead of mainDeck. Use to keep card source on a community pool while routing scoring scratch onto LocalPlayer.<br>`propertyOwnerActor` |
| `CheckDeckCountCondition` | 流程條件 | 所有指定牌堆的張數都剛好等於設定值時成立。 | DEAL ▸ FSM ▸ Condition ▸ Check Deck Count | `subjectActorParams`<br>`count` |
| `CompareCardWithPileTopCondition` | 流程條件 | 指定玩家挑的牌（或他牌堆裡任一張）能接在某個牌堆最上面那張牌上時成立：同花色、同點數、較大或較小，依勾選而定。<br>注意：把範圍設成整個牌堆、搭配「任一張」，就是在問「這位玩家有沒有牌可出」。「永遠可出的點數」就是萬用牌。玩家指定的花色可以取代最上面那張牌的花色。 | DEAL ▸ FSM ▸ Condition ▸ Compare Card With Pile Top | `subjectActorParams`: Whose cards are checked.<br>`subjectCheckScale`: Current Buffer: the cards the player has picked. Whole Deck: every card in the pile.<br>`subjectScope`: Every Card: all checked cards must match. Any Card: one match is enough.<br>`pileActorParams`: The pile the cards would be played onto.<br>`pileEnd`: Last Placed: the most recently added card (discard pile). Draw Side: the card a draw from the top would take.<br>`matchRules`: Tick every way a card may match. One of them is enough.<br>`rankCounter`: Optional. Higher / lower compare with this counter's value of each card instead of the printed number, e.g. a number table that puts the ace on top.<br>`alwaysPlayableNumbers`: Card numbers that may always be played, whatever is on the pile (the 8 in crazy eights).<br>`passWhenPileEmpty`: What an empty pile answers: true lets any card start the pile.<br>`suitOverrideActorParams`: Optional. The player or pile that carries a named suit. Leave the key empty to always follow the top card.<br>`suitOverrideKey`: Name of a whole-number value holding the suit to follow (0 spade, 1 heart, 2 diamond, 3 club). A negative or missing value means: follow the top card. |
| `CompareScoreCondition` | 流程條件 | 一方的牌分與另一方（或每一個指定牌堆）的牌分比較（大於、小於、等於）成立時成立；雙方的計分方式與取牌範圍各自設定。<br>注意：選「每一個指定牌堆」時不會和自己的牌堆比，所以「比每位玩家都大」才有可能成立。 | DEAL ▸ FSM ▸ Condition ▸ Compare Score | `subjectActorParams`<br>`subjectCheckScale`<br>`subjectCounter`<br>`subjectCounterParams`<br>`compareType`<br>`control`: First Pile: compare with the other side's first pile. Every Chosen Pile: the comparison has to hold against each pile of the other side (the first side's own pile is left out).<br>`controlActorParams`<br>`controlCheckScale`<br>`controlCounter`<br>`controlCounterParams` |
| `ScoreMatchesNumberCondition` | 流程條件 | 牌分對上固定的目標數字時成立：任何一組規則通過即可，一組通過是指組內每條規則的牌分與各自的數字比較都成立。 | DEAL ▸ FSM ▸ Condition ▸ Score Matches Number | `ruleSets` |

## 計分

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `AmplifyPrimaryEffect` | 卡片效果 | 把這張卡的主特性這次對指定分數加上的量，再額外加上一個百分比。 | 付費版 | — |
| `ModifyScoreOnHolderEffect` | 卡片效果 | 改變持牌者的指定分數：加、減、乘、除、設定，或乘上千分比倍率（1500 = ×1.5）。 | DEAL ▸ Modifier ▸ Effect ▸ Modify Score On Holder | `applyType`<br>`scoreKey`<br>`scoreOperation`<br>`scoreValue`<br>`displayColor` |
| `PrimaryEngineEffect` | 卡片效果 | 在主特性結算前強化它：指定種類的產出數值變大、狀態多疊幾層，或多選幾個目標。 | 付費版 | — |
| `RetriggerTraitEffect` | 卡片效果 | 讓這張卡這次已經觸發的主特性再結算指定次數。 | 付費版 | — |
| `AwardPointToWinnerAction` | 流程動作 | 比較雙方的一個儲存數值或牌分，把較大（或較小）那方的計數加 1，平手時雙方各加 1；這是給分的動作，不是判斷條件。 | DEAL ▸ FSM ▸ Action ▸ Scoring ▸ Award Point To Winner | `compare`: Stored Value: compare one stored whole number on each side. Card Score: compare each side's cards, scored by a counter.<br>`subjectActorParams`<br>`subjectPropertyName`: Stored Value only: name of the first side's value.<br>`subjectCheckScale`: Card Score only: which of the first side's cards are scored, and how.<br>`subjectCounter`<br>`subjectCounterParams`<br>`compareType`<br>`controlActorParams`<br>`controlPropertyName`: Stored Value only: name of the second side's value.<br>`controlCheckScale`: Card Score only: which of the second side's cards are scored, and how.<br>`controlCounter`<br>`controlCounterParams`<br>`outputPropertyName`: Name of the tally that gets the point. A tally that does not exist yet starts at 0. |
| `TriggerHandModifierAction` | 流程動作 | 依指定的時機結算手牌中選定卡片的特性，條件成立的效果都會套用。 | DEAL ▸ FSM ▸ Action ▸ Scoring ▸ Trigger Hand Modifier | `modifierHandParams`<br>`modifierCardChoice`<br>`modifierType`<br>`targetHandParams` |
| `GivenMinusSumNumberCounterSO` | 計分方式 | 從起始數字減去牌的總和，用於倒數式計分；起始數字取自使用它的積木的第一個計分參數。 | DEAL ▸ Scoring ▸ Counter ▸ Given Minus Sum Number | — |
| `MaxCounterSO` | 計分方式 | 取單張最高的分數。 | DEAL ▸ Scoring ▸ Counter ▸ Max | — |
| `MinCounterSO` | 計分方式 | 取單張最低的分數。 | DEAL ▸ Scoring ▸ Counter ▸ Min | — |
| `NumberTableCounterSO` | 計分方式 | 依「點數 → 分數」的對照表把牌加總；某個點數可以有第二個分數，總和會超過上限時改用它，例如 A 算 11 或 1。<br>注意：對照表裡沒有的點數，分數就是點數本身。上限填 0 時不會使用第二個分數。 | DEAL ▸ Scoring ▸ Counter ▸ Number Table | `numberTraitName`: Name of the number trait on the cards. The standard deck uses PokerNumber.<br>`table`: One row per card number that is not simply worth its own number.<br>`limit`: The total the second values try to stay within (21 for twenty-one). 0 = never use second values. |
| `PokerEvalCounterSO` | 計分方式 | 以傳統撲克牌型為一手牌評分，數字越小牌越大。 | DEAL ▸ Poker ▸ Poker Eval Counter | — |
| `SumNumberCounterSO` | 計分方式 | 把每張牌的分數加總。最常用的計分方式。 | DEAL ▸ Scoring ▸ Counter ▸ Sum Number | — |

## 下注與籌碼

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `PayOutPotAction` | 流程動作 | 把底池清空付給贏家：列出的每一位，或只付給其中某個數值最好的那幾位；贏家不只一位時平分。<br>注意：分不盡的籌碼依序各給排在前面的贏家一個。已棄牌或已淘汰的玩家不會分到。只處理一個底池，不含全下時的邊池。 | DEAL ▸ FSM ▸ Action ▸ Betting ▸ Pay Out Pot | `pot`: The pile that holds the pot.<br>`potProperty`: Name of the whole-number value on that pile that holds the pot.<br>`candidates`: Who can be paid. One row may name several, e.g. every player; list two rows to share a pot between a player and the house.<br>`chipsProperty`: Name of the whole-number value that holds a winner's chips.<br>`winners`: Everyone Listed: all of them win. Highest / Lowest Value: only the best of them win.<br>`rankProperty`: Highest / Lowest Value: name of the value that is compared, e.g. a hand score stored earlier.<br>`foldedProperty`: Optional. Anyone whose value of this name is 1 or more has folded and is left out. |
| `PlaceBetAction` | 流程動作 | 一步把籌碼從下注者移到底池，付出的不會超過持有的：手填的數量、某個儲存的數量、跟到最高注額，或全下。<br>注意：數值積木也能這邊減、那邊加，但要分兩步，而且沒有上限。籌碼、底池和每個人這一輪已下的注都是整數數值，由欄位指定名稱。加注就是先跟注、再下一次注。新的一輪開始時，要把每個人已下的注設回 0。 | DEAL ▸ FSM ▸ Action ▸ Betting ▸ Place Bet | `bettor`: Who pays. When this names several, each of them pays the amount (an ante).<br>`chipsProperty`: Name of the whole-number value that holds the bettor's chips.<br>`pot`: The pile that holds the pot.<br>`potProperty`: Name of the whole-number value on that pile that holds the pot.<br>`betProperty`: Name of the value on the bettor that adds up what they have put in this round. Leave empty to not keep count; Match Highest Bet and the round-over condition need it.<br>`amount`: How much is bet. Whatever the answer, it stops at what the bettor holds.<br>`fixedAmount`: Fixed: the number of chips.<br>`amountFrom`: Stored Value: whose value holds the amount.<br>`amountProperty`: Stored Value: name of the value, e.g. the callback name of the dialog that asked for the bet.<br>`matchAgainst`: Match Highest Bet: whose bets are looked at to find the highest. Usually every player. |
| `BettingRoundOverCondition` | 流程條件 | 這一輪下注沒有人還欠注時成立：一次看所有玩家，還在局內的每一位都已跟到最高注額、已全下，或已棄牌。<br>注意：放在玩家行動之後的轉換上：成立的那一邊進下一步，不成立的那一邊把回合交給下一位。填上「已行動」的數值名稱，還沒有人下注的那一輪才不會在每個人都輪到之前就結束。 | DEAL ▸ FSM ▸ Condition ▸ Betting Round Over | `players`: Whose bets are looked at. Usually every player.<br>`betProperty`: Name of the value that adds up what a player has put in this round (the one PlaceBetAction keeps).<br>`chipsProperty`: Name of the value that holds a player's chips. A player with none left is all in.<br>`foldedProperty`: Optional. A player whose value of this name is 1 or more has folded.<br>`actedProperty`: Optional. A player whose value of this name is 1 or more has had a turn this round. Leave empty to not require it. |

## 改變牌面

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `CardModificationEffect` | 卡片效果 | 改變目標牌：設定花色，或把點數加減，可選擇超過範圍時循環。 | DEAL ▸ Modifier ▸ Effect ▸ Card Modification | `applyType`<br>`modificationType`<br>`targetSuit`<br>`numberModification`<br>`wrapAroundNumbers`<br>`showChangeLog`<br>`useConditionalSuit`<br>`sourceSuit` |
| `TargetSpreadEffect` | 卡片效果 | 卡片的點擊能力選好目標牌時，同一個牌堆裡相鄰指定格數內的牌也一起算進去。 | 付費版 | — |

## 持續狀態

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `BattleCounterCondition` | 卡片條件 | 卡片特性用：指定的戰鬥計數（已打回合數、棄牌數等）與門檻比較成立時成立，也可設成每第 N 次。 | DEAL ▸ Modifier ▸ Condition ▸ Battle Counter | `counterKey`<br>`modulo`: > 1 時先對計數取餘數再比較(週期性觸發)。<br>`comparison`<br>`threshold` |
| `ApplyStatusEffect` | 卡片效果 | 給持牌者或指定對象加上一個持續狀態，可設起始層數。 | DEAL ▸ Modifier ▸ Effect ▸ Apply Status | `applyType`<br>`statusEffect`<br>`initialStacks`<br>`useTargetOverride`: When true, apply the status once to the holder resolved from targetOverride instead of following applyTargets[i].Owner. Use for self-buffs (damage reduction, heals, player-owned buffs) whose Modifier's conditionCheckTarget points at a different deck.<br>`targetOverride`<br>`deferToViewQueue`: When true and a source card is available, the status is applied at once (so it acts this round) but its icon is revealed through the view queue, in step with the card's feedback. Previously this deferred the apply itself, which landed after scoring. Legacy note: defer StatusManager.AddStatus into the view queue as an 'ApplyStatus' CardActionData so the card plays its apply-status feedback in lockstep with the buff icon appearing.<br>`popupPlaybackDelay`: Delay between queued ApplyStatus items so multi-status applies pop one by one. |
| `BattleCounterStatusCondition` | 狀態觸發條件 | 狀態用：指定的戰鬥計數與門檻比較成立時成立；卡片特性要用同樣的判斷請用 BattleCounterCondition。 | DEAL ▸ Status ▸ Condition ▸ Battle Counter | `counterKey`<br>`comparison`<br>`threshold` |
| `IncrementCounterAction` | 流程動作 | 為指定名稱的戰鬥計數加值，可設條件：只在某個牌堆的數值等於指定文字時才加。<br>注意：放在牌型判定之後，例如用來數打出幾次同花。 | DEAL ▸ FSM ▸ Action ▸ Status ▸ Increment Counter | `counterKey`<br>`incrementAmount`<br>`actorParams`: If set, only increment when this property matches the condition value.<br>`conditionPropertyName`<br>`conditionValue` |
| `ResetStatusAction` | 流程動作 | 清除所有狀態並重置戰鬥計數，讓重新開始的戰鬥從乾淨的狀態開始。<br>注意：放在戰鬥的起始狀態上。 | DEAL ▸ FSM ▸ Action ▸ Status ▸ Reset Statuses | — |
| `TickStatusAction` | 流程動作 | 讓所有狀態經過一回合：執行每回合的效果、扣減剩餘回合數並移除到期的狀態。<br>注意：放在回合結束時。 | DEAL ▸ FSM ▸ Action ▸ Status ▸ Tick Status | — |
| `TriggerStatusesAction` | 流程動作 | 觸發所有在指定時機（例如計分前、回合開始）生效的狀態；不會扣減剩餘回合數。 | DEAL ▸ FSM ▸ Action ▸ Status ▸ Trigger Statuses | `triggerPhase` |

## 戰鬥單位與傷害

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `AbsorbDamageStatus` | 狀態 | 讓擁有者多一層先替血量承受傷害的護盾；疊加會加厚，用完就消失。 | 付費版 | — |
| `ChangeDamageTakenStatus` | 狀態 | 擁有者承受的傷害減少若干百分比；填負數則是增加。多層會相加。 | 付費版 | — |
| `SkipTurnStatus` | 狀態 | 持續期間擁有者無法行動。一般的行動會留到之後再做；蓄力之後的大招會被打斷。 | 付費版 | — |
| `DealDamageToEnemiesAction` | 流程動作 | 對第一個還活著的敵人或所有敵人造成傷害：固定數值，加上某個儲存的數值（例如剛算出的分數）。 | 付費版 | — |
| `EnemiesActAction` | 流程動作 | 每個還活著的敵人執行先前預告的行動：套用效果，並對指定的對象造成傷害。 | 付費版 | — |
| `EnemiesChooseIntentsAction` | 流程動作 | 每個還活著的敵人決定下一步並預告出來，讓玩家先看到再做決定。 | 付費版 | — |
| `SpawnEnemiesAction` | 流程動作 | 讓列出的敵人以滿血上場，各自帶著自己的行動表。 | 付費版 | — |

## 勝負

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `EliminatePlayerAction` | 流程動作 | 淘汰一名玩家，由 actor 欄位指定是哪一位。 | DEAL ▸ FSM ▸ Action ▸ Player ▸ Eliminate Player | `actor` |
| `AllEnemiesDefeatedCondition` | 流程條件 | 場上所有敵人的血量都歸零時成立，通常就是打贏戰鬥的條件；場上還沒有任何敵人時不成立。 | 付費版 | — |
| `EliminatedCountCondition` | 流程條件 | 被淘汰的玩家數達到設定值時成立，例如填 1 表示一有人被淘汰就結束遊戲。 | DEAL ▸ FSM ▸ Condition ▸ Eliminated Count | `maxEliminatedPlayerCount` |
| `PlayerEliminatedCondition` | 流程條件 | 指定玩家已被 EliminatePlayerAction 淘汰時成立；不看血量，也不看敵人。 | DEAL ▸ FSM ▸ Condition ▸ Player Eliminated | `subjectActorParams` |

## 畫面表現

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `RaiseViewEventAction` | 流程動作 | 通知畫面播放指定名稱的表現（動畫或特效），不影響規則。 | DEAL ▸ FSM ▸ Action ▸ Event ▸ Raise View Event | `eventName` |
| `RelayoutPileAction` | 流程動作 | 依目前的內容重新排列指定牌堆在畫面上的位置；不移動任何牌，也不影響規則。 | DEAL ▸ FSM ▸ Action ▸ Deck ▸ Relayout Pile | `actorParams` |
| `UpdateRankCategoryViewAction` | 流程動作 | 通知畫面顯示玩家目前的牌型名稱。<br>注意：放在 CombineEvalScoreAction 之後，牌型是它存下來的。 | DEAL ▸ FSM ▸ Action ▸ Update Rank Category View | `actorParams`<br>`propertyName` |

## 數值讀寫

| 積木 | 種類 | 做什麼 | 建立選單 | 欄位 |
|---|---|---|---|---|
| `HolderPropertyCondition` | 卡片條件 | 指定對象身上的某個整數數值（例如能量）與設定的數字比較成立時成立。<br>注意：它決定的是卡片效果會不會發動，不是這張牌能不能打出；要擋住出牌，請在流程上用 CompareValueCondition。從沒設定過的數值視為 0。 | DEAL ▸ Modifier ▸ Condition ▸ Holder Property | `holder`<br>`match`: First: only the first chosen holder. Any: one passing holder is enough. All: every holder must pass.<br>`valueKey`: Name of the whole-number value to read, e.g. Energy.<br>`comparison`<br>`threshold` |
| `HolderPropertyRatioCondition` | 卡片條件 | 指定對象的某個數值佔上限的百分比（預設是血量）與門檻的比較成立時成立。 | DEAL ▸ Modifier ▸ Condition ▸ Holder Property Ratio | `holder`<br>`match`<br>`valueKey`<br>`maxKey`<br>`comparison`<br>`percent` |
| `ChangeValueAction` | 流程動作 | 改變指定對象身上的數值：加、減、乘、除、設定或乘上千分比，數量可以手填，也可以取自另一個數值；「設定」成另一個數值時任何型別都能複製。<br>注意：還不存在的數值從 0 開始。除以 0 時數值維持不變。 | DEAL ▸ FSM ▸ Action ▸ Value ▸ Change Value | `subjectActorParams`: Whose value changes. Every chosen player or pile is changed.<br>`propertyName`: Name of the value to change.<br>`propertyValueAction`: How the value changes. Scale is per-mille: 1500 = ×1.5.<br>`valueSource`: Typed Number: use the number below. Another Value: read the amount from a value on another player or pile.<br>`numberKind`: Typed Number only. Whole: the value is a whole number. Decimal: the value is a decimal.<br>`propertyValue`: The typed whole number.<br>`decimalValue`: The typed decimal, used when Number Kind is Decimal.<br>`refActor`: Another Value only: who holds the amount.<br>`refActorPropertyName`: Another Value only: name of the value that holds the amount. |
| `SetValueFromGameAction` | 流程動作 | 把指定對象的數值設成某個來源提供的全局數字，例如還在場上的玩家人數。 | DEAL ▸ FSM ▸ Action ▸ Value ▸ Set Value From Game | `subjectActorParams`<br>`propertyName`<br>`provider`: Strategy that computes the system-derived value to write. Add your own by subclassing SystemPropertyProviderSO — no engine edit needed. |
| `CompareValueCondition` | 流程條件 | 所有指定對象身上的數值，與這裡填的數字或另一個儲存的數值比較（大於、小於、等於）都成立時成立。<br>注意：和手填的數字比時，沒有這個數值的對象不成立；和另一個數值比時，不存在的數值視為 0。 | DEAL ▸ FSM ▸ Condition ▸ Compare Value | `subjectActorParams`: Whose value is checked. Every chosen player or pile has to pass.<br>`propertyName`: Name of the value to check.<br>`compareType`<br>`compareWith`: Typed Number: compare with the number below. Another Value: compare with a value on another player or pile.<br>`numberKind`: Typed Number only. Whole: the value is a whole number. Decimal: the value is a decimal.<br>`propertyValue`: The typed whole number.<br>`decimalValue`: The typed decimal, used when Number Kind is Decimal.<br>`controlActorParams`: Another Value only: who holds the value to compare with (its first pile).<br>`controlPropertyName`: Another Value only: name of the value to compare with. |
| `AlivePlayerCountProviderSO` | 系統數值來源 | 提供還沒被淘汰的玩家人數。 | DEAL ▸ FSM ▸ System Property ▸ Alive Player Count | — |

