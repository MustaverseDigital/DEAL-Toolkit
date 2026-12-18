using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Event;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// Action to read myRankCategory property from a deck and broadcast it as a VIEW_EVENT
    /// for updating UI components like TMP text.
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Update Rank Category View", fileName = "UpdateRankCategoryViewAction")]
    [DealBlock(DealBlockIntent.Presentation,
        "Tells the screen to show a player's current hand type.",
        "通知畫面顯示玩家目前的牌型名稱。",
        Notes = "Place it after CombineEvalScoreAction, which stores the hand type.",
        NotesZh = "放在 CombineEvalScoreAction 之後，牌型是它存下來的。")]
    public class UpdateRankCategoryViewAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams actorParams;
        [SerializeField] private string propertyName = "myRankCategory";

        public override void Execute(DealFSM smc)
        {
            var decks = smc.GetActorDeck(actorParams);
            if (decks == null || decks.Length == 0)
            {
                DealLogger.LogWarning(LogCategory.FSM, $"[UpdateRankCategoryViewAction] No decks found for actor params");
                return;
            }

            var deck = decks[0]; // Use first deck
            var rankCategoryProperty = deck.GetCustomProperty(propertyName);
            
            if (rankCategoryProperty == null)
            {
                DealLogger.LogWarning(LogCategory.FSM, $"[UpdateRankCategoryViewAction] Property '{propertyName}' not found in deck '{deck.name}'");
                return;
            }

            // Extract string value from GenericProperty
            string rankCategoryValue = null;
            if (rankCategoryProperty.type == GlobalEnum.PropertyType.String)
            {
                rankCategoryValue = rankCategoryProperty.value as string;
            }
            else
            {
                rankCategoryValue = rankCategoryProperty.value?.ToString();
            }

            if (string.IsNullOrEmpty(rankCategoryValue))
            {
                DealLogger.LogWarning(LogCategory.FSM, $"[UpdateRankCategoryViewAction] Property '{propertyName}' value is null or empty");
                return;
            }

            // Create payload with rank category data
            var payload = new BasePayload()
            {
                eventKey = "UpdateRankCategory",
                data = rankCategoryValue,
                dataType = GlobalEnum.PropertyType.String
            };
            
            // Manually set _json_data for string type since JsonConverter doesn't handle it correctly
            // Format: "value"##System.String,AssemblyQualifiedName
            var stringType = typeof(string);
            var typeStr = stringType.AssemblyQualifiedName;
            // JSON string should be quoted
            var jsonValue = "\"" + rankCategoryValue.Replace("\"", "\\\"") + "\"";
            payload._json_data = jsonValue + "##" + typeStr;

            // Broadcast event to update view
            NetworkEventSystem.BroadcastEvent(EventType.VIEW_EVENT, payload);
            DealLogger.Log(LogCategory.FSM, $"[UpdateRankCategoryViewAction] Broadcasted rank category: {rankCategoryValue}, _json_data: {payload._json_data}");
        }
    }
}
