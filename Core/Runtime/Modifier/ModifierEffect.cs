using System.Collections.Generic;
using Mustaverse.DEAL.Combatant;
using UnityEngine;

namespace Mustaverse.DEAL.Modifier
{
    public abstract class ModifierEffect : ScriptableObject
    {
        [SerializeField]
        private EffectApplyType applyType;
        public EffectApplyType ApplyType => applyType;
        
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