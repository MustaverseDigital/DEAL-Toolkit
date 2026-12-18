using Mustaverse.DEAL.Blocks;
using System;
using Mustaverse.DEAL.Poker;
using Mustaverse.DEAL.Scoring;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Scoring/Combine Eval Score", fileName = "CombineEvalScoreAction")]
    [DealBlock(DealBlockIntent.Evaluate,
        "Pools cards from a main pile and other piles, rates the hand with a chosen counter, and stores its score, patterns and, when the counter is the poker one, rank and hand type.",
        "合併主牌區與其他牌區的牌，以指定的計分方式評估這一手，存下分數與圖案；計分方式是撲克牌型時，名次與牌型才有意義。")]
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


        /// <summary>
        /// 組出這個 action 要評估的那手牌（main + candidates,各自照 CheckScale）。
        /// Execute 與傷害預覽共用同一段組牌邏輯 —— 預覽只要自己重組一次,
        /// 就會在某次 actor 設定改動後悄悄和實際結算分家。
        /// </summary>
        public void BuildCombinedHand(DealFSM smc, List<BaseCard> combinedHand)
        {
            if (combinedHand == null) return;

            var allCards = new CardChoice()
            {
                count = 0,
                isRevealedToPicker = false,
                rule = CardChoiceRule.All
            };

            AppendActor(smc, main, combinedHand, allCards);
            foreach (var candidate in candidates) AppendActor(smc, candidate, combinedHand, allCards);
        }

        private static void AppendActor(DealFSM smc, Argument subject,
                                        List<BaseCard> combinedHand, CardChoice allCards)
        {
            var decks = smc.GetActorDeck(subject.actorParams);
            if (decks == null || decks.Length == 0 || decks[0] == null) return;
            var deck = decks[0];

            if (subject.subjectCheckScale == CheckScale.CurrentBuffer)
            {
                if (deck.CardPickBuffer != null) combinedHand.AddRange(deck.CardPickBuffer);
            }
            else
            {
                combinedHand.AddRange(deck.PickCards(allCards));
            }
        }

        /// <summary>
        /// 出牌前先評一次同一手牌的圖案結果,給傷害預覽用。不寫入任何屬性。
        /// </summary>
        public Pattern.PatternResult PreviewPatterns(DealFSM smc, List<BaseCard> handBuffer = null)
        {
            var hand = handBuffer ?? new List<BaseCard>();
            hand.Clear();
            BuildCombinedHand(smc, hand);
            return Pattern.PatternEvaluator.Evaluate(hand);
        }

        public override void Execute(DealFSM smc)
        {
            List<BaseCard> combinedHand = new List<BaseCard>();
            BuildCombinedHand(smc, combinedHand);

            var mainDecks = smc.GetActorDeck(main.actorParams);
            var mainDeck = mainDecks != null && mainDecks.Length > 0 ? mainDecks[0] : null;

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
            // Read by a game's own conditions that gate on suit-specific flushes
            // (e.g. a Diamond-only Flush).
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