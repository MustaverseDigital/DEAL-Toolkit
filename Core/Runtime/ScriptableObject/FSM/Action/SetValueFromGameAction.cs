using Mustaverse.DEAL.Blocks;
using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    [CreateAssetMenu(menuName = "DEAL/FSM/Action/Value/Set Value From Game", fileName = "SetValueFromGameAction")]
    [DealBlock(DealBlockIntent.Data,
        "Sets a stored value on the chosen players or piles to a game-wide figure from a provider, such as the number of players still in.",
        "把指定對象的數值設成某個來源提供的全局數字，例如還在場上的玩家人數。")]
    public class SetValueFromGameAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private string propertyName;

        [Tooltip("Strategy that computes the system-derived value to write. Add your own by " +
                 "subclassing SystemPropertyProviderSO — no engine edit needed.")]
        [SerializeField] private SystemPropertyProviderSO provider;

        public override void Execute(DealFSM smc)
        {
            var decks = smc.GetActorDeck(subjectActorParams);
            if (decks == null)
            {
                DealLogger.LogWarning(LogCategory.FSM,
                    $"SetValueFromGameAction '{name}': actor {subjectActorParams.type} (subDeck {subjectActorParams.subDeckIndex}) resolved to null. " +
                    "Likely LocalPlayer not initialized yet (LocalAvatarSeatIndex == -1) or specificIndex missing.");
                return;
            }
            if (provider == null)
            {
                DealLogger.LogWarning(LogCategory.FSM, $"SetValueFromGameAction '{name}': no SystemPropertyProvider assigned.");
                return;
            }
            foreach (var deck in decks)
            {
                deck.SetCustomProperty(propertyName, provider.Resolve(smc));
            }
        }
    }
}
