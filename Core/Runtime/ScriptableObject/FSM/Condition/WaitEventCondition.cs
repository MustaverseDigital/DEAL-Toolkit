using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Condition
{
    /// <summary> Who a <see cref="WaitEventCondition"/> waits for. </summary>
    public enum WaitEventFrom
    {
        /// <summary> The signal from anyone is enough. </summary>
        Anyone = 0,
        /// <summary> Every chosen player has to send the signal (stored as name_viewId). </summary>
        EveryChosenPlayer = 1,
    }

    /// <summary>
    /// Waits for a named signal. Replaces the former Wait For Group Event condition, which is now the
    /// Every Chosen Player option.
    /// </summary>
    [CreateAssetMenu(menuName = "DEAL/FSM/Condition/Wait Event", fileName = "WaitEvent_Condition")]
    [DealBlock(DealBlockIntent.TurnAndFlow,
        "True once the named signal has arrived, from anyone or from every chosen player, such as a dialog answer or a flow signal; the signal is then used up.",
        "指定名稱的訊號（例如對話框的回答或流程訊號）送到後成立，可設成任何人送來即可，或每位指定玩家都要送；訊號隨即被用掉。")]
    public class WaitEventCondition : ScriptableCondition
    {
        [SerializeField] protected string eventName = "";

        [Tooltip("Anyone: one signal is enough. Every Chosen Player: each of the players below has to send it, e.g. all of them answering a dialog.")]
        [SerializeField] protected WaitEventFrom from = WaitEventFrom.Anyone;
        [Tooltip("Every Chosen Player only: the players who all have to send the signal.")]
        [SerializeField] protected ActionActorParams targetActorParams;

        /// <summary> True when this condition needs the signal from each chosen player, not from anyone. </summary>
        public bool WaitsForEveryChosenPlayer => from == WaitEventFrom.EveryChosenPlayer;

        public override bool Verify(DealFSM smc)
        {
            if (from == WaitEventFrom.EveryChosenPlayer)
            {
                var targetActors = smc.GetActorAvatars(targetActorParams);
                foreach (var actor in targetActors)
                {
                    var key = $"{eventName}_{actor.ViewId}";
                    if (!smc.eventDictionary.ContainsKey(key) || !smc.eventDictionary[key]) return false;
                }
                foreach (var actor in targetActors)
                {
                    smc.eventDictionary[$"{eventName}_{actor.ViewId}"] = false;
                }
                DealLogger.Log(LogCategory.Event, $"WaitEventCondition: {eventName} from every chosen player; Result: True");
                return true;
            }

            if (smc.eventDictionary.ContainsKey(eventName) && smc.eventDictionary[eventName])
            {
                smc.eventDictionary[eventName] = false;
                return true;
            }

            return false;
        }
    }
}
