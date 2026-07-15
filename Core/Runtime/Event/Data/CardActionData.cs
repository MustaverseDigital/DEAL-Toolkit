using Mustaverse.DEAL;
using Mustaverse.DEAL.Status;

namespace Mustaverse.DEAL
{
    /// <summary>
    /// 統一的卡牌操作數據，支援所有類型的卡牌動作
    /// </summary>
    public class CardActionData : IDelayableViewData
    {
        public BaseCard card;
        public CardHolder targetDeck;
        public string additionalData;
        public string actionType;

        public bool playImmediate = true;
        public bool PlayImmediate => playImmediate;
        public bool waitForCompletion = false;
        public bool WaitForCompletion => waitForCompletion;
        public float playbackDelay = 0f;
        public float PlaybackDelay => playbackDelay;

        /// <summary>
        /// Optional bar-tracking metadata. When the queued action runs, the
        /// view manager applies <c>delta</c> to its displayed mirror of
        /// <c>scoreKey</c> ("BaseScore", "Multiplier", "Health", etc.) so the
        /// score / HP UI advances in step with the popup instead of jumping
        /// to the final value. Empty <c>scoreKey</c> = no bar update.
        /// </summary>
        public string scoreKey;
        public int delta;
        /// <summary>
        /// How <c>delta</c> combines with the displayed mirror.
        /// 0 = Add (default), 1 = Minus, 2 = Multiply, 3 = Divide, 4 = Set.
        /// </summary>
        public int deltaOperation;

        /// <summary>
        /// Optional payload for the "ApplyStatus" actionType. The view manager
        /// plays the source card's apply-status feedback first, then calls
        /// <c>StatusManager.AddStatus</c> so the buff icon pops in lockstep
        /// with the card jump rather than appearing before the visual.
        /// </summary>
        public StatusSO statusToApply;
        public CardHolder statusHolder;
        public CardSO statusSourceCardSO;
        public int statusStacks = 1;

        /// <summary>
        /// Optional, comma-separated <c>NetworkEventSystem.GetUniqueId</c> values of the
        /// cards that contributed to this score event (e.g. the matching cards a stack-scaled
        /// effect summed). When present, the view manager pulse-highlights those cards for the
        /// duration of the jump + floating-text feedback so the player sees which cards paid out.
        /// Null/empty = no highlight (legacy entries unaffected). String keeps the payload
        /// serialization-compatible with how <see cref="CardActionData"/> travels in BasePayload.
        /// </summary>
        public string contributingCardIds;
        
        /// <summary>
        /// 構造函數用於非轉移動作
        /// </summary>
        public CardActionData(BaseCard card, string actionType)
        {
            this.card = card;
            this.actionType = actionType;
            this.targetDeck = null;
        }
        
        /// <summary>
        /// 構造函數用於轉移動作
        /// </summary>
        public CardActionData(BaseCard card, CardHolder targetDeck, string actionType = "Transfer")
        {
            this.card = card;
            this.targetDeck = targetDeck;
            this.actionType = actionType;
        }
        
        /// <summary>
        /// 預設構造函數
        /// </summary>
        public CardActionData()
        {
            this.card = null;
            this.targetDeck = null;
            this.actionType = "";
        }
    }
} 