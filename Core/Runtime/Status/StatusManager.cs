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
    public class StatusManager : MonoBehaviour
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
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>Reset for a new battle.</summary>
        public void ResetAll()
        {
            _activeStatuses.Clear();
            _battleCounter.ResetAll();
        }

        // ─── Add / Remove ────────────────────────────────────────────────

        /// <summary>
        /// Add a status effect to a target. Handles stacking and persistence lookup.
        /// </summary>
        public StatusInstance AddStatus(StatusSO effect, CardSO sourceCardSO, BaseCard sourceCard, ICombatant target, int stacks = 1)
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
                    existing.SourceCard = sourceCard; // Update to latest card instance
                    // Refresh duration on re-stack
                    if (effect.Duration > 0) existing.RemainingDuration = effect.Duration;

                    FillContext(existing);
                    effect.OnStack(_sharedContext, addAmount);
                    OnStatusStacked?.Invoke(existing, addAmount);
                }

                DealLogger.Log(LogCategory.GameLogic,
                    $"StatusManager: Stacked {effect.name} to {existing.CurrentStacks} on {target.RuntimeId}");
                return existing;
            }

            if (existing != null && !effect.Stackable)
            {
                // Refresh duration for non-stackable
                existing.RemainingDuration = effect.Duration;
                existing.SourceCard = sourceCard;
                OnStatusRefreshed?.Invoke(existing);
                DealLogger.Log(LogCategory.GameLogic,
                    $"StatusManager: Refreshed {effect.name} on {target.RuntimeId}");
                return existing;
            }

            // New instance
            var instance = new StatusInstance(effect, sourceCardSO, sourceCard, target)
            {
                CurrentStacks = stacks
            };
            _activeStatuses.Add(instance);

            // Fire OnApply
            _commandBuffer.Clear();
            FillContext(instance);
            effect.OnApply(_sharedContext, _commandBuffer);
            ExecuteCommands();

            OnStatusApplied?.Invoke(instance);
            DealLogger.Log(LogCategory.GameLogic,
                $"StatusManager: Applied {effect.name} ({stacks} stacks, dur={effect.Duration}) to {target.RuntimeId}");
            return instance;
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
        /// Trigger all statuses matching the given phase. Called by ProcessStatusAction.
        /// </summary>
        public void TriggerStatuses(string phase)
        {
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

                // Remove immediately after the final active trigger to avoid the status
                // lingering with RemainingDuration == 0 for an extra round. Permanent
                // statuses (-1) are excluded; duration == 0 is the "instant" form.
                if (inst.RemainingDuration >= 0 && inst.RemainingDuration <= 1)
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
