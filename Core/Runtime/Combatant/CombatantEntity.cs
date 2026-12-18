using System;
using UnityEngine;

namespace Mustaverse.DEAL.Combatant
{
    /// <summary>
    /// Authoritative runtime representation of a battle combatant — enemies (this
    /// sprint) and, later, the player and PVP opponents. Holds HP, attack stat,
    /// and (for AI-driven combatants) intent state. Replaces the legacy pattern
    /// of stashing HP as a <c>CustomProperty["Health"]</c> on a
    /// <see cref="CardHolder"/>.
    ///
    /// Instances are created per-encounter (one per spawn entry) by the game
    /// layer. <c>RuntimeId</c> is stable across the entity's lifetime — used by
    /// <c>StatusManager</c> as the per-instance key.
    ///
    /// CombatantEntity is framework-level (lives in DEAL): the game layer holds
    /// game-specific references (intent <see cref="EnemyActionSO"/> via opaque
    /// <c>object</c>) so DEAL stays decoupled from game-layer types. Game wraps
    /// intent operations through callback delegates supplied at construction.
    /// </summary>
    public class CombatantEntity : ICombatant
    {
        public string RuntimeId { get; }
        public int CurrentHP { get; private set; }
        public int MaxHP { get; private set; }
        public bool IsDead => CurrentHP <= 0;

        public event Action<int, int> OnHPChanged;
        public event Action OnDeath;

        /// <summary>
        /// Base attack stat. Used by <see cref="IntentDamageProvider"/> to compute
        /// outgoing damage as (AttackStrength * multiplier) + flatBonus. Buffs and
        /// debuffs that scale attack should mutate this via
        /// <see cref="SetAttackStrength"/>.
        /// </summary>
        public int AttackStrength { get; private set; }

        /// <summary>
        /// Opaque pointer to the game-layer "intent" SO (e.g. the game's
        /// EnemyActionSO). Set via <see cref="SelectNextIntent"/>; cleared by
        /// <see cref="CommitIntent"/>. DEAL never inspects the contents — the
        /// game layer's intent provider does.
        /// </summary>
        public object CurrentIntent { get; private set; }

        public event Action<object> OnIntentChanged;

        /// <summary>
        /// Game-layer hook that picks the next intent. Returning null clears the
        /// preview. Game layer captures behavior cycle state in the closure.
        /// </summary>
        public Func<CombatantEntity, object> IntentSelector { get; set; }

        /// <summary>
        /// Game-layer hook that computes damage from the current intent at commit
        /// time. Receives this entity (so it can read AttackStrength) and the
        /// intent object. Returns the raw damage before target-side mitigation.
        /// </summary>
        public Func<CombatantEntity, object, int> IntentDamageProvider { get; set; }

        /// <summary>
        /// 「現在的意圖會打多少」的純查詢 —— 不推進行為循環、不排 follow-up、不套狀態、
        /// 不播動畫。給 UI 預覽用;可以每幀呼叫。
        /// <see cref="IntentDamageProvider"/> 是結算用的,遊戲層在裡面做循環推進與副作用,
        /// 預覽絕不能走它(曾經走過:Boss 的行為順序因此在選牌階段被推著跑)。
        /// </summary>
        public Func<CombatantEntity, object, int> IntentDamagePreview { get; set; }

        public CombatantEntity(string runtimeId, int maxHp, int attackStrength)
        {
            RuntimeId = runtimeId;
            MaxHP = Mathf.Max(0, maxHp);
            CurrentHP = MaxHP;
            AttackStrength = Mathf.Max(0, attackStrength);
        }

        public void TakeDamage(int amount)
        {
            if (amount <= 0 || IsDead) return;
            CurrentHP = Mathf.Max(0, CurrentHP - amount);
            OnHPChanged?.Invoke(CurrentHP, MaxHP);
            if (CurrentHP <= 0) OnDeath?.Invoke();
        }

        public void Heal(int amount)
        {
            if (amount <= 0 || IsDead) return;
            CurrentHP = Mathf.Min(MaxHP, CurrentHP + amount);
            OnHPChanged?.Invoke(CurrentHP, MaxHP);
        }

        /// <summary>
        /// External HP sync — used when authoritative HP needs to be re-pushed
        /// (e.g., level-restart or networked correction). Fires OnHPChanged /
        /// OnDeath as appropriate.
        /// </summary>
        public void SetHP(int current, int max)
        {
            MaxHP = Mathf.Max(0, max);
            CurrentHP = Mathf.Clamp(current, 0, MaxHP);
            OnHPChanged?.Invoke(CurrentHP, MaxHP);
            if (CurrentHP <= 0) OnDeath?.Invoke();
        }

        public void SetAttackStrength(int value)
        {
            AttackStrength = Mathf.Max(0, value);
        }

        /// <summary>
        /// Asks the game-layer <see cref="IntentSelector"/> for the next action
        /// and stores it as the current intent. Returns the selected intent (may
        /// be null if the entity has no behavior or is dead).
        /// </summary>
        public object SelectNextIntent()
        {
            if (IsDead || IntentSelector == null)
            {
                CurrentIntent = null;
                OnIntentChanged?.Invoke(null);
                return null;
            }
            CurrentIntent = IntentSelector(this);
            OnIntentChanged?.Invoke(CurrentIntent);
            return CurrentIntent;
        }

        /// <summary>
        /// Resolves the stored intent into outgoing damage (via the game-layer
        /// <see cref="IntentDamageProvider"/>) and clears the preview. Caller
        /// applies target-side mitigation before subtracting from the target's HP.
        /// </summary>
        /// <summary>
        /// 目前意圖若現在結算會造成的傷害 —— 純查詢,不消耗意圖、不觸發事件、無副作用。
        /// 走 <see cref="IntentDamagePreview"/>;遊戲層須把它接到與結算相同的算式。
        /// </summary>
        public int PeekIntentDamage()
        {
            if (IsDead || CurrentIntent == null || IntentDamagePreview == null) return 0;
            return Mathf.Max(0, IntentDamagePreview(this, CurrentIntent));
        }

        public int CommitIntent()
        {
            if (IsDead || CurrentIntent == null || IntentDamageProvider == null)
            {
                CurrentIntent = null;
                OnIntentChanged?.Invoke(null);
                return 0;
            }
            int dmg = Mathf.Max(0, IntentDamageProvider(this, CurrentIntent));   // 結算:允許副作用
            CurrentIntent = null;
            OnIntentChanged?.Invoke(null);
            return dmg;
        }
    }
}
