using UnityEngine;
namespace Mustaverse.DEAL.FSM
{
    [System.Serializable]
    public struct CardChoice
    {
        public int count;
        public CardChoiceRule rule;
        public bool isRevealedToPicker;
        public bool holdIfAutoSelected;

        // Dynamic draw configuration
        public bool useDynamicCount; // Enable dynamic evaluation of draw count
        public DynamicCardCountMode dynamicCountMode; // Mode for dynamic evaluation
        public int targetDeckSize; // Used when filling to target size
        public int maxDeckSizeAfterDraw; // Used when limiting by max size after draw
        // Optional reference resolution via actor params
        public bool useActorParamsReference; // If true, resolve dynamic reference deck via actor params
        public ActionActorParams dynamicReferenceActorParams; // Actor params to locate reference deck

        /// <summary>
        /// Resolves the deck whose size constraints should be used. If actor params reference is enabled,
        /// attempts to find the first deck resolved from the provided ActionActorParams. Falls back to the
        /// provided fallback deck (usually the picking deck or executor's avatar deck).
        /// </summary>
        private BaseDeck ResolveReferenceDeck(BaseDeck fallbackDeck)
        {
            if (useDynamicCount && useActorParamsReference && dynamicReferenceActorParams != null)
            {
                var fsm = DealEngine.Instance?.stateMachineComponent;
                if (fsm != null)
                {
                    var holders = fsm.GetActorDeck(dynamicReferenceActorParams);
                    if (holders != null && holders.Length > 0)
                    {
                        var resolved = holders[0] as BaseDeck;
                        if (resolved != null)
                        {
                            return resolved;
                        }
                    }
                }
            }
            return fallbackDeck;
        }
        /// <summary>
        /// Computes the effective number of cards to pick/draw based on dynamic settings and current deck size.
        /// </summary>
        public int GetEffectiveCount(BaseDeck fallbackDeck)
        {
            if (!useDynamicCount)
            {
                return count;
            }
            var referenceDeck = ResolveReferenceDeck(fallbackDeck);
            if (referenceDeck == null)
            {
                return count;
            }
            var currentSize = referenceDeck.GetSize();
            switch (dynamicCountMode)
            {
                case DynamicCardCountMode.FillToTarget:
                    {
                        if (targetDeckSize <= 0)
                        {
                            return 0; // invalid target
                        }
                        var needed = targetDeckSize - currentSize;
                        return needed > 0 ? needed : 0;
                    }
                case DynamicCardCountMode.DrawUpToMaxAfter:
                    {
                        if (maxDeckSizeAfterDraw <= 0)
                        {
                            return 0; // invalid max
                        }
                        var remainingCapacity = maxDeckSizeAfterDraw - currentSize;
                        if (remainingCapacity <= 0)
                        {
                            return 0; // already at or above max
                        }
                        // Draw at most the remaining capacity, but not exceeding original requested count
                        return Mathf.Min(count, remainingCapacity);
                    }
                default:
                    return count;
            }
        }
    }

    public enum CardChoiceRule
    {
        Specific,
        FromTop,
        Random,
        All,
    }

    public enum DynamicCardCountMode
    {
        None,
        FillToTarget, // Draw until deck reaches targetDeckSize
        DrawUpToMaxAfter // Draw up to count but capped so deck doesn't exceed maxDeckSizeAfterDraw
    }
}