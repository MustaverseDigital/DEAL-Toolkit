using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Mustaverse.DEAL.Dialog;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.UI;
using Mustaverse.DEAL.Utility;
using UnityEngine;

namespace Mustaverse.DEAL.FSM
{
    /// <summary>
    /// State machine component that manages card state transitions and player turns
    /// </summary>
    public class DealFSM : MonoBehaviour, IEventListener
    {
        public Dictionary<string, bool> eventDictionary = new();
        public Dictionary<string, int> eventValueDictionary = new();

        private ScriptableState _currentState;
        public ScriptableState CurrentState
        {
            get => _currentState;
        }

        public bool WaitSystemLock = true;

        private readonly TransitionHolds _transitionHolds = new();
        private int _runtimeGeneration;

        /// <summary>
        /// Open registry for STATE_EVENT handling (replaces the old hardcoded switch).
        /// Built-ins are registered lazily; games can add their own verbs — or override /
        /// remove the legacy casino ones (SendBet / PlayerShowCard / BankerShowCard /
        /// selectOrder) — without forking the engine. Handlers run on the FSM owner's
        /// event thread with the same semantics the switch had.
        /// </summary>
        private Dictionary<string, Action<DealFSM, StateEventPayload>> _stateEventHandlers;

        public void RegisterStateEventHandler(string eventKey, Action<DealFSM, StateEventPayload> handler)
        {
            EnsureBuiltInStateEventHandlers();
            _stateEventHandlers[eventKey] = handler;
        }

        public bool UnregisterStateEventHandler(string eventKey)
        {
            EnsureBuiltInStateEventHandlers();
            return _stateEventHandlers.Remove(eventKey);
        }

