using Mustaverse.DEAL.Blocks;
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
    [DealBlock(DealBlockIntent.Status,
        "Puts a lasting status on the card's holder or on a chosen target, with a starting number of stacks.",
        "給持牌者或指定對象加上一個持續狀態，可設起始層數。")]
    public partial class ApplyStatusEffect : ModifierEffect
    {
        public override string Describe()
        {
            if (statusEffect == null) return DealText.Pick("apply a status (none assigned)", "施加狀態（尚未指定）");
            string status = !string.IsNullOrEmpty(statusEffect.DisplayName) ? statusEffect.DisplayName : statusEffect.name;
            string stacks = initialStacks > 1 ? " ×" + initialStacks : "";
            string target = useTargetOverride ? DealText.Pick(" to " + DealText.Actor(targetOverride), "給" + DealText.Actor(targetOverride)) : "";
            return DealText.Pick($"apply {status}{stacks}{target}", $"施加「{status}」{stacks}{target}");
        }

        [Header("Status to Apply")]
        [SerializeField] private StatusSO statusEffect;

        /// <summary>這個效果會套用的狀態(預覽用:判斷它會不會影響某個數字)。</summary>
        public StatusSO AppliedStatus => statusEffect;
        public int InitialStacks => initialStacks;
        public StatusSO StatusEffect => statusEffect;

        /// <summary>
        /// How many stacks this apply lands on <paramref name="holder"/>. Base: the fixed
        /// <see cref="initialStacks"/>. Game layers override to scale by what the hand
        /// scored (e.g. one stack per matching pattern group) so a buff card pays out
        /// like a direct bonus card would. The status's own MaxStacks still caps it.
        /// </summary>
        protected virtual int ResolveStacks(BaseCard source, CardHolder holder) => initialStacks;

        [SerializeField] private int initialStacks = 1;

        [Header("Owner override (self-buffs)")]
        [Tooltip("When true, apply the status once to the holder resolved from " +
                 "targetOverride instead of following applyTargets[i].Owner. " +
                 "Use for self-buffs (damage reduction, heals, player-owned buffs) " +
                 "whose Modifier's conditionCheckTarget points at a different deck.")]
        [SerializeField] private bool useTargetOverride = false;

        [SerializeField] private ActionActorParams targetOverride = new ActionActorParams();

        [Header("Apply feedback")]
        [Tooltip("When true and a source card is available, the status is applied at once (so it acts " +
                 "this round) but its icon is revealed through the view queue, in step with the card's " +
                 "feedback. Previously this deferred the apply itself, which landed after scoring. " +
                 "Legacy note: defer StatusManager.AddStatus " +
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

            if (StatusManager.Require(nameof(ApplyStatusEffect)) == null) return;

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

            if (StatusManager.Require(nameof(ApplyStatusEffect)) == null) return;

            ApplyStatusInternal(source, holder);
        }

        /// <summary>
        /// Entity-aware overload: applies <see cref="statusEffect"/> directly to a
        /// CombatantEntity via StatusManager. Card-sourced applies use the same
        /// deferred icon arrival as player-side statuses.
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
            if (StatusManager.Require(nameof(ApplyStatusEffect)) == null) return;
            if (target == null) return;

            ApplyStatusInternal(source, target, initialStacks);
        }

        private void ApplyStatusInternal(BaseCard source, CardHolder holder)
        {
            int stacks = Mathf.Max(1, ResolveStacks(source, holder));
            int bonusStacks = 0, valueBoostPermille = NumberModifyMath.PermilleOne;
            AffixBoosts(ref bonusStacks, ref valueBoostPermille);
            ApplyStatusInternal(source, holder, stacks + bonusStacks, valueBoostPermille);
        }

        /// <summary>
        /// Paid edition: the extra stacks and the value boost a card's affixes give this status
        /// (only while a card's traits are being walked).
        /// </summary>
        partial void AffixBoosts(ref int bonusStacks, ref int valueBoostPermille);

        private void ApplyStatusInternal(BaseCard source, ICombatant holder, int stacks, int boost = 1000)
        {
            if (deferToViewQueue && source != null)
            {
                // The status must be live *now*: this effect runs inside the scoring state,
                // before ProcessStatus(OnBeforeScore/OnAfterScore). The view queue that plays
                // the card's feedback runs after those phases, so applying there meant the
                // status never acted in the round the card was played — its icon simply
                // appeared, then lost a round at the round-end tick.
                //
                // So: apply immediately with the UI event held back, and let the queued
                // "ApplyStatus" item reveal the icon in lockstep with the card jump.
                var instance = StatusManager.Instance.AddStatus(
                    statusEffect,
                    source.CardSO,
                    source,
                    holder,
                    stacks,
                    deferUiEvent: true);
                instance?.RaiseValueBoost(boost);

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
                        statusInstance = instance,
                        statusAlreadyApplied = true,
                        statusHolder = holder as CardHolder,
                        statusOwnerRuntimeId = holder.RuntimeId,
                        statusSourceCardSO = source.CardSO,
                        statusStacks = stacks,
                    }
                };
                NetworkEventSystem.BroadcastEvent(Mustaverse.DEAL.EventType.VIEW_EVENT, payload);
            }
            else
            {
                var instance = StatusManager.Instance.AddStatus(
                    statusEffect,
                    source?.CardSO,
                    source,
                    holder,
                    stacks);
                instance?.RaiseValueBoost(boost);
            }
        }
    }
}
