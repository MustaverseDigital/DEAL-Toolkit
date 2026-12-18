using System.Collections.Generic;
using System.Linq;
using Mustaverse.DEAL.Command;
using UnityEngine;

namespace Mustaverse.DEAL.Status
{
    /// <summary>
    /// Abstract definition of a persistent, lifecycle-driven status.
    /// Immutable data — instances are created at runtime by StatusManager.
    /// Subclass to implement specific statuses (score modification, discard, delayed bonus, etc.).
    ///
    /// Lifecycle:
    ///   OnApply   → called when status is first attached (or re-applied with stacking)
    ///   OnTrigger → called each time the triggerPhase fires (if all conditions pass)
    ///   OnTick    → called at round boundary (regardless of triggerPhase)
    ///   OnExpire  → called when status expires or is manually removed
    ///   OnStack   → called when additional stacks are added to an existing instance
    /// </summary>
    public abstract partial class StatusSO : ScriptableObject, Mustaverse.DEAL.Blocks.IDealBlock
    {
        /// <summary>
        /// What this status does as configured, in plain language: the type's one-sentence summary plus
        /// how long it lasts and whether it stacks. Override to state the actual numbers.
        /// </summary>
        public virtual string Describe()
        {
            var attribute = (Mustaverse.DEAL.Blocks.DealBlockAttribute)System.Attribute.GetCustomAttribute(
                GetType(), typeof(Mustaverse.DEAL.Blocks.DealBlockAttribute), false);
            string what = attribute != null && !string.IsNullOrEmpty(attribute.SummaryIn(Mustaverse.DEAL.Blocks.DealText.Language))
                ? attribute.SummaryIn(Mustaverse.DEAL.Blocks.DealText.Language)
                : Mustaverse.DEAL.Blocks.DealBlockDescriber.DisplayName(GetType());
            string lasts = duration < 0
                ? Mustaverse.DEAL.Blocks.DealText.Pick("permanent", "永久")
                : duration == 0
                    ? Mustaverse.DEAL.Blocks.DealText.Pick("instant", "立即生效")
                    : Mustaverse.DEAL.Blocks.DealText.Pick($"lasts {duration} round(s)", $"持續 {duration} 回合");
            string stacks = !stackable
                ? ""
                : maxStacks > 0
                    ? Mustaverse.DEAL.Blocks.DealText.Pick($", stacks up to {maxStacks}", $"，最多疊 {maxStacks} 層")
                    : Mustaverse.DEAL.Blocks.DealText.Pick(", stacks", "，可疊層");
            return what.TrimEnd('.', '。', ' ') + Mustaverse.DEAL.Blocks.DealText.Pick(" (", "（") + lasts + stacks +
                   Mustaverse.DEAL.Blocks.DealText.Pick(")", "）");
        }

        [Header("Duration")]
        [Tooltip("Rounds this status lasts. -1 = permanent, 0 = instant (apply & remove).")]
        [SerializeField] private int duration = 1;
        public int Duration => duration;

        [Header("Stacking")]
        [SerializeField] private bool stackable = false;
        public bool Stackable => stackable;

        [Tooltip("Max stacks. 0 = unlimited.")]
        [SerializeField] private int maxStacks = 0;
        public int MaxStacks => maxStacks;

        [Header("Trigger")]
        [Tooltip("When this status fires.\n\n" +
                 "Round order: RoundStart → CardPlayed → HandEvaluated → BeforeScore → (damage) → AfterScore → Discard → RoundEnd.\n\n" +
                 "• Before Score: modify ATK/MULT before damage.\n" +
                 "• After Score: react after damage is dealt.\n" +
                 "• On Hand Evaluated: after poker rank is known, before scoring.\n" +
                 "• Passive: always active during scoring.")]
        [StatusPhase]
        [SerializeField] private string triggerPhase = StatusPhases.OnBeforeScore;
        public string TriggerPhase => triggerPhase;

        [Tooltip("Lower = earlier execution when multiple statuses share a phase.")]
        [SerializeField] private int priority = 0;
        public int Priority => priority;

        [Header("Conditions")]
        [Tooltip("All conditions must pass for OnTrigger to fire. Empty = always triggers.")]
        [SerializeField] private StatusTriggerCondition[] triggerConditions = new StatusTriggerCondition[0];

        [Tooltip("Number of rounds to skip before the first trigger fires. 0 = fires on apply round. " +
                 "1 = skips apply round, fires next round (pair with duration=2). Combined with conditions.")]
        [SerializeField] private int initialDelayRounds = 0;
        public int InitialDelayRounds => initialDelayRounds;

        [Header("Persistence")]
        [SerializeField] private StatusPersistenceMode persistenceMode = StatusPersistenceMode.PerOwner;
        public StatusPersistenceMode PersistenceMode => persistenceMode;

        [Header("Display")]
        [SerializeField] private string displayName;
        public string DisplayName => displayName;

        [SerializeField] private Sprite icon;
        public Sprite Icon => icon;

        [SerializeField] private Color tintColor = Color.white;
        public Color TintColor => tintColor;

        [SerializeField] private bool showOnUI = true;
        public bool ShowOnUI => showOnUI;

        [Tooltip("Tooltip body shown when the status icon is hovered/tapped. " +
                 "Supports placeholders resolved by LocalizedString args (e.g. {STACKS}, {ROUNDS}, {VALUE}).")]
        [SerializeField] private LocalizedString description;
        public LocalizedString Description => description;

        // --- Condition Check ---

        /// <summary>
        /// Returns true if all trigger conditions pass (or if none are configured).
        /// Called by StatusManager before OnTrigger.
        /// </summary>
        public bool ShouldTrigger(StatusContext ctx)
        {
            // Skip while still in the initial delay window.
            // elapsed = total duration - remaining = how many ticks have passed since apply.
            if (initialDelayRounds > 0 && duration > 0)
            {
                int elapsed = duration - ctx.Instance.RemainingDuration;
                if (elapsed < initialDelayRounds) return false;
            }

            if (triggerConditions == null || triggerConditions.Length == 0) return true;
            for (int i = 0; i < triggerConditions.Length; i++)
            {
                if (triggerConditions[i] != null && !triggerConditions[i].Evaluate(ctx))
                    return false;
            }
            return true;
        }

        // --- Lifecycle Methods (override in subclasses) ---

        /// <summary>Called when status is first attached to a target.</summary>
        public virtual void OnApply(StatusContext ctx, List<GameCommand> commands) { }

        /// <summary>Called each time the triggerPhase fires (after conditions pass).</summary>
        public virtual void OnTrigger(StatusContext ctx, List<GameCommand> commands) { }

        /// <summary>Called at round boundary (regardless of triggerPhase) for duration-based logic.</summary>
        public virtual void OnTick(StatusContext ctx) { }

        /// <summary>Called when status expires or is removed.</summary>
        public virtual void OnExpire(StatusContext ctx, List<GameCommand> commands) { }

        /// <summary>Called when additional stacks are added to an existing instance.</summary>
        public virtual void OnStack(StatusContext ctx, int addedStacks) { }
    }
}
