using System;
using System.Collections.Generic;

namespace Mustaverse.DEAL.Combatant
{
    /// <summary>
    /// An ordered chain of <see cref="IDamageModifier"/>s applied to an <see cref="IncomingDamage"/>
    /// before it reaches a combatant's HP. This is the combat seam DEAL exposes so games implement
    /// mitigation, shields, armor, or vulnerability by <em>registering modifiers</em> rather than
    /// forking <see cref="ICombatant.TakeDamage"/> (which stays a raw HP primitive).
    ///
    /// The engine ships no concrete modifiers — it only provides the hook. A combat game owns a
    /// pipeline (e.g. one per battle), registers its modifiers, and routes damage through
    /// <see cref="Apply"/> instead of calling <c>TakeDamage</c> directly.
    ///
    /// Modifiers run in ascending <see cref="IDamageModifier.Order"/>; ties run in registration
    /// order (kept via stable sorted insert), so resolution is deterministic — important for the
    /// replayable/anti-cheat story.
    /// </summary>
    public sealed class DamagePipeline
    {
        private readonly List<IDamageModifier> _modifiers = new List<IDamageModifier>();

        /// <summary>Number of registered modifiers.</summary>
        public int Count => _modifiers.Count;

        /// <summary>Register a modifier, keeping the chain ordered by <see cref="IDamageModifier.Order"/>.</summary>
        public void Register(IDamageModifier modifier)
        {
            if (modifier == null) throw new ArgumentNullException(nameof(modifier));

            // Stable sorted insert: place after all existing modifiers whose Order is <= this one's,
            // so equal-Order modifiers preserve registration order.
            int i = _modifiers.Count;
            while (i > 0 && _modifiers[i - 1].Order > modifier.Order) i--;
            _modifiers.Insert(i, modifier);
        }

        /// <summary>Remove a previously registered modifier. Returns true if it was present.</summary>
        public bool Unregister(IDamageModifier modifier)
        {
            return modifier != null && _modifiers.Remove(modifier);
        }

        /// <summary>Remove all modifiers (e.g. on battle teardown).</summary>
        public void Clear()
        {
            _modifiers.Clear();
        }

        /// <summary>
        /// Run all modifiers in order and return the resolved damage. Does NOT touch HP — use this
        /// when you need the final number without applying it (preview, AOE pre-pass, tests).
        /// </summary>
        public IncomingDamage Resolve(IncomingDamage damage)
        {
            for (int i = 0; i < _modifiers.Count; i++)
            {
                damage = _modifiers[i].Modify(damage);
            }
            return damage;
        }

        /// <summary>
        /// <see cref="Resolve"/> the damage, then apply it to the target via
        /// <see cref="ICombatant.TakeDamage"/>. Returns the final amount dealt (0 if fully absorbed
        /// or there is no target). TakeDamage already no-ops on amounts &lt;= 0.
        /// </summary>
        public int Apply(IncomingDamage damage)
        {
            var resolved = Resolve(damage);
            resolved.Target?.TakeDamage(resolved.Amount);
            return resolved.Amount;
        }
    }
}
