using System.Collections.Generic;
using Mustaverse.DEAL.Event;

namespace Mustaverse.DEAL.CardTrait
{
    /// <summary>
    /// 互斥效果選擇表 (per-card choice among mutually exclusive ModifierTraits).
    /// Gameplay-v2 gem cards carry two traits in one <see cref="ModifierTrait.ExclusiveChoiceGroup"/>
    /// (transmute vs pattern bonus); the play UI records which one the player picked and
    /// the trigger pipeline applies only that one.
    ///
    /// Keyed by (card network unique id, exclusive group) — trait objects are shared SO data
    /// across card copies, so the choice must live per card INSTANCE, never on the trait; and a
    /// card may carry more than one group (primary trait + rolled affixes), so a pick in one
    /// group must never silence the traits of another.
    /// No choice recorded for a group → <see cref="ModifierTrait.IsExclusiveDefault"/> decides.
    ///
    /// Plain static state (no engine references): cleared via <see cref="ClearChoice"/>
    /// when a card leaves play and <see cref="ClearAll"/> on round/battle reset.
    /// Deterministic for replay as long as choices are themselves replayed as commands.
    /// </summary>
    public static class ModifierChoiceRegistry
    {
        private static readonly Dictionary<(int cardId, string group), ModifierTrait> _choices =
            new Dictionary<(int, string), ModifierTrait>();

        private static readonly List<(int, string)> _removeBuffer = new List<(int, string)>();

        /// <summary>Record the player's pick for the chosen trait's exclusive group on this card.</summary>
        public static void SetChoice(BaseCard card, ModifierTrait chosen)
        {
            if (card == null) return;
            SetChoice(NetworkEventSystem.GetUniqueId(card), chosen);
        }

        public static void SetChoice(int cardId, ModifierTrait chosen)
        {
            if (chosen == null || string.IsNullOrEmpty(chosen.ExclusiveChoiceGroup)) return;
            _choices[(cardId, chosen.ExclusiveChoiceGroup)] = chosen;
        }

        /// <summary>The recorded pick for <paramref name="group"/>, or null when the player has not chosen.</summary>
        public static ModifierTrait GetChoice(BaseCard card, string group)
        {
            if (card == null) return null;
            return GetChoice(NetworkEventSystem.GetUniqueId(card), group);
        }

        public static ModifierTrait GetChoice(int cardId, string group)
        {
            if (string.IsNullOrEmpty(group)) return null;
            return _choices.TryGetValue((cardId, group), out var t) ? t : null;
        }

        /// <summary>
        /// Should this exclusive trait apply for this card right now?
        /// Non-exclusive traits (empty group) always apply. With a recorded choice for the
        /// trait's group, only the chosen trait applies; without one, the default-flagged trait does.
        /// </summary>
        public static bool ShouldApply(BaseCard card, ModifierTrait trait)
        {
            if (trait == null) return false;
            if (string.IsNullOrEmpty(trait.ExclusiveChoiceGroup)) return true;
            return ShouldApply(NetworkEventSystem.GetUniqueId(card), trait);
        }

        public static bool ShouldApply(int cardId, ModifierTrait trait)
        {
            if (trait == null) return false;
            if (string.IsNullOrEmpty(trait.ExclusiveChoiceGroup)) return true;

            var chosen = GetChoice(cardId, trait.ExclusiveChoiceGroup);
            if (chosen != null) return ReferenceEquals(chosen, trait);
            return trait.IsExclusiveDefault;
        }

        /// <summary>Forget every group's choice for one card (call when it leaves play).</summary>
        public static void ClearChoice(BaseCard card)
        {
            if (card == null) return;
            ClearChoice(NetworkEventSystem.GetUniqueId(card));
        }

        public static void ClearChoice(int cardId)
        {
            _removeBuffer.Clear();
            foreach (var key in _choices.Keys)
            {
                if (key.cardId == cardId) _removeBuffer.Add(key);
            }
            foreach (var key in _removeBuffer) _choices.Remove(key);
            _removeBuffer.Clear();
        }

        /// <summary>Forget everything (round/battle reset, battle init).</summary>
        public static void ClearAll() => _choices.Clear();
    }
}