        private void EnsureBuiltInStateEventHandlers()
        {
            if (_stateEventHandlers != null) return;
            _stateEventHandlers = new Dictionary<string, Action<DealFSM, StateEventPayload>>(StringComparer.Ordinal);

            _stateEventHandlers["UnlockSystemLock"] = (fsm, payload) => fsm.WaitSystemLock = false;
            _stateEventHandlers["ChangePlayer"] = (fsm, payload) =>
                fsm.ChangePlayer(((TargetActorData)payload.data).actor);
            _stateEventHandlers["EliminatePlayer"] = (fsm, payload) =>
                fsm.EliminatePlayer(((TargetActorData)payload.data).actor);
            _stateEventHandlers["ReversePlayerOrder"] = (fsm, payload) =>
                fsm.SetPlayerOrder(OrderType.Reverse, null);

            // Legacy casino defaults — kept for existing games; new games may Unregister.
            _stateEventHandlers["SendBet"] = (fsm, payload) =>
            {
                fsm.WaitSystemLock = false;
                fsm.StopAllCoroutines();
                NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, new BasePayload() { eventKey = "ResetBet" });
                NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, new BasePayload() { eventKey = "SkipTimer" });
            };
            Action<DealFSM, StateEventPayload> showCard = (fsm, payload) =>
            {
                var cardSOJsonDataArray = (CardSOJsonData[])payload.data;
                var cardTile = (BaseTile)DealEngine.Instance.table.SystemTileArray[0]; //TODO: ServerPayload specify which tile to generate in
                cardTile.GenerateCards(cardSOJsonDataArray);
                fsm.eventDictionary["showdown"] = true;
                DealLogger.Log(LogCategory.FSM, "PlayerShowCard");
            };
            _stateEventHandlers["PlayerShowCard"] = showCard;
            _stateEventHandlers["BankerShowCard"] = showCard;
            _stateEventHandlers["selectOrder"] = (fsm, payload) =>
            {
                var seatChoices = (from avatar in DealEngine.Instance.AvatarList where avatar != fsm.CurrentAvatar && !avatar.IsEliminated select avatar.SeatId).ToList();
                var chosenSeatId = seatChoices[(int)payload.data];
                fsm.FixedPlayerOrderStack.Push(new ActionActorParams()
                {
                    type = ActionActor.SpecificPlayer,
                    specificIndex = new int[] { chosenSeatId }
                });
            };
        }

        // TODO: exceptions where wait target is not the current actor
        private bool _waitTurnLock;
        public bool WaitTurnLock
        {
            get => _waitTurnLock;
        }
        private Avatar _waitTurnActor;
        public Avatar WaitTurnActor
        {
            get => _waitTurnActor;
        }

        public bool WaitDialogLock;

        private int _currentPlayerIndex = 0; // TODO: start from specific or random player

        public BaseDeck[] CurrentPlayerDeck
        {
            get => DealEngine.Instance.PlayerDeckArray[_currentPlayerIndex];
        }

        private int _nextPlayerMultiplier = 1;

        public int NextPlayerMultiplier
        {
            get => _nextPlayerMultiplier;
        }

        public Stack<ActionActorParams> FixedPlayerOrderStack = new();

        public Avatar CurrentAvatar
        {
            get => DealEngine.Instance.AvatarList[_currentPlayerIndex];
        }

        private CardChoice _cardChoice;
        private List<BaseCard> _cardChoiceBuffer;

        private List<BaseCard> _lastExecutedCards;
        /// <summary>
        /// The cards that were last dealt
        /// </summary>
        public ReadOnlyCollection<BaseCard> LastExecutedCards
        {
            get => _lastExecutedCards.AsReadOnly();
        }

        private IEnumerable<BaseCard>[] _aiCardChoiceCombinations;
        private int _aiPickIndex = 0;

        private Avatar _cardChoiceActor;
        private CardHolder _cardChoiceDeck;
        /// <summary>
        /// Callback when the state of the state machine changes
        /// </summary>
        public Action<ScriptableState, ScriptableState> OnStateChanged;

        private int _alivePlayerCount;
        /// <summary>
        /// The number of players that are still alive
        /// </summary>
        public int AlivePlayerCount
        {
            get => _alivePlayerCount;
        }

        private void Start()
        {
            NetworkEventSystem.AttachListener(EventType.STATE_EVENT, this);
            NetworkEventSystem.AttachListener(EventType.ACTION_EVENT, this);
        }

        private void OnDestroy()
        {
            NetworkEventSystem.DetachListener(EventType.STATE_EVENT, this);
            NetworkEventSystem.DetachListener(EventType.ACTION_EVENT, this);
            if (_currentState) DealNotices.RaiseFlowStopped(this);
        }

        /// <summary>
        /// Start the state machine. <para/>
        /// This method should be called after the state machine is initialized with a valid global info scriptable object.
        /// </summary>
        public void StartFSM()
        {
            if (DealEngine.Instance.GlobalInfoSO.StateMachine.InitialState == null)
            {
                DealLogger.LogError(LogCategory.FSM, $"{DealEngine.Instance.GlobalInfoSO.StateMachine.name} StateMachine cannot be initialized with empty initial state!");
            }

            // Before entering the first state: its entry actions may already move cards.
            _lastExecutedCards = new List<BaseCard>();

            _currentState = DealEngine.Instance.GlobalInfoSO.StateMachine.InitialState;
            DealNotices.RaiseFlowStarted(this);
            _currentState.OnEnterState(this);

            NetworkEventSystem.SetCustomProperty("CurrentPlayerIndex", _currentPlayerIndex);
        }

        /// <summary>
        /// Terminate the state machine.
        /// </summary>
        public void TerminateFSM()
        {
            var wasRunning = _currentState != null;
            _currentState = null;
            _lastExecutedCards = null;
            _currentPlayerIndex = 0;

            NetworkEventSystem.SetCustomProperty("CurrentPlayerIndex", _currentPlayerIndex);
            if (wasRunning) DealNotices.RaiseFlowStopped(this);
        }

        /// <summary>
        /// Leaves the current state and enters <paramref name="state"/> without rebuilding the scene — e.g.
        /// after networked peers agree to replay an unfinished round. Data the game keeps outside the FSM
        /// (scores, rosters) survives; the FSM's own runtime state (events, locks, turn order, a pending card
        /// choice, transition holds, timed locks) is reset first, so nothing from the abandoned state leaks
        /// into the restarted one.
        /// </summary>
        /// <param name="state"> The state to enter. It need not be the machine's initial state. </param>
        public void RestartFSMAt(ScriptableState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));

            var previous = _currentState;
            previous?.OnExitState(this);
            ResetRuntimeState();

            _currentState = state;
            _currentState.OnEnterState(this);
            NetworkEventSystem.SetCustomProperty("CurrentPlayerIndex", _currentPlayerIndex);
            DealLogger.Log(LogCategory.FSM, $"Restart from {(previous ? previous.name : "none")} at {_currentState.name}");
            OnStateChanged?.Invoke(previous, _currentState);
        }

        /// <summary>
        /// The single list of FSM-local runtime state that <see cref="RestartFSMAt"/> discards. A new
        /// runtime field that must not survive a restart belongs here.
        /// </summary>
        private void ResetRuntimeState()
        {
            _runtimeGeneration++; // voids pending RequestTimedLock coroutines
            _transitionHolds.Clear();
            eventDictionary.Clear();
            eventValueDictionary.Clear();
            WaitSystemLock = true;
            _waitTurnLock = false;
            _waitTurnActor = null;
            WaitDialogLock = false;
            _currentPlayerIndex = 0;
            _nextPlayerMultiplier = 1;
            FixedPlayerOrderStack.Clear();
            _cardChoice = default;
            _cardChoiceBuffer?.Clear();
            _cardChoiceActor = null;
            _cardChoiceDeck = null;
            _aiCardChoiceCombinations = null;
            _aiPickIndex = 0;
            _lastExecutedCards ??= new List<BaseCard>();
            _lastExecutedCards.Clear();
        }

        private void Update()
        {
            if (!_currentState)
                return;

            _currentState.OnUpdateState(this);
        }

        private void LateUpdate()
        {
            _transitionHolds.Tick(Time.unscaledDeltaTime);

            if (!_currentState)
                return;

            // Check Transitions
            var nextState = DealEngine.Instance.GlobalInfoSO.StateMachine.CheckTransitions(this, _currentState, out var decision);
            if (nextState != null)
            {
                DealNotices.RaiseTransition(decision);
                _currentState.OnExitState(this);
                var prevState = _currentState;
                _currentState = nextState;
                _currentState.OnEnterState(this);
                DealLogger.Log(LogCategory.FSM, $"Transition from {prevState.name} to {_currentState.name}");
                OnStateChanged?.Invoke(prevState, _currentState);
            }
        }

        /// <summary>
        /// Change the current player
        /// </summary>
        /// <param name="newPlayerIndex"> The index of the new player </param>
        public void ChangePlayer(ActionActorParams newPlayerActor)
        {
            var newPlayerIndex = GetPlayerActorIndex(newPlayerActor);
            _currentPlayerIndex = newPlayerIndex;
            NetworkEventSystem.SetCustomProperty("CurrentPlayerIndex", _currentPlayerIndex);
            RefreshHandFaces();
        }

        /// <summary>
        /// Redraws every seat's hand for this screen. Needed when whose hand is shown depends on whose
        /// turn it is (<see cref="LocalHandVisibility.CurrentPlayerOnly"/>).
        /// </summary>
        public void RefreshHandFaces()
        {
            var engine = DealEngine.Instance;
            if (engine == null || engine.PlayerDeckArray == null || engine.GlobalInfoSO == null) return;
            if (engine.GlobalInfoSO.LocalHands != LocalHandVisibility.CurrentPlayerOnly) return;
            foreach (var seat in engine.PlayerDeckArray)
            {
                if (seat == null) continue;
                foreach (var pile in seat)
                    if (pile != null) pile.RefreshFaces();
            }
        }

        /// <summary>
        /// Change the current player rotation
        /// </summary>
        /// <param name="orderType"> If reverse, the player order will be reversed. If specific, the player order will be set to the specified index </param>
        /// <param name="orderParams"> Additional parameters for the order type </param>
        public void SetPlayerOrder(OrderType orderType, int[] orderParams)
        {
            switch (orderType)
            {
                case OrderType.Reverse:
                    {
                        _nextPlayerMultiplier = -_nextPlayerMultiplier;
                        break;
                    }
                case OrderType.Specific:
                    {
                        var nextPlayerIndex = orderParams[0];
                        DealLogger.Log(LogCategory.FSM, $"SetPlayerOrder {nextPlayerIndex}");
                        break;
                    }
            }
        }

        public void SetNextPlayer(int playerIndex)
        {
            SetPlayerOrder(OrderType.Specific, new int[] { playerIndex });
        }

        /// <summary>
        /// Get the index of the player by given actor and actor parameters <para/>
        /// </summary>
        /// <param name="actor"> ActionActor enum to specify picking rules </param>
        /// <param name="actorParams"> Additional parameters for ActionActor </param>
        /// <returns> The index of the player </returns>
        public int GetPlayerActorIndex(ActionActor actor, int[] specificIndex = null, int subDeckIndex = 0,
            int indexOffset = 0)
        {
            if (FixedPlayerOrderStack.Count > 0)
            {
                var fixedActor = FixedPlayerOrderStack.Pop();
                actor = fixedActor.type;
                specificIndex = fixedActor.specificIndex;
                subDeckIndex = fixedActor.subDeckIndex;
                indexOffset = fixedActor.indexOffset;
            }
            switch (actor)
            {
                case ActionActor.NextPlayer:
                    {
                        return RelativeSeat(indexOffset);
                    }
                case ActionActor.LastPlayer:
                    {
                        return RelativeSeat(-indexOffset);
                    }
                case ActionActor.SpecificPlayer:
                    {
                        return specificIndex[0];
                    }
                default:
                    return _currentPlayerIndex;
            }
        }
        
        /// <summary>
        /// Seats form a ring: stepping past either end continues from the other, however many seats
        /// the step covers (an offset of 2 skips one player and still lands on the right seat).
        /// </summary>
        public static int WrapSeat(int seat, int seatCount) =>
            seatCount <= 0 ? 0 : ((seat % seatCount) + seatCount) % seatCount;

        /// <summary>
        /// The seat a number of steps away from the current player, in the direction turns are passing.
        /// "Next player" and "previous player" resolve through here whether a block asks for the seat, the
        /// player or the player's pile, so the three always agree — also after the direction was reversed.
        /// </summary>
        private int RelativeSeat(int steps) =>
            WrapSeat(_currentPlayerIndex + steps * _nextPlayerMultiplier, DealEngine.Instance.PlayerDeckArray.Length);

        public int GetPlayerActorIndex(ActionActorParams actorParams)
        {
            return GetPlayerActorIndex(actorParams.type,
                specificIndex: actorParams.specificIndex,
                subDeckIndex: actorParams.subDeckIndex,
                indexOffset: actorParams.indexOffset);
        }

        /// <summary>
        /// Get the card holder of the player by given actor and actor parameters <para/>
        /// </summary>
        /// <param name="actor"> ActionActor enum to specify picking rules </param>
        /// <param name="specificIndex"> Set specific index to pick </param>
        /// <param name="subDeckIndex"> The index of the sub deck </param>
        /// <param name="indexOffset"> Offset pick index by this given amount </param>
        /// <returns> The card holder of the player </returns>
        public CardHolder[] GetActorDeck(ActionActor actor, int[] specificIndex = null, int subDeckIndex = 0,
            int indexOffset = 0)
        {
            switch (actor)
            {
                case ActionActor.SystemTile:
                    {
                        if (specificIndex != null)
                        {
                            var array = new CardHolder[specificIndex.Length];
                            for (var i = 0; i < specificIndex.Length; i++)
                            {
                                array[i] = DealEngine.Instance.ActiveSystemTileArray[specificIndex[i]];
                            }
                            return array;
                        }
                    }
                    break;
                case ActionActor.SystemDeck:
                    {
                        if (specificIndex != null)
                        {
                            var array = new CardHolder[specificIndex.Length];
                            for (var i = 0; i < specificIndex.Length; i++)
                            {
                                array[i] = DealEngine.Instance.ActiveSystemDeckArray[specificIndex[i]];
                            }
                            return array;
                        }
                    }
                    break;
                case ActionActor.CurrentPlayer:
                    {
                        return new CardHolder[] { DealEngine.Instance.PlayerDeckArray[_currentPlayerIndex][subDeckIndex] };
                    }
                case ActionActor.NextPlayer:
                    {
                        return new CardHolder[] { DealEngine.Instance.PlayerDeckArray[RelativeSeat(indexOffset)][subDeckIndex] };
                    }
                case ActionActor.LastPlayer:
                    {
                        return new CardHolder[] { DealEngine.Instance.PlayerDeckArray[RelativeSeat(-indexOffset)][subDeckIndex] };
                    }
                case ActionActor.SpecificPlayer:
                    {
                        if (specificIndex != null)
                        {
                            var array = new CardHolder[specificIndex.Length];
                            for (var i = 0; i < specificIndex.Length; i++)
                            {
                                array[i] = DealEngine.Instance.PlayerDeckArray[specificIndex[i]][subDeckIndex];
                            }
                            return array;
                        }
                    }
                    break;
                case ActionActor.AllPlayer:
                    {
                        var array = new CardHolder[DealEngine.Instance.PlayerDeckArray.Length];
                        for (var i = 0; i < DealEngine.Instance.PlayerDeckArray.Length; i++)
                        {
                            array[i] = DealEngine.Instance.PlayerDeckArray[i][subDeckIndex];
                        }
                        return array;
                    }
                case ActionActor.LocalPlayer:
                {
                    var localPlayerIndex = DealEngine.Instance.LocalAvatarSeatIndex;
                    if (localPlayerIndex != -1)
                    {
                        return new CardHolder[] { DealEngine.Instance.PlayerDeckArray[localPlayerIndex][subDeckIndex] };
                    }
                    // Fallback: LocalAvatar not yet seated (race with FSM boot). Return
                    // PlayerDeckArray[0] so init-time score-resets and similar still hit a
                    // live deck instead of null. Safe in single-player; in PVP the brief
                    // boot window before seating may briefly write to seat 0 — acceptable
                    // since boot writes are reset values overwritten on first action.
                    var deckArr = DealEngine.Instance.PlayerDeckArray;
                    if (deckArr != null && deckArr.Length > 0 &&
                        deckArr[0] != null && deckArr[0].Length > subDeckIndex)
                    {
                        DealLogger.LogWarning(LogCategory.FSM,
                            $"GetActorDeck(LocalPlayer): LocalAvatarSeatIndex == -1; falling back to PlayerDeckArray[0][{subDeckIndex}].");
                        return new CardHolder[] { deckArr[0][subDeckIndex] };
                    }
                    break;
                }
                default:
                    return null;
            }
            return null;
        }
        
        /// <summary>
        /// Get the card holder of the player by given actor and actor parameters <para/>
        /// </summary>
        /// <param name="actor"> ActionActor enum to specify picking rules </param>
        /// <param name="actorParams"> Additional parameters for ActionActor </param>
        /// <returns> The card holder of the player </returns>
        public CardHolder[] GetActorDeck(ActionActorParams actorParams)
        {
            return GetActorDeck(actorParams.type,
                specificIndex: actorParams.specificIndex,
                subDeckIndex: actorParams.subDeckIndex,
                indexOffset: actorParams.indexOffset);
        }

        /// <summary>
        /// Resolves an actor reference into an <see cref="Mustaverse.DEAL.Combatant.ICombatant"/>
        /// array. New entity-aware FSM actions should call this instead of
        /// <see cref="GetActorDeck(ActionActorParams)"/> when their target is "a
        /// thing that takes damage" rather than "a place that stores cards".
        ///
        /// Routing:
        ///   • <c>EnemyEntity</c> → <see cref="DealEngine.EnemyEntityArray"/>
        ///     (authoritative CombatantEntity instances)
        ///   • everything else → falls through to <see cref="GetActorDeck"/>;
        ///     CardHolders implement ICombatant via shim, so legacy actors
        ///     keep working transparently.
        ///
        /// Returns empty array (not null) when nothing resolves.
        /// </summary>
        public Mustaverse.DEAL.Combatant.ICombatant[] GetActorCombatant(ActionActorParams actorParams)
        {
            if (actorParams.type == ActionActor.EnemyEntity)
            {
                var entities = DealEngine.Instance?.EnemyEntityArray;
                if (entities == null || entities.Count == 0)
                    return Array.Empty<Mustaverse.DEAL.Combatant.ICombatant>();

                if (actorParams.specificIndex != null && actorParams.specificIndex.Length > 0)
                {
                    var array = new Mustaverse.DEAL.Combatant.ICombatant[actorParams.specificIndex.Length];
                    for (int i = 0; i < actorParams.specificIndex.Length; i++)
                    {
                        int idx = actorParams.specificIndex[i];
                        array[i] = (idx >= 0 && idx < entities.Count) ? entities[idx] : null;
                    }
                    return array;
                }

                // No specificIndex → all live entities (caller can filter on IsDead).
                var all = new Mustaverse.DEAL.Combatant.ICombatant[entities.Count];
                for (int i = 0; i < entities.Count; i++) all[i] = entities[i];
                return all;
            }

            // Fall through to deck-based resolution. CardHolder implements
            // ICombatant via shim so legacy actor types (SystemDeck, LocalPlayer)
            // still produce a usable combatant view backed by CustomProperty Health.
            var decks = GetActorDeck(actorParams);
            if (decks == null) return Array.Empty<Mustaverse.DEAL.Combatant.ICombatant>();
            var result = new Mustaverse.DEAL.Combatant.ICombatant[decks.Length];
            for (int i = 0; i < decks.Length; i++) result[i] = decks[i];
            return result;
        }

        /// <summary>
        /// Get the card holder of the player by given unique id
        /// </summary>
        /// <param name="id"> The unique id of the player </param>
        /// <param name="subDeckIndex"> The index of the sub deck </param>
        /// <returns> The card holder of the player </returns>
        public CardHolder GetActorDeckById(int id, int subDeckIndex = 0)
        {
            return DealEngine.Instance.PlayerDeckArray.FirstOrDefault(d => d[0].avatar != null && d[0].avatar.ViewId == id)?[subDeckIndex];
        }
        
        public BaseTile GetTileById(int id)
        {
            return DealEngine.Instance.ActiveSystemTileArray.FirstOrDefault(t => NetworkEventSystem.GetUniqueId(t) == id);
        }

        /// <summary>
        /// Get the avatar of the player by given actor and actor parameters
        /// </summary>
        /// <param name="actor"> The actor to get the avatar </param>
        /// <param name="actorParams"> Additional parameters for the actor </param>
        /// <returns> The avatar of the player </returns>
        public Avatar GetActorAvatar(ActionActor actor, int[] specificIndex = null, int subDeckIndex = 0,
            int indexOffset = 0)
        {
            switch (actor)
            {
                case ActionActor.CurrentPlayer:
                    {
                        return DealEngine.Instance.AvatarList[_currentPlayerIndex];
                    }
                case ActionActor.NextPlayer:
                    {
                        return DealEngine.Instance.AvatarList[RelativeSeat(indexOffset)];
                    }
                case ActionActor.LastPlayer:
                    {
                        return DealEngine.Instance.AvatarList[RelativeSeat(-indexOffset)];
                    }
                case ActionActor.SpecificPlayer:
                    {
                        if (specificIndex != null)
                        {
                            var targetId = specificIndex[0];
                            return DealEngine.Instance.AvatarList[targetId];
                        }
                        return null;
                    }
                case ActionActor.LocalPlayer:
                {
                    return DealEngine.Instance.LocalAvatar;
                }
                case ActionActor.AllPlayer:
                case ActionActor.SystemTile:
                case ActionActor.SystemDeck:
                default:
                    return DealEngine.Instance.HostAvatar;
            }
        }
        
        public Avatar GetActorAvatar(ActionActorParams actorParams)
        {
            return GetActorAvatar(actorParams.type,
                specificIndex: actorParams.specificIndex,
                subDeckIndex: actorParams.subDeckIndex,
                indexOffset: actorParams.indexOffset);
        }

        /// <summary>
        /// Get the avatars of players selected by given actor and actor parameters
        /// </summary>
        /// <param name="actorParams"> Parameters for selecting the actor </param>
        /// <returns> The avatars of the players </returns>
        public Avatar[] GetActorAvatars(ActionActorParams actorParams)
        {
            switch (actorParams.type)
            {
                case ActionActor.AllPlayer:
                    {
                        return DealEngine.Instance.AvatarList.ToArray();
                    }
                default:
                    {
                        return new Avatar[] { GetActorAvatar(actorParams) };
                    }
            }
        }
        
        public int[] GetActorIds(ActionActorParams actorParams)
        {
            var avatars = GetActorAvatars(actorParams);
            var ids = new List<int>();
            foreach (var avatar in avatars)
            {
                ids.Add(avatar.ViewId);
            }
            return ids.ToArray();
        }

        /// <summary>
        /// Eliminate the player by given actor and actor parameters
        /// </summary>
        /// <param name="eliminateActor"> Parameters for selecting the player to be eliminated </param>
        public void EliminatePlayer(ActionActorParams eliminateActor)
        {
            var eliminateAvatar = GetActorAvatar(eliminateActor);
            EliminatePlayer(eliminateAvatar);
        }

        /// <summary>
        /// Eliminate the player by given avatar
        /// </summary>
        /// <param name="eliminateAvatar"> The avatar to eliminate </param>
        public void EliminatePlayer(Avatar eliminateAvatar)
        {
            eliminateAvatar.Eliminate();
            UpdateAlivePlayerCount();
            DealLogger.Log(LogCategory.FSM, $"EliminatePlayer {eliminateAvatar.name}");
        }

        /// <summary>
        /// Update the alive player count
        /// </summary>
        public void UpdateAlivePlayerCount()
        {
            _alivePlayerCount = DealEngine.Instance.AvatarList.Count(a => !a.IsEliminated);
        }

        /// <summary>
        /// Debug function to cancel waiting of dialogs
        /// </summary>
        public void DebugCancelWait()
        {
            WaitDialogLock = false;
        }

        /// <summary>
        /// State machine for requesting specific player to pick cards based on the card choice rule <para/>
        /// Will only be executed on the specific player's local client
        /// </summary>
        /// <param name="actorPlayer"> The player to pick the cards </param>
        /// <param name="pickingDeck"> The deck to pick the cards from </param>
        /// <param name="newCardChoice"> The card choice rule </param>
        public void RequestCardPick(Avatar actorPlayer, CardHolder pickingDeck, CardChoice newCardChoice)
        {
            WaitSelection(actorPlayer);
            if (actorPlayer.IsMine)
            {
                DealLogger.Log(LogCategory.FSM, $"RequestCardPick {actorPlayer.name} {pickingDeck.name}");
                pickingDeck.RegisterCardSelection(actorPlayer, newCardChoice);
            }
        }

        public void CancelCardPick(Avatar actorPlayer, CardHolder pickingDeck, bool isCancelTurnLock = true)
        {
            if (isCancelTurnLock)
            {
                _waitTurnLock = false;
            }
            if (actorPlayer.IsMine)
            {
                DealLogger.Log(LogCategory.FSM, $"CancelCardPick {actorPlayer.name} {pickingDeck.name}");
                pickingDeck.UnregisterCardSelection(actorPlayer);
            }
        }

        private void WaitSelection(Avatar actorPlayer)
        {
            _waitTurnLock = true;
            _waitTurnActor = actorPlayer;
        }

        /// <summary>
        /// Request to lock the system for a certain amount of time
        /// </summary>
        /// <param name="time"> The time to lock the system, in seconds </param>
        public void RequestTimedLock(float time)
        {
            WaitSystemLock = true;
            DealLogger.Log(LogCategory.FSM, $"Timed system lock for {time}s");
            StartCoroutine(WaitLock(time, _runtimeGeneration));
        }

        /// <summary>
        /// Coroutine to wait for a certain amount of time before unlocking the system
        /// </summary>
        /// <param name="waitTime"> The time to wait, in seconds </param>
        /// <param name="generation"> The runtime generation the lock was requested in; a <see cref="RestartFSMAt"/> in between voids it </param>
        /// <returns> The coroutine </returns>
        private IEnumerator WaitLock(float waitTime, int generation)
        {
            yield return new WaitForSeconds(waitTime);
            if (generation != _runtimeGeneration) yield break;
            DealLogger.Log(LogCategory.FSM, "Timed system lock released");
            WaitSystemLock = false;
        }

        /// <summary>
        /// Blocks state transitions for <paramref name="seconds"/> — e.g. so a verdict caption gets its full
        /// reading time before the next state takes over. The state machine treats an open hold like a
        /// running tween: no transition is evaluated until every hold has closed.
        /// </summary>
        /// <param name="seconds"> Hold length, measured on <paramref name="deltaTime"/> </param>
        /// <param name="deltaTime"> Per-frame clock; null uses <c>Time.unscaledDeltaTime</c>, so pausing via
        /// <c>Time.timeScale</c> neither shortens nor freezes the hold. Pass a game-owned pause clock to freeze it. </param>
        public void HoldTransitions(float seconds, Func<float> deltaTime = null)
        {
            _transitionHolds.Add(seconds, deltaTime);
        }

        /// <summary>
        /// True while a <see cref="HoldTransitions"/> window is open.
        /// </summary>
        public bool IsHoldingTransitions => _transitionHolds.IsHolding;

        /// <summary>
        /// Execute the card transfer based on the card choice rule <para/>
        /// Will only be executed on the specific player's local client
        /// </summary>
        /// <param name="executor"> The player to execute the card transfer </param>
        /// <param name="originOwner"> The original owner of the cards </param>
        /// <param name="newOwner"> The new owner of the cards </param>
        public void ExecuteCardTransfer(Avatar executor, CardHolder originOwner, CardHolder newOwner)
        {
            if (!executor.IsMine)
            {
                return;
            }
            var pickBuffer = originOwner.CardPickBuffer;
            originOwner.TransferCards(pickBuffer, newOwner);
            originOwner.OnRefreshData();
            _lastExecutedCards.Clear();
            _aiCardChoiceCombinations = null;
            foreach (var card in pickBuffer)
            {
                _lastExecutedCards.Add(card);
            }
            pickBuffer.Clear();
            // TODO: Let actual ownership data and front-end view update locks be separated
            // TODO: Check if this affects modes outside this game
            if (_lastExecutedCards.Count == 0)
            {
                var payload = new StateEventPayload()
                {
                    eventKey = "UnlockSystemLock",
                };
                NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, payload);
            }
        }
        
        // Take in multiple tuples of CardHolder and int count
        public void ExecuteMultiCardTransfer(Avatar executor, CardHolder originOwner, IEnumerable<(CardHolder, int)> cardTransferList)
        {
            if (!executor.IsMine)
            {
                return;
            }
            // Separate the cards in the pickBuffer into two lists: destBuffer and freeBuffer
            var pickBuffer = originOwner.CardPickBuffer;
            var destBuffer = new List<BaseCard>();
            var freeBuffer = new List<BaseCard>();
            foreach (var c in pickBuffer)
            {
                if (c.Destination != null)
                    destBuffer.Add(c);
                else
                    freeBuffer.Add(c);
            }
            // Sum cardTransferList count with same newOwner
            var cardTransferDict = new Dictionary<CardHolder, int>();
            foreach (var (newOwner, count) in cardTransferList)
            {
                if (cardTransferDict.ContainsKey(newOwner))
                    cardTransferDict[newOwner] += count;
                else
                    cardTransferDict[newOwner] = count;
            }
            // Remove excess dest-assigned cards (move back to freeBuffer)
            foreach (var (newOwner, count) in cardTransferDict)
            {
                var countToTake = destBuffer.Count(c => c.Destination == newOwner) - count;
                if (countToTake <= 0) continue;
                // Take from the end of matching cards
                int taken = 0;
                for (int i = destBuffer.Count - 1; i >= 0 && taken < countToTake; i--)
                {
                    if (destBuffer[i].Destination != newOwner) continue;
                    destBuffer[i].UnsetDestination();
                    freeBuffer.Add(destBuffer[i]);
                    destBuffer.RemoveAt(i);
                    taken++;
                }
            }
            // Assign free cards to destinations that need more
            foreach (var (newOwner, count) in cardTransferDict)
            {
                var countToTake = count - destBuffer.Count(c => c.Destination == newOwner);
                if (countToTake <= 0) continue;
                if (freeBuffer.Count < countToTake)
                {
                    DealLogger.LogError(LogCategory.Deck, $"Not enough cards to take from {originOwner.name} to {newOwner.name}");
                    return;
                }
                for (int i = 0; i < countToTake; i++)
                {
                    var card = freeBuffer[0];
                    card.SetDestination(newOwner);
                    destBuffer.Add(card);
                    freeBuffer.RemoveAt(0);
                }
            }
            // Transfer cards to their new owners
            foreach (var card in destBuffer)
            {
                originOwner.TransferCard(card, card.Destination);
            }
            originOwner.OnRefreshData();

            _lastExecutedCards.Clear();
            _aiCardChoiceCombinations = null;
            foreach (var card in pickBuffer)
            {
                _lastExecutedCards.Add(card);
            }
            pickBuffer.Clear();
            var payload = new StateEventPayload()
            {
                eventKey = "UnlockSystemLock",
            };
            NetworkEventSystem.BroadcastEvent(EventType.STATE_EVENT, payload);
        }

        /// <summary>
        /// Try to pick a card based on the card choice rule <para/>
        /// </summary>
        /// <param name="card"> The card to pick </param>
        /// <param name="interactor"> The interactor that tries to pick the card </param>
        /// <returns> True if the card is picked, false otherwise </returns>
        public bool TryPick(BaseCard card)
        {
            // TODO: valid if interactor is the specified actorPlayer
            if (card.Owner != _cardChoiceDeck)
            {
                DealLogger.LogWarning(LogCategory.FSM, $"Only {_cardChoiceActor} is allowed to pick!");
                return false;
            }

            if (_cardChoiceBuffer.Count < _cardChoice.count)
            {
                OnPickSpecialAction(card);
                _cardChoiceBuffer.Add(card);
                card.ShowSelectPreview();
                // TODO: Additionally ask player to confirm choice of cards
                if (_cardChoiceBuffer.Count == _cardChoice.count)
                {
                    OnConfirmSpecialAction();
                    _waitTurnLock = false;
                }
                return true;
            }
            return false;
        }

        /// <summary>
        /// Trigger special action when the card is picked
        /// </summary>
        /// <param name="card"> The card that is picked </param>
        public void OnPickSpecialAction(BaseCard card)
        {
            if (card.CardSO.IsSpecialCard)
            {
                if (card.CardSO.HasSpecial("Choice"))
                {
                    var choices = card.CardSO.SpecialCardDict["Choice"].Split(',');
                    foreach (var choice in choices)
                    {
                        if (choice == "Score" && card.CardSO.HasSpecial("Score"))
                        {
                            var scores = card.CardSO.SpecialCardDict["Score"].Split(',');
                            if (CurrentAvatar.IsAI)
                            {
                                var scoreChoice = int.Parse(scores.First());
                                var payload = new ActionPayload()
                                {
                                    eventKey = "Card",
                                    dataType = GlobalEnum.PropertyType.Int,
                                    receiverViewIds = DealEngine.Instance.AllPlayerIds,
                                    actionTargetId = NetworkEventSystem.GetUniqueId(card),
                                    actionName = "SetChoice",
                                    data = scoreChoice,
                                };
                                NetworkEventSystem.BroadcastEvent(EventType.ACTION_EVENT, payload);
                                card.UpdateScore();
                            }
                            else
                            {
                                var properties = new DialogProperty[scores.Length];
                                for (var i = 0; i < scores.Length; i++)
                                {
                                    properties[i] = new DialogProperty()
                                    {
                                        propertyType = GlobalEnum.PropertyType.String,
                                        property = new DialogPropertyItemString()
                                        {
                                            name = scores[i],
                                            value = scores[i]
                                        }
                                    };
                                }
                                var payload = new BasePayload()
                                {
                                    eventKey = "OpenDialog",
                                    data = new PopDialogData()
                                    {
                                        DialogType = DialogType.SingleSelect,
                                        CallbackEventKey = "Card",
                                        CallbackActionTargetId = NetworkEventSystem.GetUniqueId(card),
                                        CallbackActionName = "SetChoice",
                                        DisplayText = new string[] {"Pick Score", "Pick an option score value for this card"},
                                        DialogProperties = properties
                                    }
                                };
                                NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
                            }
                        }
                    }
                }

                if (card.CardSO.HasSpecial("Activation"))
                {
                    var targets = card.CardSO.SpecialCardDict["Activation"];
                    var payload = new ActionPayload()
                    {
                        eventKey = "Card",
                        dataType = GlobalEnum.PropertyType.String,
                        receiverViewIds = DealEngine.Instance.AllPlayerIds,
                        actionTargetId = NetworkEventSystem.GetUniqueId(card),
                        actionName = "ActivateCard",
                        data = targets,
                    };
                    NetworkEventSystem.BroadcastEvent(EventType.ACTION_EVENT, payload);
                }
            }
        }

        /// <summary>
        /// Trigger special action when the card is confirmed
        /// </summary>
        public void OnConfirmSpecialAction()
        {
            // Actions handled upon transfer: Order
            foreach (var card in _cardChoiceBuffer)
            {
                if (card.CardSO.IsSpecialCard && card.CardSO.HasSpecial("Choice"))
                {
                    var choices = card.CardSO.SpecialCardDict["Choice"].Split(',');
                    foreach (var choice in choices)
                    {
                        if (choice == "Order" && card.CardSO.HasSpecial("Order"))
                        {
                            var orderKeyword = card.CardSO.SpecialCardDict["Order"];
                            if (orderKeyword == "Specific")
                            {
                                var seatChoices = new List<int>();
                                foreach (var avatar in DealEngine.Instance.AvatarList)
                                {
                                    if (avatar != CurrentAvatar && !avatar.IsEliminated)
                                    {
                                        seatChoices.Add(avatar.SeatId);
                                    }
                                }

                                if (CurrentAvatar.IsAI)
                                {
                                    var chosenSeatId = seatChoices[RNGProvider.Range(0, seatChoices.Count)];
                                    FixedPlayerOrderStack.Push(
                                        new ActionActorParams()
                                        {
                                            type = ActionActor.SpecificPlayer,
                                            specificIndex = new int[] { chosenSeatId }
                                        });
                                }
                                else
                                {
                                    var dialogProperties = new DialogProperty[seatChoices.Count];
                                    for (var i = 0; i < seatChoices.Count; i++)
                                    {
                                        dialogProperties[i] = new DialogProperty()
                                        {
                                            propertyType = GlobalEnum.PropertyType.Int,
                                            property = new DialogPropertyItemString()
                                            {
                                                name = seatChoices[i].ToString(),
                                                value = seatChoices[i].ToString()
                                            }
                                        };
                                    }
                                    
                                    var payload = new BasePayload()
                                    {
                                        eventKey = "OpenDialog",
                                        data = new PopDialogData()
                                        {
                                            DialogType = DialogType.SingleSelect,
                                            CallbackEventKey = "PropertyChange",
                                            CallbackActionName = "SetNextPlayer",
                                            DisplayText = new string[] {"Pick Player", "Choose next player"},
                                            DialogProperties = dialogProperties
                                        }
                                    };
                                    NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
                                }
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Event handler for attached event types
        /// </summary>
        /// <param name="e"></param>
        /// <exception cref="ArgumentOutOfRangeException"></exception>
        public void OnEvent(EventMsg e)
        {
            var payload = e.Data;
            var eventCode = e.Type;
            switch (eventCode)
            {
                case EventType.STATE_EVENT:
                    {
                        eventDictionary[payload.eventKey] = true;
                        if (payload.senderViewId != -1)
                        {
                            eventDictionary[$"{payload.eventKey}_{payload.senderViewId}"] = true;
                        }
                        
                        if (payload is StateEventPayload stateEventPayload)
                        {
                            if (stateEventPayload.senderViewId != -1)
                            {
                                // Debug.Log(payload.senderViewId);
                                var deck = GetActorDeckById(stateEventPayload.senderViewId);
                                if (deck != null)
                                {
                                    deck.SetCustomProperties(stateEventPayload.eventKey, stateEventPayload.additionalEventValue);
                                }
                            }

                            EnsureBuiltInStateEventHandlers();

                            if (_stateEventHandlers.TryGetValue(stateEventPayload.eventKey, out var stateEventHandler))

                            {

                                stateEventHandler(this, stateEventPayload);

                            }
                        }
                        else
                        {
                            eventDictionary[e.Data.eventKey] = true;
                        }
                        break;
                    }
                case EventType.ACTION_EVENT:
                {
                    if (payload is ActionPayload actionPayload)
                    {
                        switch (actionPayload.eventKey)
                        {
                            case "Connection":
                            {
                                if (eventValueDictionary.ContainsKey(actionPayload.actionName))
                                {
                                    eventValueDictionary[actionPayload.actionName]++;
                                }
                                else
                                {
                                    eventValueDictionary[actionPayload.actionName] = 1;
                                }
                                if (eventValueDictionary[actionPayload.actionName] == DealEngine.Instance.GlobalInfoSO.MaxPlayerCount)
                                {
                                    DealEngine.Instance.StartGame();
                                }
                                break;
                            }
                            case "PropertyChange":
                            {
                                // Record the event
                                if (actionPayload.actionName != "")
                                {
                                    eventDictionary[actionPayload.actionName] = true;
                                    if (actionPayload.actionTargetId != -1)
                                    {
                                        eventDictionary[$"{actionPayload.actionName}_{actionPayload.actionTargetId}"] =
                                            true;
                                    }
                                }
                                // Record custom properties on deck
                                var targetId = actionPayload.senderViewId;
                                var deck = GetActorDeckById(targetId);
                                if (deck != null)
                                {
                                    var prop = new GenericProperty()
                                    {
                                        type = actionPayload.dataType,
                                        value = actionPayload.data
                                    };
                                    deck.SetCustomProperty(actionPayload.actionName, prop);
                                }

                                break;
                            }
                            case "SMC":
                            {
                                NetworkEventSystem.InvokeCachedEvent(this, actionPayload.actionName, actionPayload.dataType, actionPayload.data);
                                break;
                            }
                            case "Card":
                            {
                                var card = NetworkEventSystem.Find<BaseCard>(actionPayload.actionTargetId);
                                NetworkEventSystem.InvokeCachedEvent(card, actionPayload.actionName, actionPayload.dataType, actionPayload.data);
                                break;
                            }
                            case "Selection":
                            {
                                var senderAvatar = GetActorDeckById(actionPayload.senderViewId).avatar;
                                if (_waitTurnActor == null || NetworkEventSystem.IsSameViewOwner(senderAvatar, _waitTurnActor))
                                {
                                    _waitTurnActor = null;
                                    _waitTurnLock = false;
                                }
                                else
                                {
                                    DealLogger.LogError(LogCategory.FSM, "Selection event from wrong player");
                                }
                                break;
                            }
                        }
                    }
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}

