using System;
using System.Collections.Generic;
using Mustaverse.DEAL.Combatant;
using Mustaverse.DEAL.FSM;
using Mustaverse.DEAL.Modifier;
using UnityEngine;

namespace Mustaverse.DEAL.CardTrait
{
    [Serializable]
    public partial class ModifierTrait : Trait
    {
        [SerializeField]
        protected ModifierType type;
        public ModifierType Type => type;

        /// <summary>
        /// The whole trait as one sentence a designer can read: when it happens, on what condition, and
        /// what it does — "When scored, if at least 3 cards of the same suit: BaseScore +40". Built from
        /// each condition's and effect's own <see cref="Mustaverse.DEAL.Blocks.IDealBlock.Describe"/>.
        /// </summary>
        public string Describe()
        {
            var when = new List<string>();
            if (conditions != null)
                foreach (var condition in conditions)
                    if (condition != null) when.Add(condition.Describe());

            var what = new List<string>();
            if (effects != null)
                foreach (var effect in effects)
                    if (effect != null) what.Add(effect.Describe());

            string timing;
            switch (type)
            {
                case ModifierType.ApplyOnClick:
                    if (selectionCount <= 0) timing = Mustaverse.DEAL.Blocks.DealText.Pick("On click", "點擊後");
                    else if (targetsEnemyEntity)
                        timing = Mustaverse.DEAL.Blocks.DealText.Pick($"On click, pick {selectionCount} enemy target(s)", $"點擊後選 {selectionCount} 個敵人");
                    else
                        timing = Mustaverse.DEAL.Blocks.DealText.Pick($"On click, pick {selectionCount} card(s)", $"點擊後選 {selectionCount} 張牌");
                    break;
                case ModifierType.ApplyBeforeEndOfTurn:
                    timing = Mustaverse.DEAL.Blocks.DealText.Pick("Before scoring", "計分前");
                    break;
                default:
                    timing = Mustaverse.DEAL.Blocks.DealText.Pick("When scored", "計分時");
                    break;
            }

            string effectText = what.Count > 0
                ? Mustaverse.DEAL.Blocks.DealText.JoinThen(what)
                : Mustaverse.DEAL.Blocks.DealText.Pick("nothing happens", "沒有效果");
            if (when.Count == 0) return timing + Mustaverse.DEAL.Blocks.DealText.Pick(": ", "：") + effectText;
            return Mustaverse.DEAL.Blocks.DealText.Pick(
                $"{timing}, if {Mustaverse.DEAL.Blocks.DealText.JoinAnd(when)}: {effectText}",
                $"{timing}，若{Mustaverse.DEAL.Blocks.DealText.JoinAnd(when)}：{effectText}");
        }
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
        [Tooltip("讀數呈現覆寫(留空 = 自動摘要)。這是同一個特性資產所有使用者共用的設定。")]
        protected ModifierReadoutOverride readoutOverride = new ModifierReadoutOverride();
        public ModifierReadoutOverride ReadoutOverride => readoutOverride;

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

        [SerializeField]
        [Tooltip("Traits on the SAME card sharing a non-empty group id are mutually " +
                 "exclusive alternatives — the player picks ONE per play (e.g. a gem's " +
                 "\"transmute\" vs \"pattern bonus\"). Empty = normal always-on trait. " +
                 "The chosen trait is recorded in ModifierChoiceRegistry per card.")]
        protected string exclusiveChoiceGroup = "";
        public string ExclusiveChoiceGroup => exclusiveChoiceGroup;

        [SerializeField]
        [Tooltip("When no choice has been recorded for the card (UI not shown yet / AI), " +
                 "exclusive traits with this flag apply and unflagged ones are skipped. " +
                 "Mark the passive bonus as default, the transmute as non-default.")]
        protected bool isExclusiveDefault = true;
        public bool IsExclusiveDefault => isExclusiveDefault;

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