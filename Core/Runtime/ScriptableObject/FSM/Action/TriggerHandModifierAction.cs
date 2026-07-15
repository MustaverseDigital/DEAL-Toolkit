using System.Collections.Generic;
using Mustaverse.DEAL.CardTrait;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(fileName = "TriggerHandModifierAction", menuName = "DEAL/FSM/Action/Scoring/Trigger Hand Modifier")]
    public class TriggerHandModifierAction : ScriptableAction
    {
        [SerializeField]
        private ActionActorParams modifierHandParams;
        [SerializeField]
        private CardChoice modifierCardChoice;
        [SerializeField]
        private ModifierType modifierType = ModifierType.ApplyOnEndOfTurn;
        [SerializeField]
        private ActionActorParams targetHandParams;

        // Reusable buffers to avoid per-call allocations
        private static readonly List<BaseCard> _checkCardsBuffer = new List<BaseCard>();
        private static readonly CardChoice _allCardsChoice = new CardChoice
        {
            count = 0,
            isRevealedToPicker = false,
            rule = CardChoiceRule.All
        };

        public override void Execute(DealFSM smc)
        {
            var modifierHands = smc.GetActorDeck(modifierHandParams);

            foreach (var hand in modifierHands)
            {
                var pickedCards = hand.PickCards(modifierCardChoice);

                foreach (var card in pickedCards)
                {
                    if (card == null) continue;

                    foreach (var trait in card.Traits)
                    {
                        if (trait is ModifierTrait modifierTrait && modifierTrait.Type == modifierType)
                        {
                            _checkCardsBuffer.Clear();
                            var checkHands = smc.GetActorDeck(modifierTrait.ConditionCheckTarget);
                            foreach (var h in checkHands)
                            {
                                if (modifierTrait.CheckScale == CheckScale.CurrentBuffer)
                                {
                                    _checkCardsBuffer.AddRange(h.CardPickBuffer);
                                }
                                else
                                {
                                    _checkCardsBuffer.AddRange(h.PickCards(_allCardsChoice));
                                }
                            }

                            var checkCards = _checkCardsBuffer;
                            // Evaluate every condition; if ANY returns false, the
                            // trait does not fire. Previous code used `continue`
                            // inside the loop (so all conditions ran but no
                            // explicit failure track) and gated on
                            // checkCards.Count == 0 as a proxy for "a condition
                            // cleared the buffer". That proxy breaks when:
                            //  (a) a condition reads game state directly (e.g.
                            //      CheckHandPatternCondition reading
                            //      LocalPlayer.myRankCategory) and never touches
                            //      the buffer on success,
                            //  (b) the trait targets an apply-holder (gem-card
                            //      owner) that has nothing to do with the
                            //      condition's card list — so an empty buffer is
                            //      not a real failure signal.
                            bool conditionsPassed = true;
                            foreach (var condition in modifierTrait.Conditions)
                            {
                                if (!condition.Verify(modifierTrait, ref checkCards))
                                {
                                    conditionsPassed = false;
                                    break;
                                }
                            }
                            if (!conditionsPassed) continue;

                            CardHolder applyHolder = null;
                            if (modifierTrait.UseApplyTarget)
                            {
                                var holders = smc.GetActorDeck(modifierTrait.ApplyTarget);
                                if (holders != null && holders.Length > 0) applyHolder = holders[0];
                            }
                            modifierTrait.ApplyEffects(card, _checkCardsBuffer, applyHolder);
                        }
                    }
                }
            }
        }
    }
}