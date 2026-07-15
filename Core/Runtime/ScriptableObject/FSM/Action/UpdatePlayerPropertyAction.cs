using UnityEngine;

namespace Mustaverse.DEAL.FSM.Action
{
    public abstract class UpdatePlayerPropertyAction : ScriptableAction
    {
        [SerializeField] private ActionActorParams subjectActorParams;
        [SerializeField] private string propertyName;
        protected DealFSM smcReference;

        public override void Execute(DealFSM smc)
        {
            smcReference = smc;
            var actorDecks = smc.GetActorDeck(subjectActorParams);
            if (actorDecks == null)
            {
                DealLogger.LogWarning(LogCategory.FSM,
                    $"UpdatePlayerPropertyAction '{name}': actor {subjectActorParams.type} (subDeck {subjectActorParams.subDeckIndex}) resolved to null. " +
                    $"Likely LocalPlayer not initialized yet (LocalAvatarSeatIndex == -1) or specificIndex missing.");
                return;
            }
            foreach (var deck in actorDecks)
            {
                var originalValue = deck.GetCustomProperty(propertyName);
                if (originalValue == null)
                {
                    originalValue = CreateProperty();
                }
                if (IsTypeMatch(originalValue))
                {
                    deck.SetCustomProperty(propertyName, GetUpdatedPropertyValue(originalValue));
                }
                else
                {
                    DealLogger.LogError(LogCategory.FSM, $"UpdatePlayerPropertyAction: Property '{propertyName}' type mismatch or not found in actor '{deck.name}'.");
                }
            }
        }

        protected abstract GenericProperty GetUpdatedPropertyValue(GenericProperty originalValue);
        protected abstract bool IsTypeMatch(GenericProperty originalValue);
        protected abstract GenericProperty CreateProperty();
    }
}