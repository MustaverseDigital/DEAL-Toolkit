using System;
using Mustaverse.DEAL.Poker;
using System.Collections.Generic;
using System.Linq;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// Utility class for evaluating poker hands.
    /// </summary>
    public class HandEvaluator
    {
        private static Dictionary<string, int> categoryRankingMap = new Dictionary<string, int>()
        {
            { "StraightFlush" , 9},
            { "FourOfAKind" , 8},
            { "FullHouse" , 7 },
            { "Flush" , 6 },
            { "Straight" , 5 },
            { "ThreeOfAKind" , 4 },
            { "TwoPair" , 3 },
            { "OnePair" , 2 },
            { "HighCard" , 1 }
        };
        public static readonly Dictionary<GlobalEnum.PokerSuit, char> SuitMap =
            new Dictionary<GlobalEnum.PokerSuit, char>()
            {
                {GlobalEnum.PokerSuit.Club, 'c'},
                {GlobalEnum.PokerSuit.Diamond, 'd'},
                {GlobalEnum.PokerSuit.Heart, 'h'},
                {GlobalEnum.PokerSuit.Spade, 's'},
            };

        public static readonly char[] RankMap = new[]
        {
            ' ',
            'A', '2', '3', '4', '5',
            '6', '7', '8', '9', 'T',
            'J', 'Q', 'K',
        };
        public static double GetRelativeStrength(int rank)
        {
            int minRank, maxRank;

            switch (rank)
            {
                // High Card
                case > 6185:
                    minRank = 6186;
                    maxRank = 7462;
                    break;
                // One Pair
                case > 3325:
                    minRank = 3326;
                    maxRank = 6185;
                    break;
                // Two Pair
                case > 2467:
                    minRank = 2468;
                    maxRank = 3325;
                    break;
                // Three of a Kind
                case > 1609:
                    minRank = 1610;
                    maxRank = 2467;
                    break;
                // Straight
                case > 1599:
                    minRank = 1600;
                    maxRank = 1609;
                    break;
                // Flush
                case > 322:
                    minRank = 323;
                    maxRank = 1599;
                    break;
                // Full House
                case > 166:
                    minRank = 167;
                    maxRank = 322;
                    break;
                // Four of a Kind
                case > 10:
                    minRank = 11;
                    maxRank = 166;
                    break;
                // Straight Flush
                default:
                    minRank = 1;
                    maxRank = 10;
                    break;
            }

            // 計算相對強度（0 ~ 1），數值越接近 1 表示該類別內的最強牌
            var strength = 1.0 - (double)(rank - minRank) / (maxRank - minRank);
            
            // **限制小數點到第二位**
            return Math.Round(strength, 2);
        }

        /// <summary>
        /// Describes a card by combining its rank and suit.
        /// </summary>
        /// <param name="card">The card to describe.</param>
        /// <returns>A string representation of the card.</returns>
        public static string DescribeCard(CardSO card)
        {
            return $"{RankMap[card.Number()]}{SuitMap[card.Suit()]}";
        }

        /// <summary>
        /// Evaluates the strength of a poker hand represented by a list of CardSO objects.
        /// </summary>
        /// <param name="cardDatas">The list of CardSO objects representing the hand.</param>
        /// <returns>The strength of the hand.</returns>
        // Reusable StringBuilder to avoid string allocations in hot path
        private static readonly System.Text.StringBuilder _handBuilder = new System.Text.StringBuilder(32);

        public static int Eval(IList<CardSO> cardDatas)
        {
            _handBuilder.Clear();
            foreach (var cardData in cardDatas)
            {
                _handBuilder.Append(DescribeCard(cardData));
            }
            var cardsArray = PHEval.Card.Cards(_handBuilder.ToString());
            return Eval(cardsArray);
        }

        /// <summary>
        /// Evaluates the strength of a poker hand represented by a list of Card objects.
        /// </summary>
        /// <param name="cards">The list of Card objects representing the hand.</param>
        /// <returns>The strength of the hand.</returns>
        public static int Eval(IList<BaseCard> cards)
        {
            var cardDatas = new CardSO[cards.Count];
            for (var i = 0; i < cards.Count; i++)
            {
                cardDatas[i] = cards[i].CardSO;
            }

            return Eval(cardDatas);
        }

        /// <summary>
        /// Evaluates the strength of a poker hand represented by an array of PHEval.Card objects.
        /// </summary>
        /// <param name="cardsArray">The array of PHEval.Card objects representing the hand.</param>
        /// <returns>The strength of the hand.</returns>
        public static int Eval(PHEval.Card[] cardsArray)
        {
            try
            {
                // First attempt with original cards
                var result = TryEvalCards(cardsArray);
                
                // If result is 0 (indicating duplicate cards or other issues), try with adjusted suits
                if (result == 0 && cardsArray.Length >= 5)
                {
                    var adjustedCards = AdjustCardsForEvaluation(cardsArray);
                    result = TryEvalCards(adjustedCards);
                }
                
                return result;
            }
            catch (Exception ex)
            {
                // 當 PHEval 無法處理時（如 Five of a Kind），返回預設分數 0
                DealLogger.LogWarning(LogCategory.GameLogic, $"HandEvaluator.Eval: PHEval failed to evaluate hand, returning default score 0. Exception: {ex.Message}");
                return 0;
            }
        }

        private static int TryEvalCards(PHEval.Card[] cardsArray)
        {
            return cardsArray.Length switch
            {
                5 => PHEval.Eval.Eval5Cards(cardsArray),
                6 => PHEval.Eval.Eval6Cards(cardsArray),
                7 => PHEval.Eval.Eval7Cards(cardsArray),
                8 => PHEval.Eval.Eval8Cards(cardsArray),
                9 => PHEval.Eval.Eval9Cards(cardsArray),
                _ => 0 // 返回預設值而非拋出異常
            };
        }

        /// <summary>
        /// Adjusts card suits to avoid duplicates while preserving hand patterns.
        /// Prioritizes stronger patterns like Full House over weaker patterns like Flush.
        /// </summary>
        private static PHEval.Card[] AdjustCardsForEvaluation(PHEval.Card[] originalCards)
        {
            // Convert PHEval.Card array to string representation for analysis
            var cardStrings = new List<string>();
            for (int i = 0; i < originalCards.Length; i++)
            {
                cardStrings.Add(originalCards[i].ToString());
            }

            // Log original hand
            var originalHand = string.Join("", cardStrings);
            DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Original hand: {originalHand}");

            // Analyze the hand pattern from string representations
            var rankCounts = new Dictionary<char, int>();
            var suitCounts = new Dictionary<char, int>();
            
            foreach (var cardStr in cardStrings)
            {
                if (cardStr.Length >= 2)
                {
                    var rank = cardStr[0];
                    var suit = cardStr[1];
                    
                    rankCounts[rank] = rankCounts.GetValueOrDefault(rank, 0) + 1;
                    suitCounts[suit] = suitCounts.GetValueOrDefault(suit, 0) + 1;
                }
            }

            // Log rank and suit analysis
            DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Rank counts: {string.Join(", ", rankCounts.Select(kv => $"{kv.Key}:{kv.Value}"))}");
            DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Suit counts: {string.Join(", ", suitCounts.Select(kv => $"{kv.Key}:{kv.Value}"))}");

            // Determine hand pattern priorities based on categoryRankingMap
            var hasFourOfKind = rankCounts.Values.Any(count => count >= 4);
            var hasThreeOfKind = rankCounts.Values.Any(count => count >= 3);
            var pairCount = rankCounts.Values.Count(count => count >= 2);
            var hasFullHouse = hasThreeOfKind && pairCount >= 2;
            var hasPotentialFlush = suitCounts.Values.Any(count => count >= 5);

            // Log pattern detection
            DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Pattern analysis - FourOfKind: {hasFourOfKind}, ThreeOfKind: {hasThreeOfKind}, FullHouse: {hasFullHouse}, PotentialFlush: {hasPotentialFlush}");

            // According to categoryRankingMap:
            // FullHouse (7) and FourOfAKind (8) are stronger than Flush (6)
            // Flush (6) is stronger than ThreeOfAKind (4), TwoPair (3), OnePair (2)
            var hasStrongerThanFlush = hasFullHouse || hasFourOfKind;

            // Available suits for redistribution
            var availableSuits = new[] { 'c', 'd', 'h', 's' };
            var usedCardKeys = new HashSet<string>();
            var adjustedCardStrings = new List<string>();
            var suitIndex = 0;

            foreach (var cardStr in cardStrings)
            {
                if (cardStr.Length >= 2)
                {
                    var rank = cardStr[0];
                    var originalSuit = cardStr[1];
                    var cardKey = $"{rank}{originalSuit}";

                    // If this exact card (rank + suit) has been used before, we need to change the suit
                    if (usedCardKeys.Contains(cardKey))
                    {
                        DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Duplicate card detected: {cardKey}");
                        
                        // Strategy: Only preserve patterns stronger than Flush (Full House and Four of a Kind)
                        char newSuit = originalSuit;

                        if (hasStrongerThanFlush)
                        {
                            DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Stronger than flush pattern detected, distributing suits to preserve pattern");
                            
                            // For Full House and Four of a Kind, distribute suits to avoid flush while keeping pairs
                            // Find a suit that doesn't create a duplicate card
                            for (int j = 0; j < availableSuits.Length; j++)
                            {
                                var testSuit = availableSuits[(suitIndex + j) % availableSuits.Length];
                                var testKey = $"{rank}{testSuit}";
                                if (!usedCardKeys.Contains(testKey))
                                {
                                    newSuit = testSuit;
                                    break;
                                }
                            }
                            suitIndex = (suitIndex + 1) % availableSuits.Length;
                        }
                        else if (hasPotentialFlush)
                        {
                            DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Potential flush detected, preserving flush by changing rank for dominant suit");
                            
                            // For potential flush hands, we need to preserve the dominant suit
                            // Change the rank to maintain the flush pattern without creating stronger patterns
                            var dominantSuit = suitCounts.OrderByDescending(kv => kv.Value).First().Key;
                            DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Dominant suit: {dominantSuit} (already has {suitCounts[dominantSuit]} cards)");
                            
                            // Get existing ranks in the dominant suit to avoid creating straight flush
                            var existingRanksInDominantSuit = new HashSet<char>();
                            foreach (var existingCardStr in cardStrings)
                            {
                                if (existingCardStr.Length >= 2 && existingCardStr[1] == dominantSuit)
                                {
                                    existingRanksInDominantSuit.Add(existingCardStr[0]);
                                }
                            }
                            
                            // Find an available rank that doesn't create straight flush
                            bool foundAlternative = false;
                            // Start with smaller ranks to avoid changing the leading suit
                            var availableRanks = new[] { '2', '3', '4', '5', '6', '7', '8', '9', 'T', 'J', 'Q', 'K', 'A' };
                            
                            foreach (var altRank in availableRanks)
                            {
                                var altKey = $"{altRank}{dominantSuit}";
                                if (!usedCardKeys.Contains(altKey))
                                {
                                    // Check if adding this rank would create a straight flush
                                    var testRanks = new HashSet<char>(existingRanksInDominantSuit) { altRank };
                                    
                                    if (!WouldCreateStraightFlush(testRanks))
                                    {
                                        // Safe to use this rank - won't create straight flush
                                        rank = altRank;
                                        newSuit = dominantSuit;
                                        foundAlternative = true;
                                        DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Changed rank to preserve flush (avoiding straight flush): {cardKey} -> {rank}{newSuit}");
                                        break;
                                    }
                                    else
                                    {
                                        DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Skipping rank {altRank} as it would create straight flush");
                                    }
                                }
                            }
                            
                            if (!foundAlternative)
                            {
                                // Fallback: if no rank works with dominant suit without creating straight flush, use any available suit
                                newSuit = availableSuits.First(s => !usedCardKeys.Contains($"{rank}{s}"));
                                DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Could not find safe rank for dominant suit, using fallback suit: {newSuit}");
                            }
                        }
                        else
                        {
                            DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Weaker pattern, finding any available suit to avoid duplicates");
                            
                            // For weaker hands (High Card, One Pair, Two Pair, Three of a Kind without flush)
                            // Just find any available suit to avoid duplicates
                            newSuit = availableSuits.First(s => !usedCardKeys.Contains($"{rank}{s}"));
                        }

                        DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Changed card: {cardKey} -> {rank}{newSuit}");
                        adjustedCardStrings.Add($"{rank}{newSuit}");
                        usedCardKeys.Add($"{rank}{newSuit}");
                    }
                    else
                    {
                        // No duplicate, keep original card
                        adjustedCardStrings.Add(cardStr);
                        usedCardKeys.Add(cardKey);
                    }
                }
                else
                {
                    // Fallback for malformed card strings
                    adjustedCardStrings.Add(cardStr);
                }
            }

            // Convert back to PHEval.Card array
            var adjustedHand = string.Join("", adjustedCardStrings);
            DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Adjusted hand: {adjustedHand}");
            
            if (originalHand != adjustedHand)
            {
                DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] Hand transformation: {originalHand} -> {adjustedHand}");
            }
            else
            {
                DealLogger.Log(LogCategory.GameLogic, $"[HandEvaluator] No changes needed to hand");
            }
            
            return PHEval.Card.Cards(adjustedHand);
        }

        public static string DescribeRank(int rank)
        {
            try
            {
                return PHEval.Rank.DescribeRankCategory(rank)+ $",{PHEval.Rank.DescribeRank(rank)}";
            }
            catch (System.Exception ex)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, $"HandEvaluator.DescribeRank: PHEval failed to describe rank {rank}, returning default. Exception: {ex.Message}");
                return "Unknown,Unknown";
            }
        }

        public static string DescribeRankCategory(int rank)
        {
            try
            {
                return PHEval.Rank.DescribeRankCategory(rank);
            }
            catch (System.Exception ex)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, $"HandEvaluator.DescribeRankCategory: PHEval failed to describe rank category {rank}, returning 'Unknown'. Exception: {ex.Message}");
                return "Unknown";
            }
        }

        /// <summary>
        /// 依照 rank 與實際牌組判斷牌型分類。<br/>
        /// 當 rank == 0（PHEval 無法評分 or Five-of-a-kind 旗標）時，
        /// 透過 cardDatas 再次解析以區分 Flush 與 Five-of-a-kind 。
        /// </summary>
        public static string DescribeRankCategory(int rank, IList<CardSO> cardDatas)
        {
            if (cardDatas == null || cardDatas.Count == 0)
            {
                return "Unknown";
            }
            
            if (rank != 0)
            {
                return DescribeRankCategory(rank);
            }

            var numberCount = new Dictionary<int, int>();
            foreach (var card in cardDatas)
            {
                if (!numberCount.TryAdd(card.Number(), 1)) numberCount[card.Number()]++;
            }
            foreach (var kv in numberCount)
            {
                if (kv.Value >= 5)
                {
                    return "Five of a Kind";
                }
            }

            // 若無法判斷則回傳 Unknown 方便除錯
            return "Unknown";
        }

        public static int GetCategoryScore(int rank)
        {
            try
            {
                var categoryText = PHEval.Rank.GetCategory(rank);
                if (categoryRankingMap.TryGetValue(categoryText.ToString(), out var score))
                {
                    return score;
                }
                DealLogger.LogWarning(LogCategory.GameLogic, $"HandEvaluator.GetCategoryScore: Unknown category for rank {rank}, category {categoryText}, returning 0");
                return 0;
            }
            catch (System.Exception ex)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, $"HandEvaluator.GetCategoryScore: PHEval failed to get category for rank {rank}, returning 0. Exception: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Checks if adding a rank to existing ranks would create a straight flush pattern.
        /// </summary>
        /// <param name="ranks">Set of ranks to check for straight flush potential</param>
        /// <returns>True if the ranks contain a straight flush pattern</returns>
        private static bool WouldCreateStraightFlush(HashSet<char> ranks)
        {
            if (ranks.Count < 5) return false;
            
            // Convert ranks to numeric values for easier straight detection
            var numericRanks = new List<int>();
            foreach (var rank in ranks)
            {
                switch (rank)
                {
                    case 'A': numericRanks.Add(1); numericRanks.Add(14); break; // Ace can be 1 or 14
                    case '2': numericRanks.Add(2); break;
                    case '3': numericRanks.Add(3); break;
                    case '4': numericRanks.Add(4); break;
                    case '5': numericRanks.Add(5); break;
                    case '6': numericRanks.Add(6); break;
                    case '7': numericRanks.Add(7); break;
                    case '8': numericRanks.Add(8); break;
                    case '9': numericRanks.Add(9); break;
                    case 'T': numericRanks.Add(10); break;
                    case 'J': numericRanks.Add(11); break;
                    case 'Q': numericRanks.Add(12); break;
                    case 'K': numericRanks.Add(13); break;
                }
            }
            
            numericRanks.Sort();
            
            // Check for 5 consecutive ranks
            for (int i = 0; i <= numericRanks.Count - 5; i++)
            {
                bool isStraight = true;
                for (int j = 1; j < 5; j++)
                {
                    if (numericRanks[i + j] != numericRanks[i] + j)
                    {
                        isStraight = false;
                        break;
                    }
                }
                if (isStraight) return true;
            }
            
            return false;
        }
    }
}
