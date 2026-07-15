using System;
using Mustaverse.DEAL.Poker;
using Mustaverse.DEAL.Scoring;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Scoring/Combine Eval Score", fileName = "CombineEvalScoreAction")]
    public class CombineEvalScoreAction : ScriptableAction
    {
        [Serializable]
        public class Argument
        {
            public ActionActorParams actorParams;
            public CheckScale subjectCheckScale;
        }

        [SerializeField] private Argument main;
        [SerializeField] private Argument[] candidates;

        [SerializeField] private ScoreCounterSO subjectCounter;
        [SerializeField] private int[] subjectCounterParams;

        [SerializeField] private string propertyName;

        [Tooltip("When true, write CombinedScore / myRank / myRankCategory / myFlushSuit " +
                 "to the holder resolved from propertyOwnerActor instead of mainDeck. " +
                 "Use to keep card source on a community pool while routing scoring " +
                 "scratch onto LocalPlayer.")]
        [SerializeField] private bool useSeparatePropertyOwner;
        [SerializeField] private ActionActorParams propertyOwnerActor;

        public override void Execute(DealFSM smc)
        {
            List<BaseCard> combinedHand = new List<BaseCard>();
            var mainDeck = smc.GetActorDeck(main.actorParams)[0];
            if (main.subjectCheckScale == CheckScale.CurrentBuffer)
            {
                combinedHand.AddRange(mainDeck.CardPickBuffer);
            }
            else
            {
                var allCards = new CardChoice()
                {
                    count = 0,
                    isRevealedToPicker = false,
                    rule = CardChoiceRule.All
                };
                combinedHand.AddRange(mainDeck.PickCards(allCards));
            }

            foreach (var candidate in candidates)
            {
                var candidateDeck = smc.GetActorDeck(candidate.actorParams)[0];
                if (candidate.subjectCheckScale == CheckScale.CurrentBuffer)
                {
                    combinedHand.AddRange(candidateDeck.CardPickBuffer);
                }
                else
                {
                    var allCards = new CardChoice()
                    {
                        count = 0,
                        isRevealedToPicker = false,
                        rule = CardChoiceRule.All
                    };
                    combinedHand.AddRange(candidateDeck.PickCards(allCards));
                }
            }

            var combinedScore = ScoreCounterSO.Evaluate(subjectCounter, combinedHand.ToArray(), subjectCounterParams);
            DealLogger.Log(LogCategory.GameLogic, $"My score is {combinedScore} and my cards are {string.Join(", ", combinedHand.Select(c => c.CardSO.Number().ToString() + c.CardSO.Suit()))}");

            // Resolve which holder owns the scoring scratch. When the action specifies a
            // separate propertyOwnerActor, write there; otherwise fall back to mainDeck
            // (legacy behaviour).
            var propertyOwner = mainDeck;
            if (useSeparatePropertyOwner)
            {
                var ownerDecks = smc.GetActorDeck(propertyOwnerActor);
                if (ownerDecks != null && ownerDecks.Length > 0 && ownerDecks[0] != null)
                {
                    propertyOwner = ownerDecks[0];
                }
                else
                {
                    DealLogger.LogWarning(LogCategory.GameLogic,
                        $"CombineEvalScoreAction: propertyOwnerActor ({propertyOwnerActor.type}) resolved to no holder; falling back to mainDeck.");
                }
            }

            propertyOwner.SetCustomProperties(propertyName, combinedScore);

            var myRank = HandEvaluator.DescribeRank(combinedScore);
            var myRankScore = HandEvaluator.GetRelativeStrength(combinedScore);

            propertyOwner.SetCustomProperty("myRank", new GenericProperty
            {
                type = GlobalEnum.PropertyType.String,
                value = myRank + "-" + myRankScore
            });

            var myRankCategory = HandEvaluator.DescribeRankCategory(combinedScore, combinedHand.Select(c => c.CardSO).ToList());

            propertyOwner.SetCustomProperty("myRankCategory", new GenericProperty
            {
                type = GlobalEnum.PropertyType.String,
                value = myRankCategory
            });

            // Snapshot the flush suit (empty string when the hand isn't a flush-family).
            // Read by SuitFlushCondition / HandRankCondition variants that gate on
            // suit-specific flushes (e.g. a Diamond-only Flush).
            propertyOwner.SetCustomProperty("myFlushSuit", new GenericProperty
            {
                type = GlobalEnum.PropertyType.String,
                value = DetectFlushSuit(combinedHand)
            });

            // Dual-write 過渡期：除了上面的 legacy myRankCategory / myFlushSuit，
            // 同步以 DEAL-native PatternEvaluator 評估同一手牌，將結果序列化寫入
            // "myPatterns"。讀者用 PatternResult.Deserialize 解析。Legacy writes
            // remain untouched until the balancing pass swaps them out.
            var patternResult = Pattern.PatternEvaluator.Evaluate(combinedHand);
            propertyOwner.SetCustomProperty("myPatterns", new GenericProperty
            {
                type = GlobalEnum.PropertyType.String,
                value = patternResult.Serialize()
            });
        }

        private static string DetectFlushSuit(System.Collections.Generic.List<BaseCard> hand)
        {
            if (hand == null || hand.Count == 0) return string.Empty;
            var firstSO = hand[0]?.CardSO;
            if (firstSO == null) return string.Empty;
            var suit = firstSO.Suit();
            for (int i = 1; i < hand.Count; i++)
            {
                var so = hand[i]?.CardSO;
                if (so == null || so.Suit() != suit) return string.Empty;
            }
            return suit.ToString();
        }
    }
}