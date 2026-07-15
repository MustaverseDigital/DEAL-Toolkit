using System;

namespace Mustaverse.DEAL.Combatant
{
    /// <summary>
    /// Canonical key names for combatant HP / stat data stored on a CardHolder's
    /// CustomProperty bag during the ICombatant migration. Keeps every legacy
    /// SystemDeck[0].Health write site agreeing on the same string keys so the
    /// CardHolder.ICombatant shim can detect them.
    /// </summary>
    public static class CombatantPropertyKeys
    {
        public const string Health    = "Health";
        public const string MaxHealth = "MaxHealth";
        public const string Attack    = "Attack";
    }


    /// <summary>
    /// Common interface for anything that can take damage, heal, die, and own
    /// status effects — boss/enemy entities, the player, future PVP opponents,
    /// or any CardHolder that doubles as a combatant identity (legacy v1 boss
    /// HP lives on SystemDeck[0] via this shim).
    ///
    /// Decouples the "thing with HP" concept from the "thing that stores cards"
    /// concept (CardHolder). Implementations decide whether HP is authoritative
    /// (CombatantEntity) or a view over another store (CardHolder reading its
    /// own CustomProperty Health bag during migration).
    ///
    /// Status effects target ICombatant — see StatusInstance.Owner.
    /// </summary>
    public interface ICombatant
    {
        /// <summary>Stable identifier used by StatusManager and replay logs. Must remain stable across the combatant's lifetime.</summary>
        string RuntimeId { get; }

        int CurrentHP { get; }
        int MaxHP { get; }
        bool IsDead { get; }

        /// <summary>Fires when HP changes (after the change is applied). Args: (newCurrent, newMax).</summary>
        event Action<int, int> OnHPChanged;

        /// <summary>Fires when HP transitions to zero. Followed by no further OnHPChanged until revived.</summary>
        event Action OnDeath;

        /// <summary>
        /// Applies raw damage to HP. No-op if amount &lt;= 0 or already dead. This is the low-level
        /// primitive: pre-application mitigation/shields/amplification belong in an ordered
        /// <see cref="IDamageModifier"/> chain — combat games route damage through
        /// <see cref="DamagePipeline.Apply"/> (which resolves modifiers, then calls this) instead of
        /// calling TakeDamage directly with a pre-mitigated number.
        /// </summary>
        void TakeDamage(int amount);

        /// <summary>Heals (clamped to MaxHP). No-op if amount &lt;= 0 or already dead.</summary>
        void Heal(int amount);
    }
}
