using System.Collections.Generic;
using Mustaverse.DEAL.Combatant;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Modifier;
using UnityEngine;

namespace Mustaverse.DEAL.Status.Effects
{
    /// <summary>
    /// ModifierEffect that bridges the ModifierTrait system with the Status system.
    /// When a card's ModifierTrait triggers, this effect applies a persistent StatusSO
    /// instead of (or in addition to) an immediate score change.
    ///
    /// Usage: Create as a ScriptableObject asset and assign to a ModifierTrait's effects array.
    ///
    /// <para>
    /// <b>targetOverride</b>: by default the status owner is resolved from each
    /// <c>applyTargets[i].Owner</c>, which is the holder of the cards selected by the
    /// Modifier's <c>conditionCheckTarget</c>. That's correct for target-selected effects
    /// (e.g. buff every card in opponent's hand) but wrong for self-buffs like damage
    /// reduction where the condition is checked against one deck but the status should
    /// live on the player. When <c>useTargetOverride</c> is true, the status is applied
    /// once against the holder resolved from <c>targetOverride</c> via the FSM.
    /// </para>
    /// </summary>
    [CreateAssetMenu(fileName = "ApplyStatusEffect", menuName = "DEAL/Modifier/Effect/Apply Status")]
    public class ApplyStatusEffect : ModifierEffect
    {
        [Header("Status to Apply")]
        [SerializeField] private StatusSO statusEffect;

        [SerializeField] private int initialStacks = 1;

        [Header("Owner override (self-buffs)")]
        [Tooltip("When true, apply the status once to the holder resolved from " +
                 "targetOverride instead of following applyTargets[i].Owner. " +
                 "Use for self-buffs (damage reduction, heals, player-owned buffs) " +
                 "whose Modifier's conditionCheckTarget points at a different deck.")]
        [SerializeField] private bool useTargetOverride = false;

        [SerializeField] private ActionActorParams targetOverride = new ActionActorParams();

        [Header("Apply feedback")]
        [Tooltip("When true and a source card is available, defer StatusManager.AddStatus " +
                 "into the view queue as an 'ApplyStatus' CardActionData so the card " +
                 "plays its apply-status feedback in lockstep with the buff icon appearing.")]
        [SerializeField] private bool deferToViewQueue = true;
        [Tooltip("Delay between queued ApplyStatus items so multi-status applies pop one by one.")]
        [SerializeField] private float popupPlaybackDelay = 0.4f;

        public override void Apply(BaseCard source, IEnumerable<BaseCard> applyTargets, CardHolder applyTargetHolder)
        {
            // Trait-level applyTarget takes precedence over the legacy per-effect
            // useTargetOverride. When both are unset, fall through to the standard
            // ModifierEffect base which routes via applyTargets[i].Owner.
            if (applyTargetHolder != null)
            {
                ApplyOnHolder(source, applyTargetHolder);
                return;
            }

            if (!useTargetOverride)
            {
                base.Apply(source, applyTargets, null);
                return;
            }

            if (statusEffect == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "ApplyStatusEffect: No StatusSO assigned.");
                return;
            }

            if (StatusManager.Instance == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "ApplyStatusEffect: StatusManager not found.");
                return;
            }

            var engine = DealEngine.Instance;
            if (engine == null || engine.StateMachineComponent == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic,
                    "ApplyStatusEffect: DealEngine / FSM not available to resolve targetOverride.");
                return;
            }

            var holders = engine.StateMachineComponent.GetActorDeck(targetOverride);
            if (holders == null || holders.Length == 0)
            {
                DealLogger.LogWarning(LogCategory.GameLogic,
                    $"ApplyStatusEffect: targetOverride ({targetOverride.type}) resolved to no holder.");
                return;
            }

            for (int i = 0; i < holders.Length; i++)
            {
                if (holders[i] == null) continue;
                ApplyStatusInternal(source, holders[i]);
            }
        }

        protected override void ApplyOnHolder(BaseCard source, CardHolder holder)
        {
            if (statusEffect == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "ApplyStatusEffect: No StatusSO assigned.");
                return;
            }

            if (StatusManager.Instance == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "ApplyStatusEffect: StatusManager not found.");
                return;
            }

            ApplyStatusInternal(source, holder);
        }

        /// <summary>
        /// Entity-aware overload: applies <see cref="statusEffect"/> directly to a
        /// CombatantEntity via StatusManager (skipping the deferred view-queue
        /// path, since enemy-side status applies don't need card jump feedback).
        /// Called by <c>EnemyEntitySelectionMode</c> when the trait
        /// <c>TargetsEnemyEntity</c> and a monster's CombatantEntity is selected.
        /// </summary>
        public override void Apply(BaseCard source, ICombatant target)
        {
            if (statusEffect == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "ApplyStatusEffect: No StatusSO assigned.");
                return;
            }
            if (StatusManager.Instance == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "ApplyStatusEffect: StatusManager not found.");
                return;
            }
            if (target == null) return;

            StatusManager.Instance.AddStatus(
                statusEffect,
                source?.CardSO,
                source,
                target,
                initialStacks);
        }

        private void ApplyStatusInternal(BaseCard source, CardHolder holder)
        {
            if (deferToViewQueue && source != null)
            {
                // Queue the apply via a CardActionData carrying the status payload.
                // the game ViewManager handles actionType "ApplyStatus" — plays the
                // source card's apply feedback, then calls StatusManager.AddStatus
                // so the buff icon shows up in lockstep with the card jump.
                var payload = new BasePayload
                {
                    eventKey = "ScoreCard",
                    data = new CardActionData(source, "ApplyStatus")
                    {
                        additionalData = statusEffect.DisplayName,
                        playImmediate = false,
                        waitForCompletion = false,
                        playbackDelay = popupPlaybackDelay,
                        statusToApply = statusEffect,
                        statusHolder = holder,
                        statusSourceCardSO = source.CardSO,
                        statusStacks = initialStacks,
                    }
                };
                NetworkEventSystem.BroadcastEvent(Mustaverse.DEAL.EventType.VIEW_EVENT, payload);
            }
            else
            {
                StatusManager.Instance.AddStatus(
                    statusEffect,
                    source?.CardSO,
                    source,
                    holder,
                    initialStacks);
            }
        }
    }
}
