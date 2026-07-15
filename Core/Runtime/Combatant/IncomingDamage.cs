namespace Mustaverse.DEAL.Combatant
{
    /// <summary>
    /// An in-flight damage event flowing toward a combatant, before it is applied to HP.
    /// Passed through an ordered chain of <see cref="IDamageModifier"/>s (see
    /// <see cref="DamagePipeline"/>) that may reduce, absorb, or amplify it — the seam that lets
    /// combat games implement mitigation/shields/vulnerability without forking
    /// <see cref="ICombatant.TakeDamage"/>.
    ///
    /// Immutable value: modifiers produce a new instance via <see cref="WithAmount"/>.
    /// <see cref="RawAmount"/> preserves the original so percent-based modifiers can compute off
    /// the pre-modified value if they choose.
    /// </summary>
    public readonly struct IncomingDamage
    {
        /// <summary>The combatant about to take the damage.</summary>
        public readonly ICombatant Target;

        /// <summary>The combatant dealing it, or null for sourceless/environmental damage.</summary>
        public readonly ICombatant Source;

        /// <summary>Current (possibly already-modified) damage amount. Never negative.</summary>
        public readonly int Amount;

        /// <summary>The original amount before any modifier ran. Never negative.</summary>
        public readonly int RawAmount;

        /// <summary>Optional game-defined category tag (e.g. "attack", "poison"); may be null.</summary>
        public readonly string Kind;

        public IncomingDamage(ICombatant target, int amount, ICombatant source = null, string kind = null)
            : this(target, amount < 0 ? 0 : amount, amount < 0 ? 0 : amount, source, kind)
        {
        }

        private IncomingDamage(ICombatant target, int amount, int rawAmount, ICombatant source, string kind)
        {
            Target = target;
            Amount = amount;
            RawAmount = rawAmount;
            Source = source;
            Kind = kind;
        }

        /// <summary>Copy with a new <see cref="Amount"/> (clamped to &gt;= 0); everything else preserved.</summary>
        public IncomingDamage WithAmount(int amount)
        {
            return new IncomingDamage(Target, amount < 0 ? 0 : amount, RawAmount, Source, Kind);
        }
    }

    /// <summary>
    /// A single step in the damage pipeline. Implementations transform an <see cref="IncomingDamage"/>
    /// (typically via <see cref="IncomingDamage.WithAmount"/>) — e.g. percentage reduction, flat
    /// armor, shield absorption, or vulnerability amplification.
    ///
    /// This is an open extension point: the engine ships no concrete modifiers; games register
    /// their own with a <see cref="DamagePipeline"/>.
    /// </summary>
    public interface IDamageModifier
    {
        /// <summary>
        /// Run order within the pipeline — lower runs first. Modifiers with equal Order run in
        /// registration order. Use this to sequence, e.g., flat armor before percentage reduction
        /// before shield absorption.
        /// </summary>
        int Order { get; }

        /// <summary>Transform the incoming damage and return the (possibly) modified value.</summary>
        IncomingDamage Modify(IncomingDamage damage);
    }
}
