using Mustaverse.DEAL.Blocks;
using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using Mustaverse.DEAL.Event;
using Mustaverse.DEAL.Modifier;
using Mustaverse.DEAL.Pattern;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(fileName = "TriggerHandModifierAction", menuName = "DEAL/FSM/Action/Scoring/Trigger Hand Modifier")]
    [DealBlock(DealBlockIntent.Score,
        "Resolves the traits of the chosen cards in a hand for the chosen timing, applying every effect whose conditions are met.",
        "依指定的時機結算手牌中選定卡片的特性，條件成立的效果都會套用。")]
    public partial class TriggerHandModifierAction : ScriptableAction
    {
        [SerializeField]
        private ActionActorParams modifierHandParams;
        [SerializeField]
        private CardChoice modifierCardChoice;
        [SerializeField]
        private ModifierType modifierType = ModifierType.ApplyOnEndOfTurn;
        [SerializeField]
        private ActionActorParams targetHandParams;

        private static readonly CardChoice _allCardsChoice = new CardChoice
        {
            count = 0,
            isRevealedToPicker = false,
            rule = CardChoiceRule.All
        };

        /// <summary>One visited trait on one card (see <see cref="ModifierTraitWalker.TraitVisitor"/>).</summary>
        private delegate void CardTraitVisitor(BaseCard card, ModifierTrait trait, List<BaseCard> checkCards,
                                               bool conditionsMet, bool uncertain);

        public override void Execute(DealFSM smc)
        {
            WalkFiringTraits(smc, (card, trait, checkCards, met, uncertain) =>
            {
                ApplyTrait(smc, card, trait, checkCards);
            }, preview: false);
        }

        /// <summary>
        /// 套用一個已通過條件的特性(含 trait-level applyTarget 解析)。
        /// 正式結算與「再觸發」詞條(<see cref="ModifierEvaluationScope.Refire"/>)共用。
        /// </summary>
        private static void ApplyTrait(DealFSM smc, BaseCard card, ModifierTrait trait, List<BaseCard> checkCards)
        {
            CardHolder applyHolder = null;
            if (trait.UseApplyTarget)
            {
                var holders = smc.GetActorDeck(trait.ApplyTarget);
                if (holders != null && holders.Length > 0) applyHolder = holders[0];
            }
            trait.ApplyEffects(card, checkCards, applyHolder);
        }

        /// <summary>
        /// The single source of truth for "which cards are walked". Which trait on a
        /// card fires, and against which check-cards, lives in
        /// <see cref="ModifierTraitWalker.WalkCard"/>. Both the live apply and the
        /// preview run through here.
        /// </summary>
        private void WalkFiringTraits(DealFSM smc,
                                      CardTraitVisitor onTrait,
                                      bool preview,
                                      IReadOnlyList<BaseCard> cardsOverride = null,
                                      bool reportUnmet = false)
        {
            if (cardsOverride != null)
            {
                WalkCards(smc, cardsOverride, onTrait, preview, reportUnmet);
                return;
            }

            var modifierHands = smc.GetActorDeck(modifierHandParams);
            if (modifierHands == null) return;

            foreach (var hand in modifierHands)
            {
                if (hand == null) continue;
                WalkCards(smc, hand.PickCards(modifierCardChoice), onTrait, preview, reportUnmet);
            }
        }

        private void WalkCards(DealFSM smc,
                               IReadOnlyList<BaseCard> cards,
                               CardTraitVisitor onTrait,
                               bool preview,
                               bool reportUnmet)
        {
            foreach (var card in cards)
            {
                if (card == null) continue;
                WalkCard(smc, card, onTrait, preview, reportUnmet);
            }
        }

        /// <summary>
        /// 一張卡:主詞條 → 第二 → 第三詞條,依序判定與觸發。正式結算時另外提供
        /// 套用委派,讓「再觸發主詞條」類詞條能走同一條套用路徑。
        /// </summary>
        private void WalkCard(DealFSM smc,
                              BaseCard card,
                              CardTraitVisitor onTrait,
                              bool preview,
                              bool reportUnmet)
        {
            ModifierEvaluationScope.ApplyTrait apply = null;
            if (!preview) apply = (c, t, cc) => ApplyTrait(smc, c, t, cc);

            bool walked = false;
            WalkCardWithAffixes(smc, card, onTrait, preview, reportUnmet, apply, ref walked);
            if (walked) return;

            ModifierTraitWalker.WalkCard(
                card,
                NetworkEventSystem.GetUniqueId(card),
                card.Traits,
                card.Model.BaseTraitCount,
                modifierType,
                smc,
                preview,
                (trait, into) => CollectCheckCards(smc, trait, into),
                (trait, checkCards, met, uncertain) => onTrait(card, trait, checkCards, met, uncertain),
                reportUnmet,
                apply);
        }

        /// <summary>Paid edition: walks the card with this battle's affix boosts and sets <paramref name="walked"/>.</summary>
        partial void WalkCardWithAffixes(DealFSM smc, BaseCard card, CardTraitVisitor onTrait, bool preview, bool reportUnmet,
                                         ModifierEvaluationScope.ApplyTrait apply, ref bool walked);

        /// <summary>條件要檢查的卡:依特性的 ConditionCheckTarget / CheckScale 收集。</summary>
        private static void CollectCheckCards(DealFSM smc, ModifierTrait trait, List<BaseCard> into)
        {
            into.Clear();
            var checkHands = smc.GetActorDeck(trait.ConditionCheckTarget);
            if (checkHands == null) return;
            foreach (var h in checkHands)
            {
                if (h == null) continue;
                if (trait.CheckScale == CheckScale.CurrentBuffer) into.AddRange(h.CardPickBuffer);
                else into.AddRange(h.PickCards(_allCardsChoice));
            }
        }
    }
}
