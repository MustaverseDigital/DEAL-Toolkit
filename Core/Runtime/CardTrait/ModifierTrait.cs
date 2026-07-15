using System;
using System.Collections.Generic;
using Mustaverse.DEAL.Combatant;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Modifier;
using UnityEngine;

namespace Mustaverse.DEAL.CardTrait
{
    [Serializable]
    public class ModifierTrait : Trait
    {
        [SerializeField]
        protected ModifierType type;
        public ModifierType Type => type;
        [SerializeField]
        protected ActionActorParams conditionCheckTarget;
        public ActionActorParams ConditionCheckTarget => conditionCheckTarget;
        [SerializeField]
        protected CheckScale checkScale;
        public CheckScale CheckScale => checkScale;
        [SerializeField]
        protected int selectionCount = 1;
        public int SelectionCount => selectionCount;
        [SerializeReference]
        protected ModifierCondition[] conditions;
        public ModifierCondition[] Conditions => conditions;
        [SerializeField]
        protected ModifierEffect[] effects;
        public ModifierEffect[] Effects => effects;

        [SerializeField]
        [Tooltip("When true, all effects in this trait apply to the holder resolved from " +
                 "applyTarget instead of each scanned card's Owner. Use for self-buffs and " +
                 "score writes whose conditionCheckTarget points at the community pool but " +
                 "whose result should land on the player.")]
        protected bool useApplyTarget;
        public bool UseApplyTarget => useApplyTarget;

        [SerializeField]
        protected ActionActorParams applyTarget;
        public ActionActorParams ApplyTarget => applyTarget;

        [SerializeField]
        [Tooltip("When true (and Type is ApplyOnClick), the player selects monster " +
                 "entities instead of cards as targets. The game layer must register " +
                 "a BaseTable.EnemyEntitySelectionHandler that drives the highlight + " +
                 "click pipeline and routes the resolved monster's SystemDeck back into " +
                 "ApplyEffects as the applyTargetHolder. Use for enemy debuffs (Burn, " +
                 "Poison, attack-down).")]
        protected bool targetsEnemyEntity;
        public bool TargetsEnemyEntity => targetsEnemyEntity;

        public ModifierTrait(ModifierCondition[] conditions, ModifierEffect[] effects, ModifierType type = ModifierType.ApplyOnEndOfTurn, int selectionCount = 1)
        {
            this.type = type;
            this.conditions = conditions;
            this.effects = effects;
            this.selectionCount = selectionCount;
        }

        public void ApplyEffects(BaseCard source, IEnumerable<BaseCard> applyTargets)
        {
            ApplyEffects(source, applyTargets, null);
        }

        public void ApplyEffects(BaseCard source, IEnumerable<BaseCard> applyTargets, CardHolder applyTargetHolder)
        {
            foreach (var effect in effects)
            {
                effect.Apply(source, applyTargets, applyTargetHolder);
            }
        }

        /// <summary>
        /// Entity-aware ApplyEffects overload — routes each effect to its
        /// <c>Apply(BaseCard, ICombatant)</c> override. Used by enemy-entity
        /// selection flows where the trait's target is a CombatantEntity rather
        /// than a CardHolder. Effects that have no entity override (immediate
        /// score writes etc.) are silently ignored on this path.
        /// </summary>
        public void ApplyEffects(BaseCard source, ICombatant applyTargetCombatant)
        {
            foreach (var effect in effects)
            {
                effect.Apply(source, applyTargetCombatant);
            }
        }
    }
    
    public enum ModifierType
    {
        ApplyOnEndOfTurn,
        ApplyOnClick,
        ApplyBeforeEndOfTurn
    }
}