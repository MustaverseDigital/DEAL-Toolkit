using System;
using System.Collections.Generic;
using Mustaverse.DEAL.Combatant;
using Mustaverse.DEAL.Command;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Central manager for all active status effects in a battle.
    /// One per battle. Handles adding, removing, triggering, and ticking statuses.
    /// </summary>
    public partial class StatusManager : MonoBehaviour
    {
        private static StatusManager _instance;
        public static StatusManager Instance
        {
            get
            {
                if (_instance == null)
                    _instance = FindFirstObjectByType<StatusManager>();
                return _instance;
            }
        }

        private readonly List<StatusInstance> _activeStatuses = new List<StatusInstance>();
        private readonly BattleCounter _battleCounter = new BattleCounter();
        private readonly StatusContext _sharedContext = new StatusContext();
        private readonly List<GameCommand> _commandBuffer = new List<GameCommand>();

        // Temp list to avoid modification during iteration
        private readonly List<StatusInstance> _expiredBuffer = new List<StatusInstance>();

        // True from the OnPlayerTurnEnd trigger until the round-end tick. Statuses added
        // in that window (the enemy's turn) get SkipNextTick so the tick that follows
        // seconds later doesn't count as one of their rounds.
        private bool _playerTurnEnded;
        /// <summary>True while the current round's player turn is over (enemy turn / round end).</summary>
        public bool PlayerTurnEnded => _playerTurnEnded;

        /// <summary>Read-only access to all active statuses.</summary>
        public IReadOnlyList<StatusInstance> ActiveStatuses => _activeStatuses;

        /// <summary>Battle-wide counters (flush count, rounds played, etc.).</summary>
        public BattleCounter BattleCounter => _battleCounter;

        // ─── Events (for UI binding) ─────────────────────────────────────
        /// <summary>Fired when a new StatusInstance is added.</summary>
        public event Action<StatusInstance> OnStatusApplied;
        /// <summary>Fired after a status is removed (expired or manual).</summary>
        public event Action<StatusInstance> OnStatusRemoved;
        /// <summary>Fired when stacks are added to an existing instance. Int arg = stacks added.</summary>
        public event Action<StatusInstance, int> OnStatusStacked;
        /// <summary>Fired when a status is re-applied and its duration refreshed (non-stackable).</summary>
        public event Action<StatusInstance> OnStatusRefreshed;
        /// <summary>Fired once per TickAll pass for every active status (duration already decremented).</summary>
        public event Action<StatusInstance> OnStatusTicked;

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(this); return; }
            _instance = this;
            _warnedMissing.Clear();
        }

        // ─── Missing manager ─────────────────────────────────────────────

        private static readonly HashSet<string> _warnedMissing = new HashSet<string>();

        /// <summary>
        /// The manager of the scene, or null after a warning that says what does nothing without one.
        /// Blocks that apply, trigger, tick or count statuses call this instead of reading
        /// <see cref="Instance"/>, so a scene without a manager is reported instead of silently
        /// doing nothing. Each caller warns once, until a manager appears.
        /// </summary>
        /// <param name="who">The block or code path asking, named in the warning.</param>
        public static StatusManager Require(string who)
        {
            var manager = Instance;
            if (manager != null) return manager;
            if (_warnedMissing.Add(who ?? string.Empty))
                DealLogger.LogWarning(LogCategory.GameLogic, MissingMessage(who));
            return null;
        }

        /// <summary>The warning <see cref="Require"/> gives.</summary>
        public static string MissingMessage(string who) =>
            $"{who}: there is no StatusManager in the scene, so statuses are not applied, triggered, counted down or counted. " +
            "Add a StatusManager component to any object in the scene (a table made by the default table builder has one).";

        /// <summary>Lets every caller warn again, e.g. between tests or after a manager was removed.</summary>
        public static void ForgetMissingWarnings() => _warnedMissing.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _warnedMissing.Clear();

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// Reset for a new battle. Every active status goes out through the normal
        /// removal path so listeners (buff bars) drop their icons and effects that
        /// undo themselves on expire (e.g. an attack-strength buff on an enemy that
        /// survives a restart) are reversed — a silent list clear left both behind.
        /// </summary>
        public void ResetAll()
        {
            for (int i = _activeStatuses.Count - 1; i >= 0; i--)
                RemoveStatus(_activeStatuses[i]);
            _activeStatuses.Clear();
            _battleCounter.ResetAll();
            _playerTurnEnded = false;
        }

        // ─── Add / Remove ────────────────────────────────────────────────

        /// <summary>
        /// Add a status effect to a target. Handles stacking and persistence lookup.
        /// </summary>
        /// <param name="deferUiEvent">
        /// When true the instance is live immediately (it triggers, ticks and mitigates
        /// like any other) but <see cref="OnStatusApplied"/> is held until
        /// <see cref="RevealStatus"/> — for callers that want the icon to appear in
        /// step with a later animation. Never delay the logic for the sake of the icon:
        /// a status applied after the scoring phases have run does nothing this round.
        /// </param>
        public StatusInstance AddStatus(StatusSO effect, CardSO sourceCardSO, BaseCard sourceCard, ICombatant target, int stacks = 1, bool deferUiEvent = false)
        {
            if (effect == null || target == null) return null;

            // Look for existing instance based on persistence mode
            var existing = FindExistingInstance(effect, sourceCardSO, target);

            if (existing != null && effect.Stackable)
            {
                int addAmount = stacks;
                if (effect.MaxStacks > 0)
                {
                    addAmount = Mathf.Min(addAmount, effect.MaxStacks - existing.CurrentStacks);
                }
                if (addAmount > 0)
                {
                    existing.CurrentStacks += addAmount;
                    FillContext(existing);
                    effect.OnStack(_sharedContext, addAmount);
                }
                // Re-applying always restarts the clock, stacked or capped. The reset used
                // to live inside the "a stack was added" branch, so once a status sat at
                // MaxStacks a replay of the same card changed nothing — the icon kept
                // counting down as if the card had not been played.
                existing.SourceCard = sourceCard; // Update to latest card instance
                if (effect.Duration > 0)
                {
                    existing.RemainingDuration = effect.Duration;
                    existing.SkipNextTick = _playerTurnEnded;
                }
                if (deferUiEvent) existing.UiRefreshPending = true;
                else if (addAmount > 0) OnStatusStacked?.Invoke(existing, addAmount);
                else OnStatusRefreshed?.Invoke(existing);
                DealLogger.Log(LogCategory.GameLogic,
                    $"StatusManager: {(addAmount > 0 ? "Stacked" : "Refreshed (at max stacks)")} {effect.name} to {existing.CurrentStacks} on {target.RuntimeId}, dur={existing.RemainingDuration}");
                return existing;
            }
            if (existing != null && !effect.Stackable)
            {
                // Refresh duration for non-stackable
                existing.RemainingDuration = effect.Duration;
                existing.SkipNextTick = _playerTurnEnded && effect.Duration > 0;
                existing.SourceCard = sourceCard;
                if (deferUiEvent) existing.UiRefreshPending = true;
                else OnStatusRefreshed?.Invoke(existing);
                DealLogger.Log(LogCategory.GameLogic,
                    $"StatusManager: Refreshed {effect.name} on {target.RuntimeId}");
                return existing;
            }

            // New instance
            var instance = new StatusInstance(effect, sourceCardSO, sourceCard, target)
            {
                CurrentStacks = stacks,
                // Applied during the enemy's turn: the round-end tick is imminent and
                // would eat a round the status never got to act in.
                SkipNextTick = _playerTurnEnded && effect.Duration > 0,
                UiPending = deferUiEvent
            };
            _activeStatuses.Add(instance);

            // Fire OnApply
            _commandBuffer.Clear();
            FillContext(instance);
            effect.OnApply(_sharedContext, _commandBuffer);
            ExecuteCommands();

            if (!deferUiEvent) OnStatusApplied?.Invoke(instance);
            DealLogger.Log(LogCategory.GameLogic,
                $"StatusManager: Applied {effect.name} ({stacks} stacks, dur={effect.Duration}) to {target.RuntimeId}");
            return instance;
        }

        /// <summary>
        /// Announce a status that was added with <c>deferUiEvent</c>: fires
        /// <see cref="OnStatusApplied"/> once. No-op if it was never pending, or has
        /// already been removed.
        /// </summary>
        public void RevealStatus(StatusInstance instance)
        {
            if (instance == null || !_activeStatuses.Contains(instance)) return;
            if (!instance.UiPending)
            {
                if (instance.UiRefreshPending)
                {
                    instance.UiRefreshPending = false;
                    OnStatusRefreshed?.Invoke(instance);
                }
                return;
            }
            instance.UiPending = false;
            instance.UiRefreshPending = false;
            OnStatusApplied?.Invoke(instance);
        }

        /// <summary>
        /// Reveal every pending instance of <paramref name="effect"/> on <paramref name="owner"/>.
        /// For callers whose payload crossed a serialization boundary and no longer holds
        /// the instance reference (the view queue's payloads are JSON round-tripped).
        /// Returns true if anything was revealed.
        /// </summary>
        public bool RevealPending(StatusSO effect, ICombatant owner)
        {
            if (effect == null) return false;
            bool any = false;
            for (int i = 0; i < _activeStatuses.Count; i++)
            {
                var inst = _activeStatuses[i];
                if ((!inst.UiPending && !inst.UiRefreshPending) || inst.Effect != effect) continue;
                if (owner != null && !ReferenceEquals(inst.Owner, owner)) continue;
                RevealStatus(inst);
                any = true;
            }
            return any;
        }

        /// <summary>Remove a specific status instance.</summary>
        public void RemoveStatus(StatusInstance instance)
        {
            if (instance == null || !_activeStatuses.Contains(instance)) return;

            _commandBuffer.Clear();
            FillContext(instance);
            instance.Effect.OnExpire(_sharedContext, _commandBuffer);
            ExecuteCommands();

            _activeStatuses.Remove(instance);
            OnStatusRemoved?.Invoke(instance);
            DealLogger.Log(LogCategory.GameLogic,
                $"StatusManager: Removed {instance.Effect.name} from {instance.Owner?.RuntimeId}");
        }

        /// <summary>Remove all statuses on a specific owner.</summary>
        public void RemoveAllStatuses(ICombatant owner)
        {
            for (int i = _activeStatuses.Count - 1; i >= 0; i--)
            {
                if (_activeStatuses[i].Owner == owner)
                    RemoveStatus(_activeStatuses[i]);
            }
        }

        // ─── Trigger / Tick ──────────────────────────────────────────────

        /// <summary>
        /// Trigger all statuses matching the given phase. Called by TriggerStatusesAction.
        /// </summary>
        public void TriggerStatuses(string phase)
        {
            // The player's turn is over for this round; anything applied from here until
            // TickAll (the enemy's turn) must not be charged for this round.
            if (string.Equals(phase, StatusPhases.OnPlayerTurnEnd, StringComparison.Ordinal))
                _playerTurnEnded = true;

            // Sort by priority (lower = earlier)
            _activeStatuses.Sort((a, b) => a.Effect.Priority.CompareTo(b.Effect.Priority));

            _commandBuffer.Clear();
            _expiredBuffer.Clear();

            for (int i = 0; i < _activeStatuses.Count; i++)
            {
                var inst = _activeStatuses[i];
                if (!string.Equals(inst.Effect.TriggerPhase, phase, StringComparison.Ordinal)) continue;

                FillContext(inst);
                if (!inst.Effect.ShouldTrigger(_sharedContext)) continue;
                inst.Effect.OnTrigger(_sharedContext, _commandBuffer);

                // Only the instant form (duration 0) leaves right after firing. A timed
                // status stays for the whole round it acts in — its icon reads "1" until
                // the round-end tick takes it to 0 — so what the player sees and what is
                // still in effect never disagree. Permanent statuses (-1) never leave here.
                if (inst.RemainingDuration == 0)
                {
                    _expiredBuffer.Add(inst);
                }
            }
            ExecuteCommands();

            for (int i = 0; i < _expiredBuffer.Count; i++)
            {
                RemoveStatus(_expiredBuffer[i]);
            }
            _expiredBuffer.Clear();
        }

        /// <summary>
        /// Called at round boundaries. Decrements durations, fires OnTick, removes expired.
        /// </summary>
        public void TickAll()
        {
            _expiredBuffer.Clear();

            for (int i = 0; i < _activeStatuses.Count; i++)
            {
                var inst = _activeStatuses[i];
                FillContext(inst);
                inst.Effect.OnTick(_sharedContext);

                bool expired = inst.Tick();
                OnStatusTicked?.Invoke(inst);
                if (expired)
                {
                    _expiredBuffer.Add(inst);
                }
            }

            // Remove expired after iteration
            for (int i = 0; i < _expiredBuffer.Count; i++)
            {
                RemoveStatus(_expiredBuffer[i]);
            }

            _battleCounter.Increment("rounds_played");
            _playerTurnEnded = false;
        }

        // ─── Queries ─────────────────────────────────────────────────────

        /// <summary>Get all statuses on a specific owner.</summary>
        public List<StatusInstance> GetStatuses(ICombatant owner)
        {
            var result = new List<StatusInstance>();
            for (int i = 0; i < _activeStatuses.Count; i++)
            {
                if (_activeStatuses[i].Owner == owner)
                    result.Add(_activeStatuses[i]);
            }
            return result;
        }

        /// <summary>Check if an owner has a specific status effect.</summary>
        public bool HasStatus(ICombatant owner, StatusSO effect)
        {
            for (int i = 0; i < _activeStatuses.Count; i++)
            {
                if (_activeStatuses[i].Owner == owner && _activeStatuses[i].Effect == effect)
                    return true;
            }
            return false;
        }

        /// <summary>Get stack count for a specific status on an owner.</summary>
        public int GetStacks(ICombatant owner, StatusSO effect)
        {
            for (int i = 0; i < _activeStatuses.Count; i++)
            {
                if (_activeStatuses[i].Owner == owner && _activeStatuses[i].Effect == effect)
                    return _activeStatuses[i].CurrentStacks;
            }
            return 0;
        }

        // ─── Internals ──────────────────────────────────────────────────

        private StatusInstance FindExistingInstance(StatusSO effect, CardSO sourceCardSO, ICombatant target)
        {
            for (int i = 0; i < _activeStatuses.Count; i++)
            {
                var inst = _activeStatuses[i];
                if (inst.Effect != effect) continue;

                switch (effect.PersistenceMode)
                {
                    case StatusPersistenceMode.PerOwner:
                        if (inst.SourceCardSO == sourceCardSO && inst.Owner == target)
                            return inst;
                        break;

                    case StatusPersistenceMode.Global:
                        if (inst.SourceCardSO == sourceCardSO)
                            return inst;
                        break;
                }
            }
            return null;
        }

        private void FillContext(StatusInstance instance)
        {
            _sharedContext.Instance = instance;
            _sharedContext.Manager = this;
            _sharedContext.BattleCounter = _battleCounter;
            _sharedContext.FSM = DealEngine.Instance?.stateMachineComponent;
        }

        private void ExecuteCommands()
        {
            if (_commandBuffer.Count == 0) return;
            if (CommandProcessor.Instance != null)
            {
                CommandProcessor.Instance.ExecuteAll(_commandBuffer);
            }
            _commandBuffer.Clear();
        }
    }
}
