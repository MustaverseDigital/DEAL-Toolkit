using Mustaverse.DEAL.Status;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    /// <summary>
    /// FSM action that conditionally increments a battle counter.
    /// Place after hand evaluation to track pattern occurrences (e.g., flush count).
    /// </summary>
    [CreateAssetMenu(fileName = "IncrementCounterAction", menuName = "DEAL/FSM/Action/Status/Increment Counter")]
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
            if (StatusManager.Instance == null)
            {
                DealLogger.LogWarning(LogCategory.GameLogic, "IncrementCounterAction: StatusManager not found.");
                return;
            }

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
