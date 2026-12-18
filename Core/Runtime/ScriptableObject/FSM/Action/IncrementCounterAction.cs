using Mustaverse.DEAL.Blocks;
using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// FSM action that conditionally increments a battle counter.
    /// Place after hand evaluation to track pattern occurrences (e.g., flush count).
    /// </summary>
    [CreateAssetMenu(fileName = "IncrementCounterAction", menuName = "DEAL/FSM/Action/Status/Increment Counter")]
    [DealBlock(DealBlockIntent.Status,
        "Adds to a named battle counter, optionally only when a chosen pile's value equals a given text.",
        "為指定名稱的戰鬥計數加值，可設條件：只在某個牌堆的數值等於指定文字時才加。",
        Notes = "Place it after the hand has been evaluated, for example to count flushes.",
        NotesZh = "放在牌型判定之後，例如用來數打出幾次同花。")]
    public class IncrementCounterAction : ScriptableAction
    {
        [Header("Counter")]
        [SerializeField] private string counterKey;
        [SerializeField] private int incrementAmount = 1;

        [Header("Condition (optional)")]
        [Tooltip("If set, only increment when this property matches the condition value.")]
        [SerializeField] private ActionActorParams actorParams;
        [SerializeField] private string conditionPropertyName;
        [SerializeField] private string conditionValue;

        public override void Execute(DealFSM smc)
        {
            if (StatusManager.Require(nameof(IncrementCounterAction)) == null) return;

            // If condition is set, check it
            if (!string.IsNullOrEmpty(conditionPropertyName) && !string.IsNullOrEmpty(conditionValue))
            {
                var decks = smc.GetActorDeck(actorParams);
                bool conditionMet = false;

                foreach (var deck in decks)
                {
                    var prop = deck.GetCustomProperty(conditionPropertyName);
                    if (prop != null && prop.value?.ToString() == conditionValue)
                    {
                        conditionMet = true;
                        break;
                    }
                }

                if (!conditionMet) return;
            }

            StatusManager.Instance.BattleCounter.Increment(counterKey, incrementAmount);

            if (DealLogger.IsEnabled(LogCategory.GameLogic))
            {
                DealLogger.Log(LogCategory.GameLogic,
                    $"IncrementCounterAction: {counterKey} = {StatusManager.Instance.BattleCounter.Get(counterKey)}");
            }
        }
    }
}
