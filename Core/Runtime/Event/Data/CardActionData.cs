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
        /// plays the source card's feedback and reveals the already-applied
        /// status icon when the incoming light reaches its reserved UI slot.
        /// </summary>
        public StatusSO statusToApply;
        /// <summary>
        /// The already-applied instance whose icon this action reveals. When set, the
        /// view handler calls <c>StatusManager.RevealStatus</c> instead of AddStatus —
        /// the status has been live since the modifier ran, so it acts this round.
        /// </summary>
        /// <remarks>
        /// Not serialized: local payloads are JSON round-tripped before delivery, so
        /// this is null on the receiving side. Handlers resolve the matching
        /// active instance using the status, owner and source-card identity.
        /// </remarks>
        [System.NonSerialized] public StatusInstance statusInstance;
        /// <summary>
        /// True when the status was already applied by the modifier and this action
        /// only reveals its icon. Survives the JSON round-trip (unlike the instance
        /// reference), so a handler must never fall back to applying again — on a
        /// replay the instance is not pending, and a second apply would stack twice.
        /// </summary>
        public bool statusAlreadyApplied;
        public CardHolder statusHolder;
        /// <summary>Owner identity for status arrivals on combatants without a CardHolder.</summary>
        public string statusOwnerRuntimeId;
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
