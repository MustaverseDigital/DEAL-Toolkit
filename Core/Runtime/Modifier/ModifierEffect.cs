using Mustaverse.DEAL.Blocks;
using System.Collections.Generic;
using Mustaverse.DEAL.Combatant;
using Mustaverse.DEAL.FSM;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    public abstract partial class ModifierEffect : ScriptableObject, IDealBlock
    {
        /// <summary>What this asset does as configured, in plain language. Override to read better than the generic sentence.</summary>
        public virtual string Describe() => DealBlockDescriber.Generic(this);

        [SerializeField]
        private EffectApplyType applyType;
        public EffectApplyType ApplyType => applyType;

        /// <summary>Whether this card can receive the effect when picking a target.</summary>
        public virtual bool CanTargetCard(BaseCard target) => target != null && target.CardSO != null;

        /// <summary>
        /// Extra cards the player may pick when a click-to-target trait on the same card fires.
        /// Most effects grant none; an effect that widens another trait's targeting overrides this.
        /// </summary>
        public virtual int BonusSelectionCount => 0;

        /// <summary>Sum of <see cref="BonusSelectionCount"/> over every modifier effect on <paramref name="card"/>.</summary>
        public static int BonusSelectionCountOn(BaseCard card)
        {
            if (card == null || card.Traits == null) return 0;
            int bonus = 0;
            foreach (var trait in card.Traits)
            {
                if (!(trait is CardTrait.ModifierTrait modifier) || modifier.Effects == null) continue;
                foreach (var effect in modifier.Effects)
                    if (effect != null) bonus += effect.BonusSelectionCount;
            }
            return bonus;
        }
        
        // Cache for unique holders to avoid repeated allocations
        private static readonly HashSet<CardHolder> _cachedHolders = new HashSet<CardHolder>();
        
        protected virtual void ApplyOnHolder(BaseCard source, CardHolder target)
        {
            // Default implementation does nothing
            // Derived classes should override this method to provide specific behavior
        }

        protected virtual void ApplyOnCard(BaseCard source, BaseCard target)
        {
            // Default implementation does nothing
            // Derived classes should override this method to provide specific behavior
        }

        public virtual void Apply(BaseCard source, IEnumerable<BaseCard> applyTargets)
        {
            Apply(source, applyTargets, null);
        }

        /// <summary>
        /// Apply with an explicit holder override. When <paramref name="applyTargetHolder"/>
        /// is non-null, OnHolderOnce / OnHolderPerCard route to that holder instead of
        /// each card's Owner. OnCard ignores the override (cards remain the targets).
        ///
        /// Drives the ModifierTrait.applyTarget flow: trait-level "apply effects to this
        /// holder regardless of where the scanned cards live" — used for self-buffs and
        /// score writes whose conditionCheckTarget points at a different deck (e.g. the
        /// community / poker pool) than the holder that should receive the result.
        /// </summary>
        public virtual void Apply(BaseCard source, IEnumerable<BaseCard> applyTargets, CardHolder applyTargetHolder)
        {
            if (applyTargets == null) return;

            switch (applyType)
            {
                case EffectApplyType.OnCard:
                    ApplyOnCard(source, applyTargets);
                    break;

                case EffectApplyType.OnHolderOnce:
                    if (applyTargetHolder != null)
                    {
                        ApplyOnHolder(source, applyTargetHolder);
                    }
                    else
                    {
                        ApplyOnHolderOnce(source, applyTargets);
                    }
                    break;

                case EffectApplyType.OnHolderPerCard:
                    if (applyTargetHolder != null)
                    {
                        ApplyOnHolder(source, applyTargetHolder);
                    }
                    else
                    {
                        ApplyOnHolderPerCard(source, applyTargets);
                    }
                    break;

                default:
                    DealLogger.LogWarning(LogCategory.Card, $"Unhandled EffectApplyType: {applyType}");
                    break;
            }
        }
        
        private void ApplyOnCard(BaseCard source, IEnumerable<BaseCard> applyTargets)
        {
            foreach (var target in applyTargets)
            {
                if (target != null)
                {
                    ApplyOnCard(source, target);
                }
            }
        }
        
        private void ApplyOnHolderOnce(BaseCard source, IEnumerable<BaseCard> applyTargets)
        {
            // Clear the cached set instead of creating a new one
            _cachedHolders.Clear();
            
            try
            {
                // Collect unique holders
                foreach (var card in applyTargets)
                {
                    if (card?.Owner != null)
                    {
                        _cachedHolders.Add(card.Owner);
                    }
                }
                
                // Apply effect to each unique holder
                foreach (var holder in _cachedHolders)
                {
                    ApplyOnHolder(source, holder);
                }
            }
            finally
            {
                // Clear the set after use to prevent memory leaks
                _cachedHolders.Clear();
            }
        }
        
        private void ApplyOnHolderPerCard(BaseCard source, IEnumerable<BaseCard> applyTargets)
        {
            foreach (var card in applyTargets)
            {
                if (card?.Owner != null)
                {
                    ApplyOnHolder(source, card.Owner);
                }
            }
        }

        /// <summary>
        /// Apply this effect to an <see cref="ICombatant"/> target (typically a
        /// <c>CombatantEntity</c> for enemy-targeting modifier traits flagged
        /// <c>TargetsEnemyEntity</c>). Default no-op — overrides supply behavior
        /// for status-style effects that need to set the StatusInstance.Owner to
        /// the entity rather than a CardHolder. Non-status effects (immediate
        /// score writes etc.) are ignored on this path.
        /// </summary>
        public virtual void Apply(BaseCard source, ICombatant target)
        {
            // No-op by default. ApplyStatusEffect (and other entity-aware
            // effects) override this to plug into StatusManager.AddStatus with
            // the entity as owner.
        }
    }

    public enum EffectApplyType
    {
        OnHolderOnce,
        OnHolderPerCard,
        OnCard
    }
}
